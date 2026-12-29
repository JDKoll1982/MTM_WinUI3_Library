using System.Text.Json;
using MTM_WinUI3_Library.Workflow_Screenshots.Core.Helpers;
using MTM_WinUI3_Library.Workflow_Screenshots.Core.Models;
using MTM_WinUI3_Library.Workflow_Screenshots.Core.Serialization;
using MTM_WinUI3_Library.Workflow_Screenshots.Core.Services;

namespace MTM_WinUI3_Library.Workflow_Screenshots.Cli;

public static class CliApplication
{
    private const string HelpText = """
        workflow-shots - render annotations onto workflow screenshots.

        Commands:
          render --workflow-dir <dir> [--spec <file>] [--raw <dir>] [--annotated <dir>] [--image <source.png>]
              Renders every image in the annotation spec into the annotated folder.

          validate --workflow-dir <dir> [--spec <file>] [--raw <dir>]
              Checks the spec and raw files without writing output.

          scaffold-spec --workflow-dir <dir> [--force]
              Creates <Workflow>.annotations.json with one empty entry per raw PNG.

          list --workflow-dir <dir>
              Lists raw screenshots and manifest steps.

          help
              Shows this text.

        Defaults:
          --spec       <workflow-dir>/<WorkflowName>.annotations.json, then <workflow-dir>/annotations.json
          --raw        <workflow-dir>/raw
          --annotated  <workflow-dir>/annotated
        """;

    private static readonly IService_WorkflowScreenshotRenderer s_renderer = new Service_WorkflowScreenshotAnnotationRenderer();

    public static int Run(string[] args, TextWriter stdout, TextWriter stderr)
    {
        ArgumentNullException.ThrowIfNull(args);
        stdout ??= TextWriter.Null;
        stderr ??= TextWriter.Null;

        if (args.Length == 0 || args[0] is "help" or "--help" or "-h" or "/?")
        {
            stdout.WriteLine(HelpText);
            return args.Length == 0 ? 1 : 0;
        }

        var command = args[0].ToLowerInvariant();
        var options = ParseOptions(args.Skip(1).ToArray());

        try
        {
            return command switch
            {
                "render" => Render(options, stdout, stderr),
                "validate" => Validate(options, stdout, stderr),
                "scaffold-spec" => ScaffoldSpec(options, stdout, stderr),
                "list" => List(options, stdout, stderr),
                _ => UnknownCommand(command, stderr),
            };
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException or InvalidOperationException or FileNotFoundException)
        {
            stderr.WriteLine($"error: {ex.Message}");
            return 1;
        }
    }

    private static int Render(Dictionary<string, string?> options, TextWriter stdout, TextWriter stderr)
    {
        if (!TryGetWorkflowDirectory(options, out var workflowDirectory, stderr))
        {
            return 1;
        }

        var rawDirectory = options.TryGetValue("raw", out var raw) && !string.IsNullOrWhiteSpace(raw)
            ? Path.GetFullPath(raw)
            : Path.Combine(workflowDirectory, "raw");
        var annotatedDirectory = options.TryGetValue("annotated", out var annotated) && !string.IsNullOrWhiteSpace(annotated)
            ? Path.GetFullPath(annotated)
            : Path.Combine(workflowDirectory, "annotated");

        if (!TryLoadSpec(options, workflowDirectory, out var spec, out var specPath, stderr))
        {
            return 1;
        }

        options.TryGetValue("image", out var onlyImage);
        var result = s_renderer.Render(rawDirectory, annotatedDirectory, spec!, onlyImage);
        foreach (var warning in result.Warnings)
        {
            stderr.WriteLine($"warning: {warning}");
        }

        foreach (var file in result.RenderedFiles)
        {
            stdout.WriteLine($"rendered {file}");
        }

        stdout.WriteLine($"spec: {specPath}");
        stdout.WriteLine($"{result.RenderedFiles.Count} image(s) rendered.");
        return 0;
    }

