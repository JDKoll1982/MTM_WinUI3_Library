using MTM_WinUI3_Library.Factory_Wayfinding.Core;

namespace MTM_WinUI3_Library.Factory_Wayfinding.Infrastructure;

/// <summary>
/// Configuration for the WinUI Factory Wayfinding adapter. The effective map source follows one
/// precedence: <see cref="ValidatedMap"/> wins over <see cref="MapFilePath"/>, and
/// <see cref="MapFilePath"/> wins over a complete <see cref="SiteRoot"/> plus
/// <see cref="Site"/> pair. Registration enforces the same rule as every load applies, and a
/// source that loses precedence is never read, opened or validated,
/// and never chooses the plan image folder. A blank value counts as not set for every source
/// setting, and a lone <see cref="SiteRoot"/> or <see cref="Site"/> is rejected at registration.
/// </summary>
public sealed class FactoryWayfindingOptions
{
    /// <summary>
    /// Highest-precedence source: an already validated read-only map snapshot. Its plan images are
    /// read from <see cref="PlanDirectory"/> when set, otherwise from maps/&lt;site&gt; under the
    /// application base directory.
    /// </summary>
    public FactoryMap? ValidatedMap { get; set; }

    /// <summary>
    /// Second source: path to a local map.json file, whose plan files must sit in the same
    /// directory and are read from that directory. Ignored when <see cref="ValidatedMap"/> is set.
    /// </summary>
    public string? MapFilePath { get; set; }

    /// <summary>
    /// First half of the lowest-precedence source. Only meaningful together with
    /// <see cref="Site"/>, and either half alone is rejected at registration. Ignored when
    /// <see cref="ValidatedMap"/> or <see cref="MapFilePath"/> is set; a site pair reads its plan
    /// images from &lt;SiteRoot&gt;/&lt;Site&gt;.
    /// </summary>
    public string? SiteRoot { get; set; }

    /// <summary>
    /// Second half of the lowest-precedence source. Only meaningful together with
    /// <see cref="SiteRoot"/>, and either half alone is rejected at registration. Ignored when
    /// <see cref="ValidatedMap"/> or <see cref="MapFilePath"/> is set.
    /// </summary>
    public string? Site { get; set; }

    /// <summary>
    /// Explicit floor plan directory for <see cref="ValidatedMap"/> only. It is ignored when the
    /// effective source is <see cref="MapFilePath"/> or the <see cref="SiteRoot"/> plus
    /// <see cref="Site"/> pair.
    /// </summary>
    public string? PlanDirectory { get; set; }

    /// <summary>Maximum number of search results returned to the page.</summary>
    public int SearchLimit { get; set; } = 50;

    /// <summary>Debounce interval for local asset search.</summary>
    public TimeSpan SearchDebounce { get; set; } = TimeSpan.FromMilliseconds(150);

    /// <summary>Maximum accepted satellite accuracy in metres.</summary>
    public double MaximumGpsAccuracyMetres { get; set; } = 50d;
}
