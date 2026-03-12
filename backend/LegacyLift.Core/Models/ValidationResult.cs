namespace LegacyLift.Core.Models;

/// <summary>
/// Output of the Validation Agent — verification of modernized code.
/// </summary>
public class ValidationResult
{
    public bool IsValid { get; set; }
    public double ConfidenceScore { get; set; }
    public List<ValidationIssue> Issues { get; set; } = new();
    public string Summary { get; set; } = string.Empty;
}

public class ValidationIssue
{
    public string Severity { get; set; } = "Warning"; // Error, Warning, Info
    public string Message { get; set; } = string.Empty;
    public string File { get; set; } = string.Empty;
    public int? Line { get; set; }
}
