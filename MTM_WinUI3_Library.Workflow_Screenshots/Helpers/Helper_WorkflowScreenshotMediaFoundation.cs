using System.Runtime.InteropServices;
using System.Runtime.InteropServices.Marshalling;

namespace MTM_WinUI3_Library.Workflow_Screenshots.Helpers;

/// <summary>
/// The process-wide Media Foundation lifetime, the flat Media Foundation entry points the sink
/// needs, and the attribute and format identifiers it sets. Everything here runs on the take's
/// own multithreaded worker thread; nothing touches an interface thread.
/// </summary>
internal static partial class Helper_WorkflowScreenshotMediaFoundation
{
    /// <summary>MF_VERSION: MF_SDK_VERSION 0x0002 with MF_API_VERSION 0x0070.</summary>
    public const uint Version = 0x00020070;

    /// <summary>MFSTARTUP_FULL: initialize the whole Media Foundation platform.</summary>
    public const uint StartupFull = 0;

    /// <summary>COINIT_MULTITHREADED: Media Foundation components are apartment-neutral MTA objects.</summary>
    public const uint CoInitMultithreaded = 0;

    /// <summary>MFVideoInterlace_Progressive.</summary>
    public const uint VideoInterlaceProgressive = 2;

    public static readonly Guid MajorType = new("48eba18e-f8c9-4687-bf11-0a74c9f96a8f");
    public static readonly Guid Subtype = new("f7e34c9a-42e8-4714-b74b-cb29d72c35e5");
    public static readonly Guid AverageBitRate = new("20332624-fb0d-4d9e-bd0d-cbf6786c102e");
    public static readonly Guid FrameSize = new("1652c33d-d6b2-4012-b834-72030849a37d");
    public static readonly Guid FrameRate = new("c459a2e8-3d2c-4e44-b132-fee5156c7bb0");
    public static readonly Guid PixelAspectRatio = new("c6376a1e-8d0a-4027-be45-6d9a0ad39bb6");
    public static readonly Guid DefaultStride = new("644b4e48-1e02-4516-b0eb-c01ca9d49ac6");
    public static readonly Guid InterlaceMode = new("e2724bb8-e676-4806-b4b2-a8d6efb44ccd");
    public static readonly Guid TranscodeContainerType = new("150ff23f-4abc-478b-ac4f-e1916fba1cca");
    public static readonly Guid TranscodeContainerTypeMpeg4 = new("dc6cd05d-b9d0-40ef-bd35-fa622c1ab28a");
    public static readonly Guid MediaTypeVideo = new("73646976-0000-0010-8000-00aa00389b71");
    public static readonly Guid VideoFormatH264 = new("34363248-0000-0010-8000-00aa00389b71");
    public static readonly Guid VideoFormatRgb32 = new("00000016-0000-0010-8000-00aa00389b71");

    private static readonly object Sync = new();
    private static readonly StrategyBasedComWrappers Wrappers = new();
    private static int _startups;

    /// <summary>
    /// Starts Media Foundation for the first taker and keeps one <c>MFStartup</c> per
    /// <see cref="Shutdown"/>; overlapping takes share the one platform start.
    /// </summary>
    public static void Startup()
    {
        lock (Sync)
        {
            if (_startups == 0)
            {
                Marshal.ThrowExceptionForHR(MFStartup(Version, StartupFull));
            }

            _startups++;
        }
    }

    /// <summary>Releases one take's Media Foundation hold and shuts the platform down on the last one.</summary>
    public static void Shutdown()
    {
        lock (Sync)
        {
            if (_startups == 0)
            {
                return;
            }

            _startups--;
            if (_startups == 0)
            {
                MFShutdown();
            }
        }
    }

    /// <summary>Joins the calling thread to the multithreaded COM apartment.</summary>
    public static int CoInitialize() => CoInitializeEx(IntPtr.Zero, CoInitMultithreaded);

    /// <summary>Leaves the COM apartment, once per successful <see cref="CoInitialize"/>.</summary>
    public static void CoUninitialize() => CoUninitializeNative();

