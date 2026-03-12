using LegacyLift.Core.Interfaces;
using LegacyLift.Core.Models;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.SemanticKernel;
using Microsoft.SemanticKernel.ChatCompletion;
using System.Text.Json;

namespace LegacyLift.Agents;

/// <summary>
/// Strategy Agent — analyzes the discovery results and creates
/// a modernization plan with approach, risks, and steps.
/// </summary>
public class StrategyAgent : IModernizationAgent
{
    private readonly Kernel? _kernel;
    private readonly ILogger<StrategyAgent> _logger;
    private readonly bool _useMock;

    public string Name => "Strategy Agent";
    public string Description => "Analyzes complexity and recommends modernization approach";

    public StrategyAgent(ILogger<StrategyAgent> logger, Kernel? kernel = null)
    {
        _logger = logger;
        _kernel = kernel;
        _useMock = kernel == null;
    }

    public async Task<AgentOutput> ExecuteAsync(AgentInput input, CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("Strategy Agent creating modernization plan");
        var job = input.Job;

        try
        {
            if (input.PreviousAnalysis == null)
                throw new InvalidOperationException("Strategy Agent requires Discovery Agent results");

            job?.AddLog(Name, $"Analyzing {input.PreviousAnalysis.Classes.Count} classes and {input.PreviousAnalysis.Dependencies.Count} dependencies...", "info");

            ModernizationPlan plan;

            if (_useMock)
            {
                plan = GenerateMockPlan(input.PreviousAnalysis);
            }
            else
            {
                plan = await PlanWithAI(input.PreviousAnalysis, cancellationToken);
            }

            _logger.LogInformation("Strategy Agent created plan with {Steps} steps, risk: {Risk}",
                plan.Steps.Count, plan.RiskLevel);

            job?.AddLog(Name, $"Risk assessment: {plan.RiskLevel} — estimated {plan.EstimatedEffortHours}h effort", "info");
            job?.AddLog(Name, $"Created {plan.Steps.Count}-step migration plan", "success");

            return new AgentOutput
            {
                Success = true,
                Plan = plan,
                RawResponse = JsonSerializer.Serialize(plan, new JsonSerializerOptions { WriteIndented = true })
            };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Strategy Agent failed");
            job?.AddLog(Name, $"Error: {ex.Message}", "warning");
            return new AgentOutput { Success = false, ErrorMessage = ex.Message };
        }
    }

    private async Task<ModernizationPlan> PlanWithAI(AnalysisResult analysis, CancellationToken ct)
    {
        var prompt = $@"You are a .NET modernization architect. Based on this codebase analysis, create a modernization plan.

ANALYSIS:
- Classes: {EscapeForSemanticKernelTemplate(string.Join(", ", analysis.Classes))}
- Dependencies: {EscapeForSemanticKernelTemplate(string.Join(", ", analysis.Dependencies))}
- Patterns: {EscapeForSemanticKernelTemplate(string.Join(", ", analysis.Patterns))}
- Total files: {analysis.TotalFiles}
- Total lines: {analysis.TotalLinesOfCode}
- Summary: {EscapeForSemanticKernelTemplate(analysis.Summary)}

Create a modernization plan to migrate from .NET Framework to .NET 8. Respond in JSON:
{{
  ""approach"": ""Description of the overall approach"",
  ""riskLevel"": ""Low|Medium|High"",
  ""estimatedEffortHours"": 0,
  ""steps"": [
    {{ ""order"": 1, ""name"": ""Step name"", ""description"": ""What to do"", ""priority"": ""High|Medium|Low"" }}
  ],
  ""risks"": [""list of risks""],
  ""recommendations"": [""list of recommendations""]
}}";

        var json = await GetChatCompletionAsync(prompt, ct);

        return JsonSerializer.Deserialize<ModernizationPlan>(json, new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true
        }) ?? GenerateMockPlan(analysis);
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

    private ModernizationPlan GenerateMockPlan(AnalysisResult analysis)
    {
        return new ModernizationPlan
        {
            Approach = "Incremental migration from .NET Framework to .NET 8 with in-place upgrades. " +
                       "Replace legacy APIs with modern equivalents, convert synchronous code to async/await, " +
                       "and adopt dependency injection throughout.",
            RiskLevel = analysis.TotalLinesOfCode > 500 ? "Medium" : "Low",
            EstimatedEffortHours = analysis.TotalLinesOfCode / 10,
            Steps = new List<ModernizationStep>
            {
                new() { Order = 1, Name = "Update project format", Description = "Convert from old .csproj to SDK-style project targeting net8.0", Priority = "High" },
                new() { Order = 2, Name = "Replace System.Web", Description = "Replace System.Web dependencies with ASP.NET Core equivalents", Priority = "High" },
                new() { Order = 3, Name = "Modernize data access", Description = "Replace SqlConnection/ADO.NET with Entity Framework Core", Priority = "High" },
                new() { Order = 4, Name = "Add async/await", Description = "Convert synchronous methods to async patterns", Priority = "Medium" },
                new() { Order = 5, Name = "Apply dependency injection", Description = "Replace static classes and service locators with constructor injection", Priority = "Medium" },
                new() { Order = 6, Name = "Update configuration", Description = "Replace Web.config/ConfigurationManager with appsettings.json + IConfiguration", Priority = "Medium" },
                new() { Order = 7, Name = "Add modern middleware", Description = "Add error handling, logging, and health check middleware", Priority = "Low" }
            },
            Risks = new List<string>
            {
                "Business logic changes during refactoring may introduce bugs",
                "Third-party libraries may not have .NET 8 equivalents",
                "Database connection strings and config may need Azure-specific updates"
            },
            Recommendations = new List<string>
            {
                "Run comprehensive tests after each migration step",
                "Keep the modernized code functionally equivalent before adding new features",
                "Use the .NET Upgrade Assistant as a reference for API replacements"
            }
        };
    }
}
