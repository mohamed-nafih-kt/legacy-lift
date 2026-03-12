using LegacyLift.Core.Interfaces;
using LegacyLift.Core.Models;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.SemanticKernel;
using Microsoft.SemanticKernel.ChatCompletion;
using System.Text.Json;

namespace LegacyLift.Agents;

/// <summary>
/// Validation Agent — verifies the modernized code is correct by
/// comparing with original, checking for issues, and scoring confidence.
/// </summary>
public class ValidationAgent : IModernizationAgent
{
    private readonly Kernel? _kernel;
    private readonly ILogger<ValidationAgent> _logger;
    private readonly bool _useMock;

    public string Name => "Validation Agent";
    public string Description => "Verifies correctness of modernized code";

    public ValidationAgent(ILogger<ValidationAgent> logger, Kernel? kernel = null)
    {
        _logger = logger;
        _kernel = kernel;
        _useMock = kernel == null;
    }

    public async Task<AgentOutput> ExecuteAsync(AgentInput input, CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("Validation Agent verifying modernized code");
        var job = input.Job;

        try
        {
            if (input.PreviousRefactor == null)
                throw new InvalidOperationException("Validation Agent requires Refactor Agent results");

            job?.AddLog(Name, "Comparing original and modernized code for correctness...", "info");

            ValidationResult result;

            if (_useMock)
            {
                result = GenerateMockValidation(input.Files, input.PreviousRefactor, input.PreviousTests);
            }
            else
            {
                result = await ValidateWithAI(input.Files, input.PreviousRefactor, cancellationToken);
            }

            _logger.LogInformation("Validation Agent complete: Valid={Valid}, Confidence={Score:P0}, Issues={Issues}",
                result.IsValid, result.ConfidenceScore, result.Issues.Count);

            job?.AddLog(Name, $"Confidence score: {result.ConfidenceScore * 100:F0}%", result.IsValid ? "success" : "warning");
            job?.AddLog(Name, $"Found {result.Issues.Count(i => i.Severity == "Warning")} warnings, {result.Issues.Count(i => i.Severity == "Info")} info notes", "info");

            return new AgentOutput
            {
                Success = true,
                Validation = result,
                RawResponse = JsonSerializer.Serialize(result, new JsonSerializerOptions { WriteIndented = true })
            };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Validation Agent failed");
            job?.AddLog(Name, $"Error: {ex.Message}", "warning");
            return new AgentOutput { Success = false, ErrorMessage = ex.Message };
        }
    }

    private async Task<ValidationResult> ValidateWithAI(
        List<CodeFile> originalFiles, RefactorResult refactor, CancellationToken ct)
    {
        var original = string.Join("\n---\n", originalFiles.Select(f => $"// {EscapeForSemanticKernelTemplate(f.FilePath)}\n{EscapeForSemanticKernelTemplate(f.Content)}"));
        var modernized = string.Join("\n---\n", refactor.ModernizedFiles.Select(f => $"// {EscapeForSemanticKernelTemplate(f.FilePath)}\n{EscapeForSemanticKernelTemplate(f.Content)}"));

        var prompt = $@"You are a .NET code reviewer. Compare the original legacy code with the modernized .NET 8 version.

ORIGINAL:
{original}

MODERNIZED:
{modernized}

Check for:
1. Business logic preservation (nothing should be changed functionally)
2. Correct .NET 8 API usage
3. Proper async/await patterns
4. No missing error handling
5. No security issues introduced

Respond in JSON:
{{
  ""isValid"": true/false,
  ""confidenceScore"": 0.0–1.0,
  ""issues"": [
    {{ ""severity"": ""Error|Warning|Info"", ""message"": ""..."", ""file"": ""..."", ""line"": null }}
  ],
  ""summary"": ""Overall assessment""
}}";

        var json = await GetChatCompletionAsync(prompt, ct);

        return JsonSerializer.Deserialize<ValidationResult>(json, new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true
        }) ?? GenerateMockValidation(new(), new(), null);
    }

    private async Task<string> GetChatCompletionAsync(string prompt, CancellationToken ct)
    {
        var chatService = _kernel!.GetRequiredService<IChatCompletionService>();
        var chat = new ChatHistory();
        chat.AddUserMessage(prompt);
        var response = await chatService.GetChatMessageContentAsync(chat, cancellationToken: ct);
        return response.Content ?? "{}";
    }

    private static string EscapeForSemanticKernelTemplate(string input) =>
        input.Replace("{", "{{").Replace("}", "}}");

    private ValidationResult GenerateMockValidation(
        List<CodeFile> originals, RefactorResult refactor, TestResult? tests)
    {
        var issues = new List<ValidationIssue>();
        var score = 0.85;

        // Check each modernized file for common issues
        foreach (var file in refactor.ModernizedFiles)
        {
            // Check for leftover legacy references
            if (file.Content.Contains("System.Web"))
            {
                issues.Add(new ValidationIssue
                {
                    Severity = "Warning",
                    Message = "Residual System.Web reference detected — should use Microsoft.AspNetCore",
                    File = file.FilePath
                });
                score -= 0.05;
            }

            // Check async consistency
            if (file.Content.Contains("async") && !file.Content.Contains("await"))
            {
                issues.Add(new ValidationIssue
                {
                    Severity = "Warning",
                    Message = "Async method without await — may run synchronously",
                    File = file.FilePath
                });
                score -= 0.03;
            }

            // Positive checks
            if (file.Content.Contains("IConfiguration"))
            {
                issues.Add(new ValidationIssue
                {
                    Severity = "Info",
                    Message = "Correctly using IConfiguration for app settings",
                    File = file.FilePath
                });
            }

            if (file.Content.Contains("ControllerBase") || file.Content.Contains("[ApiController]"))
            {
                issues.Add(new ValidationIssue
                {
                    Severity = "Info",
                    Message = "Correctly using ASP.NET Core controller patterns",
                    File = file.FilePath
                });
            }
        }

        // Test coverage check
        if (tests != null && tests.TestCount > 0)
        {
            score += 0.05;
            issues.Add(new ValidationIssue
            {
                Severity = "Info",
                Message = $"Test coverage: {tests.TestCount} tests generated",
                File = "Tests"
            });
        }

        score = Math.Clamp(score, 0.0, 1.0);

        return new ValidationResult
        {
            IsValid = score >= 0.7 && !issues.Any(i => i.Severity == "Error"),
            ConfidenceScore = Math.Round(score, 2),
            Issues = issues,
            Summary = score >= 0.8
                ? $"Modernization looks good! {refactor.FilesModified} files successfully migrated to .NET 8 with {issues.Count(i => i.Severity == "Warning")} minor warnings."
                : $"Modernization completed with some concerns. Review {issues.Count(i => i.Severity == "Warning")} warnings before deployment."
        };
    }
}