    /// <summary>Creates one video media type owned by the caller.</summary>
    public static IMFMediaType CreateMediaType()
    {
        Marshal.ThrowExceptionForHR(MFCreateMediaType(out nint pointer));
        return Wrap<IMFMediaType>(pointer);
    }

    /// <summary>Creates one memory buffer of at least <paramref name="length"/> bytes, owned by the caller.</summary>
    public static IMFMediaBuffer CreateMemoryBuffer(uint length)
    {
        Marshal.ThrowExceptionForHR(MFCreateMemoryBuffer(length, out nint pointer));
        return Wrap<IMFMediaBuffer>(pointer);
    }

    /// <summary>Creates one empty sample, owned by the caller.</summary>
    public static IMFSample CreateSample()
    {
        Marshal.ThrowExceptionForHR(MFCreateSample(out nint pointer));
        return Wrap<IMFSample>(pointer);
    }

    /// <summary>
    /// Creates the attribute store that names the container the sink writer writes. The staged
    /// file ends in <c>.partial</c>, so the extension cannot name it and the sink writer is told
    /// the MP4 container explicitly.
    /// </summary>
    public static IMFAttributes CreateSinkWriterAttributes(Guid containerType)
    {
        var attributes = CreateAttributes();
        try
        {
            Marshal.ThrowExceptionForHR(attributes.SetGUID(TranscodeContainerType, containerType));
            return attributes;
        }
        catch
        {
            Release(attributes);
            throw;
        }
    }

    /// <summary>Creates one sink writer on an output URL with the given sink writer attributes, owned by the caller.</summary>
    public static IMFSinkWriter CreateSinkWriter(string outputUrl, IMFAttributes attributes)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(outputUrl);
        ArgumentNullException.ThrowIfNull(attributes);
        Marshal.ThrowExceptionForHR(MFCreateSinkWriterFromURL(outputUrl, IntPtr.Zero, attributes, out nint pointer));
        return Wrap<IMFSinkWriter>(pointer);
    }

    /// <summary>
    /// Releases a COM object created by this helper exactly once. Each wrapper is a unique instance,
    /// so the release happens here rather than whenever the garbage collector reaches the wrapper,
    /// which is what keeps the staged file free as soon as a take ends.
    /// </summary>
    public static void Release(object? comObject)
    {
        if (comObject is ComObject wrapper)
        {
            wrapper.FinalRelease();
        }
    }

    private static T Wrap<T>(nint pointer)
        where T : class =>
        (T)Wrappers.GetOrCreateObjectForComInstance(pointer, CreateObjectFlags.UniqueInstance);

    private static IMFAttributes CreateAttributes()
    {
        Marshal.ThrowExceptionForHR(MFCreateAttributes(out nint pointer, 0));
        return Wrap<IMFAttributes>(pointer);
    }

    [LibraryImport("mfplat.dll")]
    private static partial int MFStartup(uint version, uint flags);

    [LibraryImport("mfplat.dll")]
    private static partial int MFCreateAttributes(out nint ppMFAttributes, uint cInitialSize);

    [LibraryImport("mfplat.dll")]
    private static partial int MFShutdown();

    [LibraryImport("mfplat.dll")]
    private static partial int MFCreateMediaType(out nint ppMFType);

    [LibraryImport("mfplat.dll")]
    private static partial int MFCreateMemoryBuffer(uint cbMaxLength, out nint ppBuffer);

    [LibraryImport("mfplat.dll")]
    private static partial int MFCreateSample(out nint ppIMFSample);

    [LibraryImport("mfreadwrite.dll", StringMarshalling = StringMarshalling.Utf16)]
    private static partial int MFCreateSinkWriterFromURL(string pwszOutputURL, nint pByteStream, IMFAttributes? pAttributes, out nint ppSinkWriter);

    [LibraryImport("ole32.dll")]
    private static partial int CoInitializeEx(nint pvReserved, uint dwCoInit);

    [LibraryImport("ole32.dll", EntryPoint = "CoUninitialize")]
    private static partial void CoUninitializeNative();
}