    private static int Validate(Dictionary<string, string?> options, TextWriter stdout, TextWriter stderr)
    {
        if (!TryGetWorkflowDirectory(options, out var workflowDirectory, stderr))
        {
            return 1;
        }

        var rawDirectory = options.TryGetValue("raw", out var raw) && !string.IsNullOrWhiteSpace(raw)
            ? Path.GetFullPath(raw)
            : Path.Combine(workflowDirectory, "raw");
        if (!TryLoadSpec(options, workflowDirectory, out var spec, out var specPath, stderr))
        {
            return 1;
        }

        var errors = new List<string>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var image in spec!.Images ?? [])
        {
            if (image is null || string.IsNullOrWhiteSpace(image.Source))
            {
                errors.Add("An image entry is missing 'source'.");
                continue;
            }

            var sourceName = Path.GetFileName(image.Source);
            if (!seen.Add(sourceName))
            {
                errors.Add($"Duplicate image entry for '{sourceName}'.");
            }

            if (!File.Exists(Path.Combine(rawDirectory, sourceName)))
            {
                errors.Add($"Raw screenshot not found: {Path.Combine(rawDirectory, sourceName)}");
            }

            foreach (var callout in image.Callouts ?? [])
            {
                if (!callout.Box.IsValid)
                {
                    errors.Add($"'{sourceName}': callout box must have positive width and height.");
                }
            }

            foreach (var highlight in image.Highlights ?? [])
            {
                if (!highlight.Box.IsValid)
                {
                    errors.Add($"'{sourceName}': highlight box must have positive width and height.");
                }
            }

            foreach (var redaction in image.Redactions ?? [])
            {
                if (!redaction.Box.IsValid)
                {
                    errors.Add($"'{sourceName}': redaction box must have positive width and height.");
                }
            }

            foreach (var arrow in image.Arrows ?? [])
            {
                if (MathF.Abs(arrow.From.X - arrow.To.X) < 1f && MathF.Abs(arrow.From.Y - arrow.To.Y) < 1f)
                {
                    errors.Add($"'{sourceName}': arrow 'from' and 'to' must be different points.");
                }
            }

            foreach (var zoom in image.Zooms ?? [])
            {
                if (!zoom.Source.IsValid || !zoom.Target.IsValid)
                {
                    errors.Add($"'{sourceName}': zoom source and target must have positive width and height.");
                }
            }

            if (image.Crop is { } crop && !crop.IsValid)
            {
                errors.Add($"'{sourceName}': crop must have positive width and height.");
            }
        }

        if (errors.Count > 0)
        {
            foreach (var error in errors)
            {
                stderr.WriteLine($"error: {error}");
            }

            stderr.WriteLine($"{errors.Count} validation error(s) in {specPath}.");
            return 1;
        }

