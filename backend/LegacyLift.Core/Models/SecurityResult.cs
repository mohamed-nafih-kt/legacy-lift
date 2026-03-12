namespace LegacyLift.Core.Models;

/// <summary>
/// Output of the Security Agent — vulnerabilities detected in legacy code.
/// </summary>
public class SecurityResult
{
    public List<SecurityVulnerability> Vulnerabilities { get; set; } = new();
    public int CriticalCount { get; set; }
    public int HighCount { get; set; }
    public int MediumCount { get; set; }
    public int LowCount { get; set; }
    public string OverallRiskLevel { get; set; } = "Low";  // Critical, High, Medium, Low
    public string Summary { get; set; } = string.Empty;
    public double SecurityScore { get; set; } = 100.0;     // 0-100, higher is better
}

public class SecurityVulnerability
{
    public string Id { get; set; } = string.Empty;           // e.g. "SQL-001"
    public string Title { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string Severity { get; set; } = "Medium";         // Critical, High, Medium, Low
    public string Category { get; set; } = string.Empty;     // SQL Injection, XSS, etc.
    public string File { get; set; } = string.Empty;
    public int? Line { get; set; }
    public string CodeSnippet { get; set; } = string.Empty;
    public string Recommendation { get; set; } = string.Empty;
    public string CweId { get; set; } = string.Empty;        // e.g. "CWE-89"
}
