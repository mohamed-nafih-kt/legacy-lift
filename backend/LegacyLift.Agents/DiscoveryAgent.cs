using LegacyLift.Core.Interfaces;
using LegacyLift.Core.Models;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.Extensions.Logging;
using Microsoft.SemanticKernel;
using Microsoft.SemanticKernel.ChatCompletion;
using System.Text.Json;

namespace LegacyLift.Agents;

/// <summary>
/// Discovery Agent — scans the legacy codebase using Roslyn to produce
/// deep structural analysis: classes, methods, complexity, dependencies.
/// </summary>
public class DiscoveryAgent : IModernizationAgent
{
    private readonly Kernel? _kernel;
    private readonly ILogger<DiscoveryAgent> _logger;
    private readonly bool _useMock;

    public string Name => "Discovery Agent";
    public string Description => "Scans legacy codebase, maps dependencies, identifies architecture patterns";

    public DiscoveryAgent(ILogger<DiscoveryAgent> logger, Kernel? kernel = null)
    {
        _logger = logger;
        _kernel = kernel;
        _useMock = kernel == null;
    }

    public async Task<AgentOutput> ExecuteAsync(AgentInput input, CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("Discovery Agent starting analysis of {Count} files", input.Files.Count);
        var job = input.Job;

        try
        {
            job?.AddLog(Name, $"Starting analysis of {input.Files.Count} files...", "info");

            AnalysisResult analysis;

            if (_useMock)
            {
                analysis = AnalyzeWithRoslyn(input.Files, job);
            }
            else
            {
                // Always compute deterministic Roslyn analysis so advanced metrics,
                // dependency graph, and package migrations are reliably populated.
                var roslyn = AnalyzeWithRoslyn(input.Files, job);
                var ai = await AnalyzeWithAI(input.Files, cancellationToken);
                analysis = MergeAnalysis(ai, roslyn);
            }

            _logger.LogInformation("Discovery Agent found {Classes} classes, {Deps} dependencies",
                analysis.Classes.Count, analysis.Dependencies.Count);

            job?.AddLog(Name, $"Found {analysis.Classes.Count} classes, {analysis.TotalMethods} methods, {analysis.Dependencies.Count} dependencies", "success");

            return new AgentOutput
            {
                Success = true,
                Analysis = analysis,
                RawResponse = JsonSerializer.Serialize(analysis, new JsonSerializerOptions { WriteIndented = true })
            };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Discovery Agent failed");
            job?.AddLog(Name, $"Error: {ex.Message}", "warning");
            return new AgentOutput { Success = false, ErrorMessage = ex.Message };
        }
    }

    /// <summary>
    /// Calls Azure OpenAI via Semantic Kernel to analyze the code.
    /// </summary>
    private async Task<AnalysisResult> AnalyzeWithAI(List<CodeFile> files, CancellationToken ct)
    {
        var allCode = string.Join("\n\n// --- FILE BOUNDARY ---\n\n",
            files.Select(f => $"// File: {EscapeForSemanticKernelTemplate(f.FilePath)}\n{EscapeForSemanticKernelTemplate(f.Content)}"));

        var prompt = $@"You are a .NET code analysis expert. Analyze this legacy .NET Framework codebase and provide a structured analysis.

CODE:
{allCode}

Respond in this exact JSON format:
{{
  ""classes"": [""list of class names found""],
  ""dependencies"": [""list of NuGet packages and framework dependencies""],
  ""patterns"": [""list of design patterns identified (e.g., MVC, Repository, Singleton)""],
  ""frameworks"": [""list of frameworks used (e.g., ASP.NET MVC, Entity Framework, WCF)""],
  ""summary"": ""Brief summary of the codebase architecture"",
  ""totalFiles"": {files.Count},
  ""totalLinesOfCode"": {files.Sum(f => f.Content.Split('\n').Length)}
}}";

        var json = await GetChatCompletionAsync(prompt, ct);

        var parsed = JsonSerializer.Deserialize<AnalysisResult>(json, new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true
        });

