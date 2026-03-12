namespace LegacyLift.Core.Models;

/// <summary>
/// Output of the Refactor Agent — modernized code files.
/// </summary>
public class RefactorResult
{
    public List<CodeFile> ModernizedFiles { get; set; } = new();
    public List<string> ChangesApplied { get; set; } = new();
    public string TargetFramework { get; set; } = "net8.0";
    public int FilesModified { get; set; }
    public string Summary { get; set; } = string.Empty;

    // Metrics for the dashboard
    public int OriginalLinesOfCode { get; set; }
    public int ModernizedLinesOfCode { get; set; }
    public int AsyncMethodsAdded { get; set; }
    public int LegacyApisReplaced { get; set; }
    public int DependencyInjectionPoints { get; set; }
    public List<string> GeneratedFiles { get; set; } = new();

    // AI-generated plain-English explanations of each transformation
    public List<TransformationExplanation> Explanations { get; set; } = new();
}

public class TransformationExplanation
{
    public string Title { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string Category { get; set; } = string.Empty;  // architecture, async, di, security, data
    public string Impact { get; set; } = string.Empty;     // High, Medium, Low
}
