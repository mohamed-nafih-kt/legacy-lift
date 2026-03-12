namespace LegacyLift.Core.Models;

/// <summary>
/// Tracks the overall modernization job and each agent's status.
/// </summary>
public class ModernizationJob
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public JobStatus Status { get; set; } = JobStatus.Pending;
    public string CurrentAgent { get; set; } = string.Empty;

    // Input
    public List<CodeFile> OriginalFiles { get; set; } = new();

    // Per-agent status tracking for the UI
    public AgentStatus DiscoveryStatus { get; set; } = new() { AgentName = "Discovery Agent" };
    public AgentStatus SecurityStatus { get; set; } = new() { AgentName = "Security Agent" };
    public AgentStatus StrategyStatus { get; set; } = new() { AgentName = "Strategy Agent" };
    public AgentStatus RefactorStatus { get; set; } = new() { AgentName = "Refactor Agent" };
    public AgentStatus TestStatus { get; set; } = new() { AgentName = "Test Agent" };
    public AgentStatus ValidationStatus { get; set; } = new() { AgentName = "Validation Agent" };

    // Agent communication log — shows what each agent is "thinking"
    // Thread-safe: background agents write via AddLog, controller reads during status polling.
    private readonly object _logLock = new();
    private readonly List<AgentLogEntry> _agentLogs = new();

    public List<AgentLogEntry> AgentLogs
    {
        get { lock (_logLock) { return _agentLogs.ToList(); } }
        set { lock (_logLock) { _agentLogs.Clear(); _agentLogs.AddRange(value); } }
    }

    /// <summary>
    /// Optional callback invoked whenever a log entry is added.
    /// Used by SignalR to push real-time updates to connected clients.
    /// </summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public Action<AgentLogEntry>? OnLogAdded { get; set; }

    /// <summary>
    /// Optional callback invoked whenever agent status changes.
    /// </summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public Action<string, string>? OnStatusChanged { get; set; }

    // Results (populated as agents complete)
    public AnalysisResult? AnalysisResult { get; set; }
    public ModernizationPlan? ModernizationPlan { get; set; }
    public RefactorResult? RefactorResult { get; set; }
    public TestResult? TestResult { get; set; }
    public ValidationResult? ValidationResult { get; set; }

    // Security scanning results
    public SecurityResult? SecurityResult { get; set; }

    public string? ErrorMessage { get; set; }

    /// <summary>
    /// Helper to append a log entry from an agent.
    /// Also fires the OnLogAdded callback for SignalR streaming.
    /// </summary>
    public void AddLog(string agent, string message, string type = "info")
    {
        var entry = new AgentLogEntry
        {
            Timestamp = DateTime.UtcNow,
            Agent = agent,
            Message = message,
            Type = type
        };
        lock (_logLock) { _agentLogs.Add(entry); }
        OnLogAdded?.Invoke(entry);
    }
}

public class AgentLogEntry
{
    public DateTime Timestamp { get; set; }
    public string Agent { get; set; } = string.Empty;
    public string Message { get; set; } = string.Empty;
    public string Type { get; set; } = "info"; // info, success, warning, detail
}

public class AgentStatus
{
    public string AgentName { get; set; } = string.Empty;
    public AgentState State { get; set; } = AgentState.Pending;
    public string Message { get; set; } = "Waiting...";
    public DateTime? StartedAt { get; set; }
    public DateTime? CompletedAt { get; set; }
    public double ProgressPercent { get; set; }
}

public enum JobStatus
{
    Pending,
    Running,
    Completed,
    Failed
}

public enum AgentState
{
    Pending,
    Running,
    Completed,
    Failed,
    Skipped
}
