using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Text;
using MTM_WinUI3_Library.Workflow_Screenshots.Core.Models;

namespace MTM_WinUI3_Library.Workflow_Screenshots.Core.Services;

/// <summary>
/// Serializes writers and management operations per resolved output root. Callers in the same
/// process wait on a shared semaphore keyed by the normalized output path; a cross-process
/// exclusive lock file in the local temp folder blocks a second process writing the same root.
/// </summary>
public static class Service_WorkflowScreenshotOutputLock
{
    private static readonly ConcurrentDictionary<string, SemaphoreSlim> s_gates =
        new(StringComparer.OrdinalIgnoreCase);

    public static string GetOutputRootKey(string repoRoot, string? outputFolderRelativePath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(repoRoot);
        var relative = Service_WorkflowScreenshotWorkspace.NormalizeRelativeOutputPath(outputFolderRelativePath);
        return Path.GetFullPath(Path.Combine(Path.GetFullPath(repoRoot), relative))
            .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
    }

    public static string GetLockFilePath(string repoRoot, string? outputFolderRelativePath)
    {
        var key = GetOutputRootKey(repoRoot, outputFolderRelativePath).ToUpperInvariant();
        var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(key)))[..24].ToLowerInvariant();
        return Path.Combine(Path.GetTempPath(), "MTM_WinUI3_Library", "output-locks", hash + ".lock");
    }

    public static async Task<IDisposable> AcquireAsync(
        string repoRoot,
        string? outputFolderRelativePath,
        TimeSpan? timeout = null,
        CancellationToken cancellationToken = default)
    {
        var key = GetOutputRootKey(repoRoot, outputFolderRelativePath);
        var gate = s_gates.GetOrAdd(key, _ => new SemaphoreSlim(1, 1));
        var wait = timeout ?? TimeSpan.FromSeconds(10);
        if (!await gate.WaitAsync(wait, cancellationToken).ConfigureAwait(false))
        {
            throw new WorkflowScreenshotOutputLockedException(
                "Another workflow operation is using this output folder. Wait and try again.");
        }

        FileStream? lockStream = null;
        try
        {
            var lockFilePath = GetLockFilePath(repoRoot, outputFolderRelativePath);
            Directory.CreateDirectory(Path.GetDirectoryName(lockFilePath)!);
            try
            {
                lockStream = new FileStream(
                    lockFilePath,
                    FileMode.OpenOrCreate,
                    FileAccess.ReadWrite,
                    FileShare.None,
                    1,
                    FileOptions.DeleteOnClose);
            }
            catch (IOException ex)
            {
                throw new WorkflowScreenshotOutputLockedException(
                    "Another process is writing to this workflow output folder. Wait and try again.", ex);
            }

            return new Releaser(gate, lockStream);
        }
        catch
        {
            lockStream?.Dispose();
            gate.Release();
            throw;
        }
    }

    /// <summary>
    /// Takes the output-root writer lock without waiting. Returns false when another operation
    /// already holds the lock in this process or in another process.
    /// </summary>
    public static bool TryAcquire(string repoRoot, string? outputFolderRelativePath, out IDisposable? gate)
    {
        gate = null;
        var key = GetOutputRootKey(repoRoot, outputFolderRelativePath);
        var semaphore = s_gates.GetOrAdd(key, _ => new SemaphoreSlim(1, 1));
        if (!semaphore.Wait(0))
        {
            return false;
        }

        FileStream? lockStream = null;
        try
        {
            var lockFilePath = GetLockFilePath(repoRoot, outputFolderRelativePath);
            Directory.CreateDirectory(Path.GetDirectoryName(lockFilePath)!);
            try
            {
                lockStream = new FileStream(
                    lockFilePath,
                    FileMode.OpenOrCreate,
                    FileAccess.ReadWrite,
                    FileShare.None,
                    1,
                    FileOptions.DeleteOnClose);
            }
            catch (IOException)
            {
                semaphore.Release();
                return false;
            }

            gate = new Releaser(semaphore, lockStream);
            return true;
        }
        catch
        {
            lockStream?.Dispose();
            semaphore.Release();
            return false;
        }
    }

    private sealed class Releaser : IDisposable
    {
        private readonly SemaphoreSlim _gate;
        private FileStream? _lockStream;
        private int _disposed;

        public Releaser(SemaphoreSlim gate, FileStream lockStream)
        {
            _gate = gate;
            _lockStream = lockStream;
        }

        public void Dispose()
        {
            if (Interlocked.Exchange(ref _disposed, 1) != 0)
            {
                return;
            }

            var stream = Interlocked.Exchange(ref _lockStream, null);
            try
            {
                stream?.Dispose();
            }
            finally
            {
                _gate.Release();
            }
        }
    }
}
