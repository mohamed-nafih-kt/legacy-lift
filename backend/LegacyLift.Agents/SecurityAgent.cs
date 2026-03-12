using LegacyLift.Core.Interfaces;
using LegacyLift.Core.Models;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.Extensions.Logging;
using Microsoft.SemanticKernel;
using System.Text.RegularExpressions;

namespace LegacyLift.Agents;

/// <summary>
/// Security Agent — scans legacy code for common security vulnerabilities
/// using Roslyn AST analysis and pattern detection.
/// </summary>
public class SecurityAgent : IModernizationAgent
{
    private readonly Kernel? _kernel;
    private readonly ILogger<SecurityAgent> _logger;
    private readonly bool _useMock;

    public string Name => "Security Agent";
    public string Description => "Scans for SQL injection, XSS, insecure deserialization, hardcoded secrets, and other vulnerabilities";

    public SecurityAgent(ILogger<SecurityAgent> logger, Kernel? kernel = null)
    {
        _logger = logger;
        _kernel = kernel;
        _useMock = kernel == null;
    }

    public Task<AgentOutput> ExecuteAsync(AgentInput input, CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("Security Agent starting scan of {Count} files", input.Files.Count);
        var job = input.Job;

        try
        {
            job?.AddLog(Name, "Starting security vulnerability scan...", "info");

            var result = ScanForVulnerabilities(input.Files, job);

            var severity = result.CriticalCount > 0 ? "critical" :
                           result.HighCount > 0 ? "warning" : "success";

            job?.AddLog(Name, $"Security scan complete: found {result.Vulnerabilities.Count} vulnerabilities " +
                $"({result.CriticalCount} critical, {result.HighCount} high, {result.MediumCount} medium, {result.LowCount} low)", severity);
            job?.AddLog(Name, $"Security score: {result.SecurityScore:F0}/100 — Risk level: {result.OverallRiskLevel}", "info");

            return Task.FromResult(new AgentOutput
            {
                Success = true,
                Security = result,
                RawResponse = System.Text.Json.JsonSerializer.Serialize(result,
                    new System.Text.Json.JsonSerializerOptions { WriteIndented = true })
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Security Agent failed");
            job?.AddLog(Name, $"Error: {ex.Message}", "warning");
            return Task.FromResult(new AgentOutput { Success = false, ErrorMessage = ex.Message });
        }
    }

    private SecurityResult ScanForVulnerabilities(List<CodeFile> files, ModernizationJob? job)
    {
        var vulnerabilities = new List<SecurityVulnerability>();
        var idCounter = 1;

        foreach (var file in files)
        {
            if (!file.FilePath.EndsWith(".cs")) continue;

            job?.AddLog(Name, $"🔒 Scanning {file.FilePath}...", "detail");

            var tree = CSharpSyntaxTree.ParseText(file.Content);
            var root = tree.GetCompilationUnitRoot();
            var lines = file.Content.Split('\n');

            // ── 1. SQL Injection Detection ──
            vulnerabilities.AddRange(DetectSqlInjection(root, file, lines, ref idCounter, job));

            // ── 2. XSS / Response.Write Detection ──
            vulnerabilities.AddRange(DetectXss(root, file, lines, ref idCounter, job));

            // ── 3. Hardcoded Secrets Detection ──
            vulnerabilities.AddRange(DetectHardcodedSecrets(file, lines, ref idCounter, job));

            // ── 4. Insecure Deserialization ──
            vulnerabilities.AddRange(DetectInsecureDeserialization(root, file, lines, ref idCounter, job));

            // ── 5. Missing Input Validation ──
            vulnerabilities.AddRange(DetectMissingValidation(root, file, lines, ref idCounter, job));

            // ── 6. Deprecated/Insecure Crypto ──
            vulnerabilities.AddRange(DetectInsecureCrypto(file, lines, ref idCounter, job));

            // ── 7. Sensitive Data Exposure ──
            vulnerabilities.AddRange(DetectSensitiveDataExposure(root, file, lines, ref idCounter, job));
        }

        // Config files
        foreach (var file in files)
        {
            if (file.FilePath.EndsWith(".config") || file.FilePath.EndsWith(".json"))
            {
                vulnerabilities.AddRange(DetectConfigVulnerabilities(file, ref idCounter, job));
            }
        }

        var critical = vulnerabilities.Count(v => v.Severity == "Critical");
        var high = vulnerabilities.Count(v => v.Severity == "High");
        var medium = vulnerabilities.Count(v => v.Severity == "Medium");
        var low = vulnerabilities.Count(v => v.Severity == "Low");

        // Security score: start at 100, deduct per severity
        var score = Math.Max(0, 100.0 - (critical * 25) - (high * 15) - (medium * 5) - (low * 2));

        var riskLevel = critical > 0 ? "Critical" :
                        high > 1 ? "High" :
                        medium > 2 ? "Medium" : "Low";

        return new SecurityResult
        {
            Vulnerabilities = vulnerabilities,
            CriticalCount = critical,
            HighCount = high,
            MediumCount = medium,
            LowCount = low,
            OverallRiskLevel = riskLevel,
            SecurityScore = Math.Round(score, 1),
            Summary = $"Detected {vulnerabilities.Count} security issues across {files.Count} files. " +
                      $"Risk level: {riskLevel}. " +
                      (critical > 0 ? $"{critical} critical vulnerabilities require immediate attention. " : "") +
                      (high > 0 ? $"{high} high-severity issues found. " : "") +
                      $"Security score: {score:F0}/100."
        };
    }

    // ─────────────────────────────────────────────────────
    // Detection Methods
    // ─────────────────────────────────────────────────────

    private List<SecurityVulnerability> DetectSqlInjection(
        CompilationUnitSyntax root, CodeFile file, string[] lines, ref int id, ModernizationJob? job)
    {
        var vulns = new List<SecurityVulnerability>();

        // Find string concatenation in SqlCommand constructors
        foreach (var objectCreation in root.DescendantNodes().OfType<ObjectCreationExpressionSyntax>())
        {
            var typeName = objectCreation.Type.ToString();
            if (typeName.Contains("SqlCommand") || typeName.Contains("OleDbCommand"))
            {
                var args = objectCreation.ArgumentList?.Arguments;
                if (args != null && args.Value.Count > 0)
                {
                    var firstArg = args.Value[0].Expression;
                    // Check for string concatenation or interpolation
                    if (firstArg is BinaryExpressionSyntax binary && binary.IsKind(SyntaxKind.AddExpression))
                    {
                        var line = firstArg.GetLocation().GetLineSpan().StartLinePosition.Line;
                        vulns.Add(new SecurityVulnerability
                        {
                            Id = $"SQL-{id++:D3}",
                            Title = "SQL Injection via String Concatenation",
                            Description = "SQL query is built using string concatenation, which is vulnerable to SQL injection attacks.",
                            Severity = "Critical",
                            Category = "SQL Injection",
                            File = file.FilePath,
                            Line = line + 1,
                            CodeSnippet = lines.Length > line ? lines[line].Trim() : firstArg.ToString(),
                            Recommendation = "Use parameterized queries with SqlParameter, or use Entity Framework Core to prevent SQL injection.",
                            CweId = "CWE-89"
                        });
                        job?.AddLog("Security Agent", $"🚨 CRITICAL: SQL injection found in {file.FilePath}:{line + 1}", "warning");
                    }
                    else if (firstArg is InterpolatedStringExpressionSyntax)
                    {
                        var line = firstArg.GetLocation().GetLineSpan().StartLinePosition.Line;
                        vulns.Add(new SecurityVulnerability
                        {
                            Id = $"SQL-{id++:D3}",
                            Title = "SQL Injection via String Interpolation",
                            Description = "SQL query uses string interpolation, which is vulnerable to SQL injection.",
                            Severity = "Critical",
                            Category = "SQL Injection",
                            File = file.FilePath,
                            Line = line + 1,
                            CodeSnippet = lines.Length > line ? lines[line].Trim() : firstArg.ToString(),
                            Recommendation = "Use parameterized queries or Dapper/EF Core to safely pass parameters.",
                            CweId = "CWE-89"
                        });
                        job?.AddLog("Security Agent", $"🚨 CRITICAL: SQL injection (interpolation) in {file.FilePath}:{line + 1}", "warning");
                    }
                }
            }
        }

        // Detect inline SQL with string concat patterns via regex
        var sqlPattern = new Regex(@"(""SELECT|""INSERT|""UPDATE|""DELETE|""DROP)\s.*\+\s", RegexOptions.IgnoreCase);
        for (int i = 0; i < lines.Length; i++)
        {
            if (sqlPattern.IsMatch(lines[i]))
            {
                vulns.Add(new SecurityVulnerability
                {
                    Id = $"SQL-{id++:D3}",
                    Title = "Potential SQL Injection",
                    Description = "SQL statement appears to use string concatenation for dynamic queries.",
                    Severity = "High",
                    Category = "SQL Injection",
                    File = file.FilePath,
                    Line = i + 1,
                    CodeSnippet = lines[i].Trim(),
                    Recommendation = "Replace with parameterized queries using DbParameter or an ORM like EF Core.",
                    CweId = "CWE-89"
                });
            }
        }

        return vulns;
    }

    private List<SecurityVulnerability> DetectXss(
        CompilationUnitSyntax root, CodeFile file, string[] lines, ref int id, ModernizationJob? job)
    {
        var vulns = new List<SecurityVulnerability>();

        // Detect Response.Write with non-encoded content
        foreach (var invocation in root.DescendantNodes().OfType<InvocationExpressionSyntax>())
        {
            var expr = invocation.Expression.ToString();
            if (expr.Contains("Response.Write") || expr.Contains("HttpResponse.Write"))
            {
                var line = invocation.GetLocation().GetLineSpan().StartLinePosition.Line;
                vulns.Add(new SecurityVulnerability
                {
                    Id = $"XSS-{id++:D3}",
                    Title = "Potential Cross-Site Scripting (XSS)",
                    Description = "Response.Write outputs content without HTML encoding, potentially allowing XSS attacks.",
                    Severity = "High",
                    Category = "Cross-Site Scripting",
                    File = file.FilePath,
                    Line = line + 1,
                    CodeSnippet = lines.Length > line ? lines[line].Trim() : invocation.ToString(),
                    Recommendation = "Use HtmlEncoder.Encode() or Razor's built-in encoding (@Model.Prop) instead of raw Response.Write.",
                    CweId = "CWE-79"
                });
                job?.AddLog("Security Agent", $"⚠️ XSS risk: Response.Write in {file.FilePath}:{line + 1}", "warning");
            }
        }

        return vulns;
    }

    private List<SecurityVulnerability> DetectHardcodedSecrets(
        CodeFile file, string[] lines, ref int id, ModernizationJob? job)
    {
        var vulns = new List<SecurityVulnerability>();
        var secretPatterns = new (Regex Pattern, string Title, string Desc)[]
        {
            (new Regex(@"(password|pwd|passwd)\s*=\s*""[^""]+""", RegexOptions.IgnoreCase),
                "Hardcoded Password", "A password appears to be hardcoded in source code."),
            (new Regex(@"(api[_-]?key|apikey)\s*=\s*""[^""]+""", RegexOptions.IgnoreCase),
                "Hardcoded API Key", "An API key appears to be hardcoded in source code."),
            (new Regex(@"(secret|token)\s*=\s*""[A-Za-z0-9+/=]{16,}""", RegexOptions.IgnoreCase),
                "Hardcoded Secret/Token", "A secret or token appears to be hardcoded."),
            (new Regex(@"connectionString\s*=\s*""[^""]*Password=[^""]+""", RegexOptions.IgnoreCase),
                "Hardcoded Connection String", "Connection string with credentials is hardcoded."),
        };

        for (int i = 0; i < lines.Length; i++)
        {
            foreach (var (pattern, title, desc) in secretPatterns)
            {
                if (pattern.IsMatch(lines[i]))
                {
                    vulns.Add(new SecurityVulnerability
                    {
                        Id = $"SEC-{id++:D3}",
                        Title = title,
                        Description = desc,
                        Severity = "High",
                        Category = "Secrets Management",
                        File = file.FilePath,
                        Line = i + 1,
                        CodeSnippet = MaskSecrets(lines[i].Trim()),
                        Recommendation = "Use Azure Key Vault, environment variables, or .NET User Secrets to manage sensitive values. Never commit credentials to source control.",
                        CweId = "CWE-798"
                    });
                    job?.AddLog("Security Agent", $"🔑 Hardcoded secret found in {file.FilePath}:{i + 1}", "warning");
                    break; // One match per line is enough
                }
            }
        }

        return vulns;
    }

    private List<SecurityVulnerability> DetectInsecureDeserialization(
        CompilationUnitSyntax root, CodeFile file, string[] lines, ref int id, ModernizationJob? job)
    {
        var vulns = new List<SecurityVulnerability>();
        var dangerousTypes = new[] { "BinaryFormatter", "SoapFormatter", "ObjectStateFormatter", "NetDataContractSerializer", "LosFormatter" };

        foreach (var objectCreation in root.DescendantNodes().OfType<ObjectCreationExpressionSyntax>())
        {
            var typeName = objectCreation.Type.ToString();
            if (dangerousTypes.Any(d => typeName.Contains(d)))
            {
                var line = objectCreation.GetLocation().GetLineSpan().StartLinePosition.Line;
                vulns.Add(new SecurityVulnerability
                {
                    Id = $"DESER-{id++:D3}",
                    Title = $"Insecure Deserialization ({typeName})",
                    Description = $"{typeName} is known to be insecure and can allow remote code execution through crafted payloads.",
                    Severity = "Critical",
                    Category = "Insecure Deserialization",
                    File = file.FilePath,
                    Line = line + 1,
                    CodeSnippet = lines.Length > line ? lines[line].Trim() : objectCreation.ToString(),
                    Recommendation = "Replace with System.Text.Json or JsonSerializer. BinaryFormatter is obsolete and banned in .NET 8+.",
                    CweId = "CWE-502"
                });
                job?.AddLog("Security Agent", $"🚨 CRITICAL: Insecure deserialization ({typeName}) in {file.FilePath}:{line + 1}", "warning");
            }
        }

        return vulns;
    }

    private List<SecurityVulnerability> DetectMissingValidation(
        CompilationUnitSyntax root, CodeFile file, string[] lines, ref int id, ModernizationJob? job)
    {
        var vulns = new List<SecurityVulnerability>();

        // Check for [HttpPost] methods without [ValidateAntiForgeryToken]
        foreach (var method in root.DescendantNodes().OfType<MethodDeclarationSyntax>())
        {
            var attributes = method.AttributeLists.SelectMany(al => al.Attributes).ToList();
            var hasHttpPost = attributes.Any(a => a.Name.ToString().Contains("HttpPost"));
            var hasAntiForgery = attributes.Any(a => a.Name.ToString().Contains("ValidateAntiForgeryToken"));

            if (hasHttpPost && !hasAntiForgery)
            {
                var line = method.GetLocation().GetLineSpan().StartLinePosition.Line;
                vulns.Add(new SecurityVulnerability
                {
                    Id = $"CSRF-{id++:D3}",
                    Title = "Missing Anti-Forgery Token",
                    Description = $"The [HttpPost] method '{method.Identifier.Text}' does not have [ValidateAntiForgeryToken] attribute.",
                    Severity = "Medium",
                    Category = "CSRF",
                    File = file.FilePath,
                    Line = line + 1,
                    CodeSnippet = $"[HttpPost] {method.Identifier.Text}({string.Join(", ", method.ParameterList.Parameters.Select(p => p.Type?.ToString() ?? ""))})",
                    Recommendation = "Add [ValidateAntiForgeryToken] to all POST endpoints, or use ASP.NET Core's automatic antiforgery middleware.",
                    CweId = "CWE-352"
                });
            }
        }

        return vulns;
    }

    private List<SecurityVulnerability> DetectInsecureCrypto(
        CodeFile file, string[] lines, ref int id, ModernizationJob? job)
    {
        var vulns = new List<SecurityVulnerability>();
        var insecureAlgos = new[] { "MD5.Create", "SHA1.Create", "DES.Create", "RC2.Create", "TripleDES.Create" };

        for (int i = 0; i < lines.Length; i++)
        {
            foreach (var algo in insecureAlgos)
            {
                if (lines[i].Contains(algo))
                {
                    vulns.Add(new SecurityVulnerability
                    {
                        Id = $"CRYPTO-{id++:D3}",
                        Title = $"Weak Cryptographic Algorithm ({algo.Split('.')[0]})",
                        Description = $"{algo.Split('.')[0]} is cryptographically broken and should not be used for security purposes.",
                        Severity = "Medium",
                        Category = "Weak Cryptography",
                        File = file.FilePath,
                        Line = i + 1,
                        CodeSnippet = lines[i].Trim(),
                        Recommendation = "Use SHA256, SHA384, or SHA512 for hashing. Use AES-GCM for encryption.",
                        CweId = "CWE-327"
                    });
                }
            }
        }

        return vulns;
    }

    private List<SecurityVulnerability> DetectSensitiveDataExposure(
        CompilationUnitSyntax root, CodeFile file, string[] lines, ref int id, ModernizationJob? job)
    {
        var vulns = new List<SecurityVulnerability>();

        // Detect catching exceptions and exposing full details
        foreach (var catchClause in root.DescendantNodes().OfType<CatchClauseSyntax>())
        {
            var body = catchClause.Block.ToString();
            if (body.Contains("ex.StackTrace") || body.Contains("ex.ToString()") || body.Contains("Exception.ToString"))
            {
                if (body.Contains("Response.Write") || body.Contains("return") || body.Contains("View("))
                {
                    var line = catchClause.GetLocation().GetLineSpan().StartLinePosition.Line;
                    vulns.Add(new SecurityVulnerability
                    {
                        Id = $"INFO-{id++:D3}",
                        Title = "Sensitive Error Information Exposure",
                        Description = "Exception details (including stack trace) are exposed to the user, potentially revealing internal application structure.",
                        Severity = "Medium",
                        Category = "Information Disclosure",
                        File = file.FilePath,
                        Line = line + 1,
                        CodeSnippet = lines.Length > line ? lines[line].Trim() : "catch block with exposed exception details",
                        Recommendation = "Log exception details server-side and return a generic error message to users.",
                        CweId = "CWE-209"
                    });
                }
            }
        }

        return vulns;
    }

    private List<SecurityVulnerability> DetectConfigVulnerabilities(
        CodeFile file, ref int id, ModernizationJob? job)
    {
        var vulns = new List<SecurityVulnerability>();
        var content = file.Content;
        var lines = content.Split('\n');

        // Debug mode enabled in web.config
        if (content.Contains("debug=\"true\""))
        {
            vulns.Add(new SecurityVulnerability
            {
                Id = $"CFG-{id++:D3}",
                Title = "Debug Mode Enabled",
                Description = "Application is running with debug mode enabled, which exposes detailed error pages and may impact performance.",
                Severity = "Medium",
                Category = "Configuration",
                File = file.FilePath,
                Line = Array.FindIndex(lines, l => l.Contains("debug=\"true\"")) + 1,
                CodeSnippet = "debug=\"true\"",
                Recommendation = "Set debug=\"false\" in production. In .NET 8, use environment-specific appsettings.json files.",
                CweId = "CWE-489"
            });
            job?.AddLog("Security Agent", $"⚠️ Debug mode enabled in {file.FilePath}", "warning");
        }

        // Custom errors mode Off
        if (content.Contains("mode=\"Off\"") && content.Contains("customErrors"))
        {
            vulns.Add(new SecurityVulnerability
            {
                Id = $"CFG-{id++:D3}",
                Title = "Custom Errors Disabled",
                Description = "Custom error pages are disabled, exposing detailed error information to users.",
                Severity = "Medium",
                Category = "Configuration",
                File = file.FilePath,
                CodeSnippet = "customErrors mode=\"Off\"",
                Recommendation = "Enable custom error pages in production to prevent information disclosure.",
                CweId = "CWE-209"
            });
        }

        // Plaintext connection strings
        if (Regex.IsMatch(content, @"Password\s*=\s*[^""<\s]+", RegexOptions.IgnoreCase))
        {
            vulns.Add(new SecurityVulnerability
            {
                Id = $"CFG-{id++:D3}",
                Title = "Plaintext Database Credentials",
                Description = "Database connection string contains plaintext credentials.",
                Severity = "High",
                Category = "Secrets Management",
                File = file.FilePath,
                CodeSnippet = "[connection string with credentials]",
                Recommendation = "Use Azure Key Vault, Managed Identity, or environment variables for database credentials.",
                CweId = "CWE-256"
            });
            job?.AddLog("Security Agent", $"🔑 Plaintext credentials in {file.FilePath}", "warning");
        }

        return vulns;
    }

    private static string MaskSecrets(string line)
    {
        // Mask actual secret values for display
        return Regex.Replace(line, @"""([A-Za-z0-9+/=_\-]{4})[A-Za-z0-9+/=_\-]*""", "\"$1****\"");
    }
}