        stdout.WriteLine($"spec: {specPath}");
        stdout.WriteLine($"{spec.Images?.Count ?? 0} image(s) validated.");
        return 0;
    }

    private static int ScaffoldSpec(Dictionary<string, string?> options, TextWriter stdout, TextWriter stderr)
    {
        if (!TryGetWorkflowDirectory(options, out var workflowDirectory, stderr))
        {
            return 1;
        }

        var rawDirectory = Path.Combine(workflowDirectory, "raw");
        if (!Directory.Exists(rawDirectory))
        {
            stderr.WriteLine($"error: raw folder not found: {rawDirectory}");
            return 1;
        }

        var workflowName = ResolveWorkflowName(workflowDirectory);
        var specPath = Path.Combine(workflowDirectory, Helper_WorkflowScreenshotName.GetAnnotationSpecFileName(workflowName));
        if (File.Exists(specPath) && !options.ContainsKey("force"))
        {
            stderr.WriteLine($"error: spec already exists: {specPath} (pass --force to overwrite)");
            return 1;
        }

        var rawFiles = Directory.GetFiles(rawDirectory, "*.png", SearchOption.TopDirectoryOnly)
            .OrderBy(path => Path.GetFileName(path), StringComparer.OrdinalIgnoreCase)
            .ToList();
        var spec = new Model_WorkflowScreenshotAnnotationSpec
        {
            Workflow = workflowName,
            Images = rawFiles
                .Select(path => new Model_WorkflowScreenshotImageAnnotation
                {
                    Source = Path.GetFileName(path),
                })
                .ToList(),
        };

        File.WriteAllText(specPath, JsonSerializer.Serialize(spec, WorkflowScreenshotJson.Options));
        stdout.WriteLine($"wrote {specPath} ({rawFiles.Count} image(s))");
        return 0;
    }

    private static int List(Dictionary<string, string?> options, TextWriter stdout, TextWriter stderr)
    {
        if (!TryGetWorkflowDirectory(options, out var workflowDirectory, stderr))
        {
            return 1;
        }

        var rawDirectory = Path.Combine(workflowDirectory, "raw");
        var workflowName = ResolveWorkflowName(workflowDirectory);
        var manifestPath = Path.Combine(workflowDirectory, Helper_WorkflowScreenshotName.GetManifestFileName(workflowName));
        stdout.WriteLine($"Workflow: {workflowName}");
        stdout.WriteLine($"Folder:   {workflowDirectory}");

        if (File.Exists(manifestPath))
        {
            var manifestStore = new Service_WorkflowScreenshotManifestStore();
            var manifest = manifestStore.Load(manifestPath);
            if (manifest is not null)
            {
                stdout.WriteLine($"Manifest: {manifestPath} ({manifest.Steps.Count} step(s))");
                foreach (var step in manifest.Steps)
                {
                    stdout.WriteLine($"  {step.StepNumber,3}  {step.FileName,-40}  {step.Trigger,-13}  {step.StepName ?? step.WindowTitle}");
                }

                return 0;
            }
        }

        stdout.WriteLine("Manifest: not found");
        if (Directory.Exists(rawDirectory))
        {
            foreach (var file in Directory.GetFiles(rawDirectory, "*.png").OrderBy(path => path, StringComparer.OrdinalIgnoreCase))
            {
                stdout.WriteLine($"  {Path.GetFileName(file)}");
            }
        }

        return 0;
    }

    private static int UnknownCommand(string command, TextWriter stderr)
    {
        stderr.WriteLine($"error: unknown command '{command}'. Run 'workflow-shots help'.");
        return 1;
    }

    private static bool TryGetWorkflowDirectory(
        Dictionary<string, string?> options,
        out string workflowDirectory,
        TextWriter stderr)
    {
        options.TryGetValue("workflow-dir", out var value);
        if (string.IsNullOrWhiteSpace(value))
        {
            stderr.WriteLine("error: --workflow-dir <dir> is required.");
            workflowDirectory = string.Empty;
            return false;
        }

        workflowDirectory = Path.GetFullPath(value);
        if (!Directory.Exists(workflowDirectory))
        {
            stderr.WriteLine($"error: workflow folder not found: {workflowDirectory}");
            return false;
        }

        return true;
    }

    private static bool TryLoadSpec(
        Dictionary<string, string?> options,
        string workflowDirectory,
        out Model_WorkflowScreenshotAnnotationSpec? spec,
        out string specPath,
        TextWriter stderr)
    {
        specPath = ResolveSpecPath(options, workflowDirectory, out var source);
        if (!File.Exists(specPath))
        {
            stderr.WriteLine($"error: annotation spec not found ({source}): {specPath}");
            spec = null;
            return false;
        }

        var json = File.ReadAllText(specPath);
        spec = JsonSerializer.Deserialize<Model_WorkflowScreenshotAnnotationSpec>(json, WorkflowScreenshotJson.Options)
            ?? throw new InvalidOperationException($"The annotation spec is empty or invalid: {specPath}");
        return true;
    }

    private static string ResolveSpecPath(
        Dictionary<string, string?> options,
        string workflowDirectory,
        out string source)
    {
        if (options.TryGetValue("spec", out var specOption) && !string.IsNullOrWhiteSpace(specOption))
        {
            source = "--spec";
            return Path.GetFullPath(specOption);
        }

        var workflowName = ResolveWorkflowName(workflowDirectory);
        var named = Path.Combine(workflowDirectory, Helper_WorkflowScreenshotName.GetAnnotationSpecFileName(workflowName));
        if (File.Exists(named))
        {
            source = "workflow spec";
            return named;
        }

        source = "default annotations.json";
        return Path.Combine(workflowDirectory, "annotations.json");
    }

    private static string ResolveWorkflowName(string workflowDirectory)
    {
        var manifestFiles = Directory.GetFiles(workflowDirectory, "*.json", SearchOption.TopDirectoryOnly)
            .Where(path => !path.EndsWith(".annotations.json", StringComparison.OrdinalIgnoreCase))
            .ToList();
        foreach (var manifestFile in manifestFiles)
        {
            try
            {
                var manifest = new Service_WorkflowScreenshotManifestStore().Load(manifestFile);
                if (!string.IsNullOrWhiteSpace(manifest?.WorkflowName))
                {
                    return manifest.WorkflowName;
                }
            }
            catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException)
            {
                // Ignore non-manifest JSON files in the folder.
            }
        }

        return Path.GetFileName(workflowDirectory.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
    }

    private static Dictionary<string, string?> ParseOptions(string[] args)
    {
        var options = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);
        for (var i = 0; i < args.Length; i++)
        {
            var arg = args[i];
            if (!arg.StartsWith("--", StringComparison.Ordinal))
            {
                continue;
            }

            var key = arg[2..];
            string? value = null;
            if (i + 1 < args.Length && !args[i + 1].StartsWith("--", StringComparison.Ordinal))
            {
                value = args[++i];
            }

            options[key] = value;
        }

        return options;
    }
}
