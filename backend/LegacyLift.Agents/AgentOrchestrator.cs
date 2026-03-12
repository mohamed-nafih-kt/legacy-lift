using LegacyLift.Core.Interfaces;
using LegacyLift.Core.Models;
using Microsoft.Extensions.Logging;
using System.Diagnostics;

namespace LegacyLift.Agents;

/// <summary>
/// Orchestrator — runs all 6 agents in sequence, tracking progress
/// on the ModernizationJob so the frontend can poll for updates.
/// </summary>
public class AgentOrchestrator
{
    private readonly DiscoveryAgent _discovery;
    private readonly SecurityAgent _security;
    private readonly StrategyAgent _strategy;
    private readonly RefactorAgent _refactor;
    private readonly TestAgent _test;
    private readonly ValidationAgent _validation;
    private readonly ILogger<AgentOrchestrator> _logger;

    /// <summary>Per-agent diagnostics collected during the pipeline run.</summary>
    public List<AgentDiagnostic> Diagnostics { get; } = new();

    public AgentOrchestrator(
        DiscoveryAgent discovery,
        SecurityAgent security,
        StrategyAgent strategy,
        RefactorAgent refactor,
        TestAgent test,
        ValidationAgent validation,
        ILogger<AgentOrchestrator> logger)
    {
        _discovery = discovery;
        _security = security;
        _strategy = strategy;
        _refactor = refactor;
        _test = test;
        _validation = validation;
        _logger = logger;
    }

    /// <summary>
    /// Run the full modernization pipeline. Updates job status in-place
    /// so the frontend can poll for progress.
    /// </summary>
    public async Task RunAsync(ModernizationJob job, CancellationToken ct = default)
    {
        job.Status = JobStatus.Running;
        Diagnostics.Clear();
        _logger.LogInformation("Starting modernization pipeline for job {JobId} with {Files} files",
            job.Id, job.OriginalFiles.Count);

        try
        {
            // ── 1. Discovery Agent ──
            await RunAgentStep(job, job.DiscoveryStatus, async () =>
            {
                job.CurrentAgent = _discovery.Name;
                var input = new AgentInput { Files = job.OriginalFiles, Job = job };
                var output = await _discovery.ExecuteAsync(input, ct);

                if (!output.Success) throw new Exception(output.ErrorMessage);
                job.AnalysisResult = output.Analysis;
                return output;
            });

            // ── 1.5 Security Agent ──
            await RunAgentStep(job, job.SecurityStatus, async () =>
            {
                job.CurrentAgent = _security.Name;
                var input = new AgentInput
                {
                    Files = job.OriginalFiles,
                    PreviousAnalysis = job.AnalysisResult,
                    Job = job
                };
                var output = await _security.ExecuteAsync(input, ct);

                if (!output.Success) throw new Exception(output.ErrorMessage);
                job.SecurityResult = output.Security;
                return output;
            });

            // ── 2. Strategy Agent ──
            await RunAgentStep(job, job.StrategyStatus, async () =>
            {
                job.CurrentAgent = _strategy.Name;
                var input = new AgentInput
                {
                    Files = job.OriginalFiles,
                    PreviousAnalysis = job.AnalysisResult,
                    PreviousSecurity = job.SecurityResult,
                    Job = job
                };
                var output = await _strategy.ExecuteAsync(input, ct);

                if (!output.Success) throw new Exception(output.ErrorMessage);
                job.ModernizationPlan = output.Plan;
                return output;
            });

            // ── 3. Refactor Agent ──
            await RunAgentStep(job, job.RefactorStatus, async () =>
            {
                job.CurrentAgent = _refactor.Name;
                var input = new AgentInput
                {
                    Files = job.OriginalFiles,
                    PreviousPlan = job.ModernizationPlan,
                    Job = job
                };
                var output = await _refactor.ExecuteAsync(input, ct);

                if (!output.Success) throw new Exception(output.ErrorMessage);
                job.RefactorResult = output.Refactor;
                return output;
            });

            // ── 4. Test Agent ──
            await RunAgentStep(job, job.TestStatus, async () =>
            {
                job.CurrentAgent = _test.Name;
                var input = new AgentInput
                {
                    Files = job.OriginalFiles,
                    PreviousRefactor = job.RefactorResult,
                    Job = job
                };
                var output = await _test.ExecuteAsync(input, ct);

                if (!output.Success) throw new Exception(output.ErrorMessage);
                job.TestResult = output.Tests;
                return output;
            });

            // ── 5. Validation Agent ──
            await RunAgentStep(job, job.ValidationStatus, async () =>
            {
                job.CurrentAgent = _validation.Name;
                var input = new AgentInput
                {
                    Files = job.OriginalFiles,
                    PreviousRefactor = job.RefactorResult,
                    PreviousTests = job.TestResult,
                    Job = job
                };
                var output = await _validation.ExecuteAsync(input, ct);

                if (!output.Success) throw new Exception(output.ErrorMessage);
                job.ValidationResult = output.Validation;
                return output;
            });

            // All done — fire a special "JobCompleted" event
            job.Status = JobStatus.Completed;
            job.CurrentAgent = "Complete";
            job.OnStatusChanged?.Invoke("Pipeline", "JobCompleted");
            _logger.LogInformation("Modernization pipeline completed for job {JobId}", job.Id);
        }
        catch (Exception ex)
        {
            job.Status = JobStatus.Failed;
            job.ErrorMessage = ex.Message;
            job.OnStatusChanged?.Invoke("Pipeline", "JobFailed");
            _logger.LogError(ex, "Pipeline failed for job {JobId}", job.Id);
        }
    }