        return parsed ?? AnalyzeWithRoslyn(files, null);
    }

    private static AnalysisResult MergeAnalysis(AnalysisResult ai, AnalysisResult roslyn)
    {
        return new AnalysisResult
        {
            Classes = ai.Classes.Count > 0 ? ai.Classes : roslyn.Classes,
            Dependencies = ai.Dependencies.Count > 0 ? ai.Dependencies : roslyn.Dependencies,
            Patterns = ai.Patterns.Count > 0 ? ai.Patterns : roslyn.Patterns,
            Frameworks = ai.Frameworks.Count > 0 ? ai.Frameworks : roslyn.Frameworks,
            Summary = string.IsNullOrWhiteSpace(ai.Summary) ? roslyn.Summary : ai.Summary,
            TotalFiles = roslyn.TotalFiles,
            TotalLinesOfCode = roslyn.TotalLinesOfCode,
            TotalMethods = roslyn.TotalMethods,
            TotalProperties = roslyn.TotalProperties,
            SyncMethodCount = roslyn.SyncMethodCount,
            LegacyApiUsages = roslyn.LegacyApiUsages,
            AverageCyclomaticComplexity = roslyn.AverageCyclomaticComplexity,
            InheritanceHierarchy = roslyn.InheritanceHierarchy,
            NamespacesFound = roslyn.NamespacesFound,
            DependencyGraph = string.IsNullOrWhiteSpace(ai.DependencyGraph) ? roslyn.DependencyGraph : ai.DependencyGraph,
            NuGetMigrations = ai.NuGetMigrations.Count > 0 ? ai.NuGetMigrations : roslyn.NuGetMigrations
        };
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

    /// <summary>
    /// Roslyn-powered deep code analysis. Parses the AST to extract real
    /// structural info: class/method counts, inheritance, complexity, etc.
    /// </summary>
    private AnalysisResult AnalyzeWithRoslyn(List<CodeFile> files, ModernizationJob? job)
    {
        var classes = new List<string>();
        var dependencies = new List<string>();
        var patterns = new List<string>();
        var namespaces = new List<string>();
        var inheritance = new List<string>();
        int totalMethods = 0, totalProperties = 0, syncMethods = 0, legacyApis = 0;
        var complexities = new List<int>();

        foreach (var file in files)
        {
            if (!file.FilePath.EndsWith(".cs")) continue;

            job?.AddLog(Name, $"Parsing {file.FilePath} with Roslyn...", "detail");

            var tree = CSharpSyntaxTree.ParseText(file.Content);
            var root = tree.GetCompilationUnitRoot();

            // ── Extract namespaces ──
            foreach (var ns in root.DescendantNodes().OfType<BaseNamespaceDeclarationSyntax>())
            {
                var nsName = ns.Name.ToString();
                if (!namespaces.Contains(nsName)) namespaces.Add(nsName);
            }

            // ── Extract classes with inheritance ──
            foreach (var cls in root.DescendantNodes().OfType<ClassDeclarationSyntax>())
            {
                var className = cls.Identifier.Text;
                classes.Add(className);

                if (cls.BaseList != null)
                {
                    foreach (var baseType in cls.BaseList.Types)
                    {
                        inheritance.Add($"{className} : {baseType}");
                    }
                }

                job?.AddLog(Name, $"Found class: {className}" +
                    (cls.BaseList != null ? $" (inherits {cls.BaseList})" : ""), "detail");
            }

            // ── Extract methods + compute complexity ──
            foreach (var method in root.DescendantNodes().OfType<MethodDeclarationSyntax>())
            {
                totalMethods++;
                var isAsync = method.Modifiers.Any(m => m.Text == "async");
                if (!isAsync) syncMethods++;

                // Cyclomatic complexity = 1 + decision points
                var complexity = 1;
                complexity += method.DescendantNodes().OfType<IfStatementSyntax>().Count();
                complexity += method.DescendantNodes().OfType<WhileStatementSyntax>().Count();
                complexity += method.DescendantNodes().OfType<ForStatementSyntax>().Count();
                complexity += method.DescendantNodes().OfType<ForEachStatementSyntax>().Count();
                complexity += method.DescendantNodes().OfType<CaseSwitchLabelSyntax>().Count();
                complexity += method.DescendantNodes().OfType<ConditionalExpressionSyntax>().Count();
                complexity += method.DescendantNodes().OfType<CatchClauseSyntax>().Count();
                complexities.Add(complexity);
            }

            // ── Extract properties ──
            totalProperties += root.DescendantNodes().OfType<PropertyDeclarationSyntax>().Count();

            // ── Detect legacy API usages via using directives ──
            foreach (var usingDirective in root.Usings)
            {
                var usingName = usingDirective.Name?.ToString() ?? "";
                if (usingName.Contains("System.Web"))
                {
                    dependencies.Add("System.Web");
                    legacyApis++;
                }
                if (usingName.Contains("System.Web.Mvc"))
                {
                    dependencies.Add("ASP.NET MVC 5");
                    patterns.Add("MVC Pattern");
                }
                if (usingName.Contains("System.Configuration"))
                {
                    dependencies.Add("System.Configuration");
                    legacyApis++;
                }
                if (usingName.Contains("System.Data.SqlClient"))
                {
                    dependencies.Add("System.Data.SqlClient");
                    legacyApis++;
                }
            }

            // ── Detect patterns in code text ──
            if (file.Content.Contains("SqlConnection"))
            {
                legacyApis++;
                job?.AddLog(Name, $"Found {CountOccurrences(file.Content, "SqlConnection")} SqlConnection usages in {file.FilePath}", "detail");
            }
            if (file.Content.Contains("ConfigurationManager"))
            {
                legacyApis++;
                job?.AddLog(Name, $"Found ConfigurationManager usage in {file.FilePath}", "detail");
            }
            if (file.Content.Contains("Repository")) patterns.Add("Repository Pattern");
            if (file.Content.Contains("Singleton")) patterns.Add("Singleton Pattern");
            if (file.Content.Contains("static readonly") && file.Content.Contains("new")) patterns.Add("Static Factory");
        }

        var avgComplexity = complexities.Count > 0 ? complexities.Average() : 0;

        // ── Generate Mermaid dependency graph ──
        var mermaid = GenerateDependencyGraph(classes, inheritance, dependencies, files);
        job?.AddLog(Name, $"Generated dependency graph with {classes.Count} classes", "detail");

        // ── Generate NuGet migration map ──
        var nugetMigrations = GenerateNuGetMigrationMap(dependencies, files);
        job?.AddLog(Name, $"Identified {nugetMigrations.Count} NuGet package migrations", "info");

        job?.AddLog(Name, $"Roslyn analysis complete: {classes.Count} classes, {totalMethods} methods, avg complexity {avgComplexity:F1}", "success");
        job?.AddLog(Name, $"Found {legacyApis} legacy API usages to modernize", "info");

        return new AnalysisResult
        {
            Classes = classes.Distinct().ToList(),
            Dependencies = dependencies.Distinct().ToList(),
            Patterns = patterns.Distinct().ToList(),
            Frameworks = new List<string> { ".NET Framework 4.x", "ASP.NET MVC" },
            Summary = $"Roslyn-analyzed .NET Framework application with {classes.Count} classes, " +
                      $"{totalMethods} methods ({syncMethods} synchronous) across {files.Count} files. " +
                      $"Average cyclomatic complexity: {avgComplexity:F1}. " +
                      $"Found {legacyApis} legacy API usages requiring modernization.",
            TotalFiles = files.Count,
            TotalLinesOfCode = files.Sum(f => f.Content.Split('\n').Length),
            TotalMethods = totalMethods,
            TotalProperties = totalProperties,
            SyncMethodCount = syncMethods,
            LegacyApiUsages = legacyApis,
            AverageCyclomaticComplexity = Math.Round(avgComplexity, 1),
            InheritanceHierarchy = inheritance.Distinct().ToList(),
            NamespacesFound = namespaces.Distinct().ToList(),
            DependencyGraph = mermaid,
            NuGetMigrations = nugetMigrations
        };
    }

    /// <summary>
    /// Generate a Mermaid class diagram from Roslyn-extracted relationships.
    /// </summary>
    private string GenerateDependencyGraph(
        List<string> classes, List<string> inheritance, List<string> dependencies, List<CodeFile> files)
    {
        var lines = new List<string> { "classDiagram" };

        // Add inheritance relationships
        foreach (var rel in inheritance.Distinct())
        {
            var parts = rel.Split(" : ");
            if (parts.Length == 2)
            {
                var child = parts[0].Trim();
                var parent = parts[1].Trim();
                lines.Add($"    {parent} <|-- {child}");
            }
        }

        // Add class members from Roslyn
        foreach (var file in files)
        {
            if (!file.FilePath.EndsWith(".cs")) continue;

            var tree = CSharpSyntaxTree.ParseText(file.Content);
            var root = tree.GetCompilationUnitRoot();

            foreach (var cls in root.DescendantNodes().OfType<ClassDeclarationSyntax>())
            {
                var className = cls.Identifier.Text;

                // Add methods
                foreach (var method in cls.Members.OfType<MethodDeclarationSyntax>().Take(5))
                {
                    var returnType = method.ReturnType.ToString();
                    var visibility = method.Modifiers.Any(m => m.Text == "public") ? "+" :
                                    method.Modifiers.Any(m => m.Text == "private") ? "-" : "#";
                    lines.Add($"    {className} : {visibility}{method.Identifier.Text}() {returnType}");
                }

                // Add properties (max 5)
                foreach (var prop in cls.Members.OfType<PropertyDeclarationSyntax>().Take(5))
                {
                    lines.Add($"    {className} : +{prop.Identifier.Text} {prop.Type}");
                }

                // Detect dependencies (fields of other class types)
                foreach (var field in cls.Members.OfType<FieldDeclarationSyntax>())
                {
                    var fieldType = field.Declaration.Type.ToString();
                    if (classes.Contains(fieldType) || classes.Any(c => fieldType.Contains(c)))
                    {
                        var actualType = classes.FirstOrDefault(c => fieldType.Contains(c));
                        if (actualType != null && actualType != className)
                        {
                            lines.Add($"    {className} --> {actualType} : uses");
                        }
                    }
                }
            }
        }

        // Add stereotypes for legacy patterns
        foreach (var cls in classes.Distinct())
        {
            if (cls.Contains("Controller"))
                lines.Add($"    {cls} : <<Controller>>");
            else if (cls.Contains("Service"))
                lines.Add($"    {cls} : <<Service>>");
            else if (cls.Contains("Repository"))
                lines.Add($"    {cls} : <<Repository>>");
        }

        return string.Join("\n", lines);
    }

    /// <summary>
    /// Map legacy NuGet packages / framework APIs to their modern .NET 8 equivalents.
    /// </summary>
    private List<NuGetMigration> GenerateNuGetMigrationMap(List<string> dependencies, List<CodeFile> files)
    {
        var migrations = new List<NuGetMigration>();
        var allContent = string.Join("\n", files.Select(f => f.Content));

        // Known migration mappings
        var knownMigrations = new List<(string legacy, string modern, string notes, string category, string detect)>
        {
            ("System.Web.Mvc", "Microsoft.AspNetCore.Mvc", "ASP.NET MVC 5 → ASP.NET Core MVC with [ApiController]", "web", "System.Web.Mvc"),
            ("System.Web", "Microsoft.AspNetCore.Http", "System.Web → ASP.NET Core middleware pipeline", "web", "System.Web"),
            ("System.Data.SqlClient", "Microsoft.Data.SqlClient", "Legacy SqlClient → modern Microsoft.Data.SqlClient with TLS 1.3 support", "data", "System.Data.SqlClient"),
            ("Entity Framework 6", "Microsoft.EntityFrameworkCore 8.0", "EF6 → EF Core 8 with compiled queries, split queries, and bulk operations", "data", "System.Data.Entity"),
            ("System.Configuration", "Microsoft.Extensions.Configuration", "ConfigurationManager → IConfiguration with JSON provider and Azure Key Vault", "framework", "ConfigurationManager"),
            ("Newtonsoft.Json", "System.Text.Json", "Json.NET → built-in System.Text.Json (3x faster, lower allocations)", "serialization", "Newtonsoft.Json"),
            ("log4net", "Microsoft.Extensions.Logging + Serilog", "log4net → structured logging with ILogger<T> and Serilog sink", "logging", "log4net"),
            ("NLog", "Microsoft.Extensions.Logging + NLog.Web.AspNetCore", "NLog → NLog v5 with ASP.NET Core integration", "logging", "NLog"),
            ("Unity", "Microsoft.Extensions.DependencyInjection", "Unity container → built-in DI container (or Autofac/Scrutor for advanced)", "di", "Unity"),
            ("Autofac (legacy)", "Autofac.Extensions.DependencyInjection 8+", "Autofac → Autofac 8 with MS DI conforming container", "di", "Autofac"),
            ("System.Net.Http.WebRequest", "System.Net.Http.HttpClient + IHttpClientFactory", "WebRequest → IHttpClientFactory with Polly resilience", "http", "WebRequest"),
            ("ASMX Web Services", "gRPC / Minimal APIs", "Legacy ASMX → gRPC for high-perf or Minimal APIs for REST", "web", ".asmx"),
            ("WCF Client", "CoreWCF / gRPC", "WCF → CoreWCF (compat) or gRPC (modern high-perf)", "web", "System.ServiceModel"),
            ("System.Drawing", "SkiaSharp / ImageSharp", "System.Drawing (Windows-only) → cross-platform SkiaSharp or SixLabors.ImageSharp", "graphics", "System.Drawing"),
        };

        foreach (var (legacy, modern, notes, category, detect) in knownMigrations)
        {
            if (dependencies.Any(d => d.Contains(detect)) || allContent.Contains(detect))
            {
                migrations.Add(new NuGetMigration
                {
                    LegacyPackage = legacy,
                    ModernPackage = modern,
                    Notes = notes,
                    Category = category
                });
            }
        }

        return migrations;
    }

    private static int CountOccurrences(string text, string pattern)
    {
        int count = 0, index = 0;
        while ((index = text.IndexOf(pattern, index, StringComparison.Ordinal)) != -1)
        {
            count++;
            index += pattern.Length;
        }
        return count;
    }
}
