namespace LegacyLift.Core.Models;

/// <summary>
/// Output of the Discovery Agent — what was found in the codebase.
/// </summary>
public class AnalysisResult
{
    public List<string> Classes { get; set; } = new();
    public List<string> Dependencies { get; set; } = new();
    public List<string> Patterns { get; set; } = new();
    public List<string> Frameworks { get; set; } = new();
    public string Summary { get; set; } = string.Empty;
    public int TotalFiles { get; set; }
    public int TotalLinesOfCode { get; set; }

    // Roslyn-powered deep analysis metrics
    public int TotalMethods { get; set; }
    public int TotalProperties { get; set; }
    public int SyncMethodCount { get; set; }
    public int LegacyApiUsages { get; set; }
    public double AverageCyclomaticComplexity { get; set; }
    public List<string> InheritanceHierarchy { get; set; } = new();
    public List<string> NamespacesFound { get; set; } = new();

    // Mermaid class diagram generated from Roslyn analysis
    public string DependencyGraph { get; set; } = string.Empty;

    // NuGet package migration map: legacy → modern
    public List<NuGetMigration> NuGetMigrations { get; set; } = new();
}

public class NuGetMigration
{
    public string LegacyPackage { get; set; } = string.Empty;
    public string ModernPackage { get; set; } = string.Empty;
    public string Notes { get; set; } = string.Empty;
    public string Category { get; set; } = string.Empty; // framework, data, web, etc.
}