    private async Task RunAgentStep(ModernizationJob job, AgentStatus status, Func<Task<AgentOutput>> action)
    {
        status.State = AgentState.Running;
        status.StartedAt = DateTime.UtcNow;
        status.Message = "Processing...";
        status.ProgressPercent = 50;
        job.OnStatusChanged?.Invoke(status.AgentName, "Running");

        var sw = Stopwatch.StartNew();
        try
        {
            var output = await action();
            sw.Stop();
            output.DurationMs = sw.ElapsedMilliseconds;

            status.State = AgentState.Completed;
            status.Message = "Done";
            status.ProgressPercent = 100;
            status.CompletedAt = DateTime.UtcNow;
            job.OnStatusChanged?.Invoke(status.AgentName, "Completed");

            Diagnostics.Add(new AgentDiagnostic
            {
                AgentName = status.AgentName,
                DurationMs = sw.ElapsedMilliseconds,
                ConfidenceScore = output.ConfidenceScore,
                ModelUsed = output.ModelUsed,
                TokensUsed = output.TokensUsed,
                FallbackReason = output.FallbackReason,
                Success = true
            });

            // Small delay so the UI can show the progress transition
            await Task.Delay(500);
        }
        catch (Exception ex)
        {
            sw.Stop();
            status.State = AgentState.Failed;
            status.Message = ex.Message;
            status.ProgressPercent = 0;
            status.CompletedAt = DateTime.UtcNow;
            job.OnStatusChanged?.Invoke(status.AgentName, "Failed");

            Diagnostics.Add(new AgentDiagnostic
            {
                AgentName = status.AgentName,
                DurationMs = sw.ElapsedMilliseconds,
                Success = false,
                FallbackReason = ex.Message
            });

            throw;
        }
    }
}

/// <summary>
/// Per-agent diagnostic data exposed in the results API.
/// </summary>
public class AgentDiagnostic
{
    public string AgentName { get; set; } = "";
    public long DurationMs { get; set; }
    public double ConfidenceScore { get; set; } = 1.0;
    public string ModelUsed { get; set; } = "mock";
    public int TokensUsed { get; set; }
    public string? FallbackReason { get; set; }
    public bool Success { get; set; }
}
