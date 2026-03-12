namespace LegacyLift.Core.Models;

/// <summary>
/// Output of the Strategy Agent — the modernization plan.
/// </summary>
public class ModernizationPlan
{
    public string Approach { get; set; } = string.Empty;
    public string RiskLevel { get; set; } = "Medium";
    public int EstimatedEffortHours { get; set; }
    public List<ModernizationStep> Steps { get; set; } = new();
    public List<string> Risks { get; set; } = new();
    public List<string> Recommendations { get; set; } = new();
}

public class ModernizationStep
{
    public int Order { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string Priority { get; set; } = "Medium";
}
