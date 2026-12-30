using MTM_WinUI3_Library.Factory_Wayfinding.Core;

namespace MTM_WinUI3_Library.Factory_Wayfinding.Infrastructure;

/// <summary>
/// Configuration for the WinUI Factory Wayfinding adapter. Supply a validated map snapshot for
/// demos, a local map file path, or a configured local site root plus site name.
/// </summary>
public sealed class FactoryWayfindingOptions
{
    /// <summary>An already validated read-only map snapshot. Takes precedence over file paths.</summary>
    public FactoryMap? ValidatedMap { get; set; }

    /// <summary>Path to a local map.json file. Its plan files must be in the same directory.</summary>
    public string? MapFilePath { get; set; }

    /// <summary>Configured local site root containing &lt;site&gt;/map.json and its plan.</summary>
    public string? SiteRoot { get; set; }

    /// <summary>Site folder name below <see cref="SiteRoot"/>.</summary>
    public string? Site { get; set; }

    /// <summary>Optional explicit directory containing the floor plan files.</summary>
    public string? PlanDirectory { get; set; }

    /// <summary>Maximum number of search results returned to the page.</summary>
    public int SearchLimit { get; set; } = 50;

    /// <summary>Debounce interval for local asset search.</summary>
    public TimeSpan SearchDebounce { get; set; } = TimeSpan.FromMilliseconds(150);

    /// <summary>Maximum accepted satellite accuracy in metres.</summary>
    public double MaximumGpsAccuracyMetres { get; set; } = 50d;
}
