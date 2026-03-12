namespace LegacyLift.Core.Models;

/// <summary>
/// Configuration for multi-model fallback routing.
/// Primary model (Azure OpenAI/GPT-5-mini) → fallback (Claude) on timeout or low confidence.
/// </summary>
public class ModelFallbackSettings
{
    /// <summary>Primary model name (e.g. "gpt-5-mini" or "mock").</summary>
    public string PrimaryModel { get; set; } = "mock";

    /// <summary>Fallback model name (e.g. "claude-sonnet-4-20250514").</summary>
    public string FallbackModel { get; set; } = "claude-sonnet-4-20250514";

    /// <summary>Whether fallback is configured and should be attempted.</summary>
    public bool FallbackEnabled { get; set; }

    /// <summary>If primary returns confidence below this, trigger fallback (0.0–1.0).</summary>
    public double ConfidenceThreshold { get; set; } = 0.6;

    /// <summary>Timeout in seconds before falling back to secondary model.</summary>
    public int TimeoutSeconds { get; set; } = 30;
}
