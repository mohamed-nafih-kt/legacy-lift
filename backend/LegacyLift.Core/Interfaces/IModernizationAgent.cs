using LegacyLift.Core.Models;

namespace LegacyLift.Core.Interfaces;

/// <summary>
/// Common interface for all modernization agents.
/// Each agent takes input files + context and produces typed output.
/// </summary>
public interface IModernizationAgent
{
    string Name { get; }
    string Description { get; }
    Task<AgentOutput> ExecuteAsync(AgentInput input, CancellationToken cancellationToken = default);
}

/// <summary>
/// Input passed to each agent.
/// </summary>
public class AgentInput
{
    public List<CodeFile> Files { get; set; } = new();
    public AnalysisResult? PreviousAnalysis { get; set; }
    public SecurityResult? PreviousSecurity { get; set; }
    public ModernizationPlan? PreviousPlan { get; set; }
    public RefactorResult? PreviousRefactor { get; set; }
    public TestResult? PreviousTests { get; set; }
    /// <summary>Reference to the parent job so agents can emit log entries.</summary>
    public ModernizationJob? Job { get; set; }
}

/// <summary>
/// Generic output wrapper from any agent.
/// </summary>
public class AgentOutput
{
    public bool Success { get; set; }
    public string RawResponse { get; set; } = string.Empty;
    public AnalysisResult? Analysis { get; set; }
    public SecurityResult? Security { get; set; }
    public ModernizationPlan? Plan { get; set; }
    public RefactorResult? Refactor { get; set; }
    public TestResult? Tests { get; set; }
    public ValidationResult? Validation { get; set; }
    public string? ErrorMessage { get; set; }

    // ── Diagnostics ──
    /// <summary>Agent self-assessed confidence (0.0–1.0).</summary>
    public double ConfidenceScore { get; set; } = 1.0;
    /// <summary>Which model actually serviced this request (e.g. "gpt-5-mini", "claude-sonnet", "mock").</summary>
    public string ModelUsed { get; set; } = "mock";
    /// <summary>Estimated token cost for AI calls in this agent run.</summary>
    public int TokensUsed { get; set; }
    /// <summary>Wall-clock duration of the agent in milliseconds.</summary>
    public long DurationMs { get; set; }
    /// <summary>If the primary model failed and we fell back, the reason is recorded here.</summary>
    public string? FallbackReason { get; set; }
}

/// <summary>
/// Result of the automated build gate — compiles and tests the generated output.
/// </summary>
public class BuildGateResult
{
    public bool CompileSuccess { get; set; }
    public bool TestsPass { get; set; }
    public string CompileOutput { get; set; } = string.Empty;
    public string TestOutput { get; set; } = string.Empty;
    public List<string> Errors { get; set; } = new();
    public List<string> Warnings { get; set; } = new();
}
