using LegacyLift.Core.Models;
using LegacyLift.Agents;
using LegacyLift.API.Hubs;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.SignalR;
using System.Collections.Concurrent;
using System.IO.Compression;

namespace LegacyLift.API.Controllers;

/// <summary>
/// Main API controller for LegacyLift modernization operations.
/// Handles file upload, job tracking, and results retrieval.
/// </summary>
[ApiController]
[Route("api/[controller]")]
public class ModernizationController : ControllerBase
{
    // In-memory job store (works for demo; replace with DB/Redis for production)
    private static readonly ConcurrentDictionary<string, ModernizationJob> _jobs = new();

    // Safety limits for ZIP extraction
    private const int MaxExtractedFiles = 100;
    private const long MaxExtractedSizeBytes = 100_000_000; // 100MB decompressed
    private const long MaxSingleFileBytes = 5_000_000;      // 5MB per file
    private const int MaxConcurrentJobs = 20;

    private readonly AgentOrchestrator _orchestrator;
    private readonly ILogger<ModernizationController> _logger;
    private readonly IHubContext<ModernizationHub> _hubContext;

    public ModernizationController(
        AgentOrchestrator orchestrator,
        ILogger<ModernizationController> logger,
        IHubContext<ModernizationHub> hubContext)
    {
        _orchestrator = orchestrator;
        _logger = logger;
        _hubContext = hubContext;
    }

    /// <summary>
    /// Upload a .zip file containing legacy .NET Framework code and start modernization.
    /// </summary>
    [HttpPost]
    [RequestSizeLimit(50_000_000)] // 50MB max compressed
    public async Task<IActionResult> StartModernization(IFormFile? file)
    {
        try
        {
            // Rate limit: prevent memory exhaustion from too many concurrent jobs
            var activeJobs = _jobs.Values.Count(j => j.Status == JobStatus.Running);
            if (activeJobs >= MaxConcurrentJobs)
                return StatusCode(429, new { error = "Too many concurrent jobs. Please try again later." });

            List<CodeFile> files;

            if (file != null && file.Length > 0)
            {
                var ext = Path.GetExtension(file.FileName).ToLowerInvariant();
                if (ext == ".zip")
                {
                    files = await ExtractFilesFromZip(file);
                }
                else if (ext is ".cs" or ".vb" or ".config" or ".csproj" or ".sln")
                {
                    // Single file upload — wrap as a CodeFile
                    using var reader = new StreamReader(file.OpenReadStream());
                    var content = await reader.ReadToEndAsync();
                    files = new List<CodeFile>
                    {
                        new() { FilePath = file.FileName, Content = content, Language = ext == ".cs" ? "csharp" : "xml" }
                    };
                }
                else
                {
                    return BadRequest(new { error = "Unsupported file type. Upload a .zip, .cs, .vb, .config, .csproj, or .sln file." });
                }
            }
            else
            {
                // Use sample legacy app if no file uploaded (great for demo)
                files = GetSampleLegacyFiles();
            }



            if (files.Count == 0)
                return BadRequest(new { error = "No .cs or config files found in upload" });

            // Create the modernization job
            var job = new ModernizationJob
            {
                OriginalFiles = files
            };

            _jobs[job.Id] = job;
            _logger.LogInformation("Created modernization job {JobId} with {Count} files", job.Id, files.Count);

            // Wire up SignalR broadcasting for real-time updates
            var hubContext = _hubContext;
            job.OnLogAdded = async (entry) =>
            {
                try
                {
                    await hubContext.Clients.Group(job.Id).SendAsync("AgentLog", new
                    {
                        timestamp = entry.Timestamp,
                        agent = entry.Agent,
                        message = entry.Message,
                        type = entry.Type
                    });
                }
                catch { /* SignalR errors shouldn't crash the pipeline */ }
            };
            job.OnStatusChanged = async (agent, status) =>
            {
                try
                {
                    await hubContext.Clients.Group(job.Id).SendAsync("StatusUpdate", new
                    {
                        currentAgent = agent,
                        status = status,
                        jobId = job.Id
                    });
                }
                catch { }
            };

            // Evict old completed jobs to prevent memory leaks (keep last 50)
            EvictOldJobs();

            // Run the pipeline in the background so the API returns immediately
            _ = Task.Run(async () =>
            {
                await _orchestrator.RunAsync(job);
            });

            return Ok(new
            {
                jobId = job.Id,
                filesCount = files.Count,
                message = "Modernization started! Poll /api/modernization/{jobId}/status for progress."
            });
        }
        catch (InvalidDataException ex)
        {
            // ZIP extraction safety violations — safe to report to client
            _logger.LogWarning(ex, "Upload rejected due to safety limits");
            return BadRequest(new { error = ex.Message });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to start modernization");
            return StatusCode(500, new { error = "An internal error occurred. Please try again." });
        }
    }

    /// <summary>
    /// Get the current status of a modernization job (for frontend polling).
    /// Includes agent communication logs.
    /// </summary>
    [HttpGet("{jobId}/status")]
    public IActionResult GetStatus(string jobId)
    {
        if (!_jobs.TryGetValue(jobId, out var job))
            return NotFound(new { error = "Job not found" });

        return Ok(new
        {
            jobId = job.Id,
            status = job.Status.ToString(),
            currentAgent = job.CurrentAgent,
            createdAt = job.CreatedAt,
            error = job.ErrorMessage,
            agents = new[]
            {
                MapAgentStatus(job.DiscoveryStatus),
                MapAgentStatus(job.SecurityStatus),
                MapAgentStatus(job.StrategyStatus),
                MapAgentStatus(job.RefactorStatus),
                MapAgentStatus(job.TestStatus),
                MapAgentStatus(job.ValidationStatus)
            },
            logs = job.AgentLogs.Select(l => new
            {
                timestamp = l.Timestamp,
                agent = l.Agent,
                message = l.Message,
                type = l.Type
            })
        });
    }

    /// <summary>
    /// Get the full results of a completed modernization job.
    /// Returns a consistent shape regardless of job status to match frontend types.
    /// </summary>
    [HttpGet("{jobId}/result")]
    public IActionResult GetResult(string jobId)
    {
        if (!_jobs.TryGetValue(jobId, out var job))
            return NotFound(new { error = "Job not found" });

        if (job.Status == JobStatus.Pending || job.Status == JobStatus.Running)
            return Ok(new
            {
                jobId = job.Id,
                status = job.Status.ToString(),
                message = "Job is still running",
                // Provide empty defaults so frontend types are satisfied
                originalFiles = Array.Empty<object>(),
                analysis = (object?)null,
                plan = (object?)null,
                modernizedFiles = Array.Empty<object>(),
                changesApplied = Array.Empty<string>(),
                tests = (object?)null,
                validation = (object?)null,
                security = (object?)null,
                explanations = Array.Empty<object>(),
                dependencyGraph = "",
                nugetMigrations = Array.Empty<object>(),
                metrics = (object?)null
            });

        return Ok(new
        {
            jobId = job.Id,
            status = job.Status.ToString(),
            originalFiles = job.OriginalFiles.Select(f => new { f.FilePath, f.Content }),
            analysis = job.AnalysisResult,
            plan = job.ModernizationPlan,
            modernizedFiles = job.RefactorResult?.ModernizedFiles.Select(f => new { f.FilePath, f.Content }),
            changesApplied = job.RefactorResult?.ChangesApplied ?? new List<string>(),
            tests = job.TestResult,
            validation = job.ValidationResult,
            // Security scanning results
            security = job.SecurityResult,
            // AI-generated transformation explanations
            explanations = job.RefactorResult?.Explanations ?? new List<LegacyLift.Core.Models.TransformationExplanation>(),
            // Dependency graph (Mermaid diagram)
            dependencyGraph = job.AnalysisResult?.DependencyGraph ?? "",
            // NuGet migration map
            nugetMigrations = job.AnalysisResult?.NuGetMigrations ?? new List<LegacyLift.Core.Models.NuGetMigration>(),
            // Metrics for the dashboard
            metrics = new
            {
                originalLinesOfCode = job.RefactorResult?.OriginalLinesOfCode ?? 0,
                modernizedLinesOfCode = job.RefactorResult?.ModernizedLinesOfCode ?? 0,
                asyncMethodsAdded = job.RefactorResult?.AsyncMethodsAdded ?? 0,
                legacyApisReplaced = job.RefactorResult?.LegacyApisReplaced ?? 0,
                dependencyInjectionPoints = job.RefactorResult?.DependencyInjectionPoints ?? 0,
                generatedFiles = job.RefactorResult?.GeneratedFiles ?? new List<string>(),
                testCount = job.TestResult?.TestCount ?? 0,
                confidenceScore = job.ValidationResult?.ConfidenceScore ?? 0,
                totalClasses = job.AnalysisResult?.Classes.Count ?? 0,
                totalMethods = job.AnalysisResult?.TotalMethods ?? 0,
                avgComplexity = job.AnalysisResult?.AverageCyclomaticComplexity ?? 0
            }
        });
    }

    /// <summary>
    /// Download the modernized project as a .zip file.
    /// </summary>
    [HttpGet("{jobId}/download")]
    public IActionResult DownloadResult(string jobId)
    {
        if (!_jobs.TryGetValue(jobId, out var job))
            return NotFound(new { error = "Job not found" });

        if (job.Status != JobStatus.Completed || job.RefactorResult == null)
            return BadRequest(new { error = "Job is not completed yet" });

        using var memoryStream = new System.IO.MemoryStream();
        using (var archive = new ZipArchive(memoryStream, ZipArchiveMode.Create, true))
        {
            // Add modernized source files
            foreach (var file in job.RefactorResult.ModernizedFiles)
            {
                var entry = archive.CreateEntry($"modernized/{file.FilePath}", System.IO.Compression.CompressionLevel.Fastest);
                using var writer = new StreamWriter(entry.Open());
                writer.Write(file.Content);
            }

            // Add test files
            if (job.TestResult != null)
            {
                foreach (var tf in job.TestResult.TestFiles)
                {
                    var entry = archive.CreateEntry($"tests/{tf.FilePath}", System.IO.Compression.CompressionLevel.Fastest);
                    using var writer = new StreamWriter(entry.Open());
                    writer.Write(tf.Content);
                }
            }

            // Add a summary report
            var reportContent = GenerateReport(job);
            var reportEntry = archive.CreateEntry("MODERNIZATION-REPORT.md", System.IO.Compression.CompressionLevel.Fastest);
            using (var writer = new StreamWriter(reportEntry.Open()))
            {
                writer.Write(reportContent);
            }
        }

        memoryStream.Position = 0;
        return File(memoryStream.ToArray(), "application/zip", $"legacylift-{jobId}.zip");
    }

    private string GenerateReport(ModernizationJob job)
    {
        var r = job.RefactorResult!;
        var v = job.ValidationResult;
        return $@"# LegacyLift Modernization Report

**Job ID:** {job.Id}
**Date:** {job.CreatedAt:yyyy-MM-dd HH:mm:ss} UTC
**Target Framework:** {r.TargetFramework}

## Metrics
| Metric | Value |
|--------|-------|
| Original Lines of Code | {r.OriginalLinesOfCode} |
| Modernized Lines of Code | {r.ModernizedLinesOfCode} |
| Files Modified | {r.FilesModified} |
| Async Methods Added | {r.AsyncMethodsAdded} |
| Legacy APIs Replaced | {r.LegacyApisReplaced} |
| DI Points Added | {r.DependencyInjectionPoints} |
| Generated Files | {r.GeneratedFiles.Count} |
| Tests Generated | {job.TestResult?.TestCount ?? 0} |
| Confidence Score | {(v?.ConfidenceScore ?? 0) * 100:F0}% |

## Changes Applied
{string.Join("\n", r.ChangesApplied.Select(c => $"- {c}"))}

## Generated By
LegacyLift — AI-Powered .NET Modernization
";
    }

    /// <summary>
    /// List all jobs — returns only metadata, no file contents.
    /// </summary>
    [HttpGet]
    public IActionResult ListJobs()
    {
        var jobs = _jobs.Values.Select(j => new
        {
            j.Id,
            Status = j.Status.ToString(),
            j.CurrentAgent,
            j.CreatedAt,
            FileCount = j.OriginalFiles.Count
            // Note: no file contents exposed in listing
        });

        return Ok(jobs);
    }

    // ── Helpers ──

    private async Task<List<CodeFile>> ExtractFilesFromZip(IFormFile zipFile)
    {
        var files = new List<CodeFile>();
        long totalExtracted = 0;

        using var stream = zipFile.OpenReadStream();
        using var archive = new ZipArchive(stream, ZipArchiveMode.Read);

        if (archive.Entries.Count > MaxExtractedFiles)
            throw new InvalidDataException($"ZIP contains too many files ({archive.Entries.Count}). Maximum is {MaxExtractedFiles}.");

        foreach (var entry in archive.Entries)
        {
            // Reject path traversal attempts (e.g. "../../../etc/passwd")
            var fullName = entry.FullName;
            if (fullName.Contains("..") || Path.IsPathRooted(fullName))
            {
                _logger.LogWarning("Skipping suspicious ZIP entry: {Entry}", fullName);
                continue;
            }

            // Only extract C# files and config files
            var ext = Path.GetExtension(fullName).ToLowerInvariant();
            if (ext is not (".cs" or ".config" or ".csproj" or ".json" or ".xml"))
                continue;

            // Per-file size check
            if (entry.Length > MaxSingleFileBytes)
            {
                _logger.LogWarning("Skipping oversized file {Entry} ({Size} bytes)", fullName, entry.Length);
                continue;
            }

            totalExtracted += entry.Length;
            if (totalExtracted > MaxExtractedSizeBytes)
                throw new InvalidDataException($"Total extracted size exceeds {MaxExtractedSizeBytes / 1_000_000}MB limit.");

            using var entryStream = entry.Open();
            using var reader = new StreamReader(entryStream);
            var content = await reader.ReadToEndAsync();

            files.Add(new CodeFile
            {
                FilePath = fullName,
                Content = content,
                Language = ext == ".cs" ? "csharp" : "xml"
            });
        }

        return files;
    }

    /// <summary>
    /// Remove completed/failed jobs older than 30 minutes to prevent memory leaks.
    /// </summary>
    private void EvictOldJobs()
    {
        var cutoff = DateTime.UtcNow.AddMinutes(-30);
        var staleIds = _jobs
            .Where(kv => kv.Value.Status is JobStatus.Completed or JobStatus.Failed && kv.Value.CreatedAt < cutoff)
            .Select(kv => kv.Key)
            .ToList();

        foreach (var id in staleIds)
        {
            _jobs.TryRemove(id, out _);
            _logger.LogInformation("Evicted stale job {JobId}", id);
        }

        // Hard cap: if over 50 jobs total, evict oldest
        if (_jobs.Count > 50)
        {
            var oldest = _jobs.OrderBy(kv => kv.Value.CreatedAt).Take(_jobs.Count - 50);
            foreach (var kv in oldest)
            {
                _jobs.TryRemove(kv.Key, out _);
            }
        }
    }

    /// <summary>
    /// Built-in sample legacy files for demo mode (when no file is uploaded).
    /// </summary>
    private List<CodeFile> GetSampleLegacyFiles()
    {
        return new List<CodeFile>
        {
            new()
            {
                FilePath = "Controllers/CustomerController.cs",
                Language = "csharp",
                Content = @"using System.Web.Mvc;

namespace LegacySampleApp.Controllers
{
    public class CustomerController : Controller
    {
        private readonly CustomerService _service = new CustomerService();

        public ActionResult Index()
        {
            var customers = _service.GetAllCustomers();
            return View(customers);
        }

        public ActionResult Details(int id)
        {
            var customer = _service.GetCustomerById(id);
            if (customer == null)
                return HttpNotFound();
            return View(customer);
        }

        [HttpPost]
        public ActionResult Create(Customer customer)
        {
            if (ModelState.IsValid)
            {
                _service.AddCustomer(customer);
                return RedirectToAction(""Index"");
            }
            return View(customer);
        }
    }
}"
            },
            new()
            {
                FilePath = "Services/CustomerService.cs",
                Language = "csharp",
                Content = @"using System;
using System.Collections.Generic;
using System.Configuration;
using System.Data.SqlClient;

namespace LegacySampleApp.Services
{
    public class CustomerService
    {
        private readonly string _connectionString;

        public CustomerService()
        {
            _connectionString = ConfigurationManager.ConnectionStrings[""DefaultConnection""].ConnectionString;
        }

        public List<Customer> GetAllCustomers()
        {
            var customers = new List<Customer>();
            using (var connection = new SqlConnection(_connectionString))
            {
                connection.Open();
                using (var command = new SqlCommand(""SELECT Id, Name, Email, CreatedDate FROM Customers"", connection))
                {
                    using (var reader = command.ExecuteReader())
                    {
                        while (reader.Read())
                        {
                            customers.Add(new Customer
                            {
                                Id = reader.GetInt32(0),
                                Name = reader.GetString(1),
                                Email = reader.GetString(2),
                                CreatedDate = reader.GetDateTime(3)
                            });
                        }
                    }
                }
            }
            return customers;
        }

        public Customer GetCustomerById(int id)
        {
            using (var connection = new SqlConnection(_connectionString))
            {
                connection.Open();
                using (var command = new SqlCommand(""SELECT Id, Name, Email, CreatedDate FROM Customers WHERE Id = @Id"", connection))
                {
                    command.Parameters.AddWithValue(""@Id"", id);
                    using (var reader = command.ExecuteReader())
                    {
                        if (reader.Read())
                        {
                            return new Customer
                            {
                                Id = reader.GetInt32(0),
                                Name = reader.GetString(1),
                                Email = reader.GetString(2),
                                CreatedDate = reader.GetDateTime(3)
                            };
                        }
                    }
                }
            }
            return null;
        }

        public void AddCustomer(Customer customer)
        {
            using (var connection = new SqlConnection(_connectionString))
            {
                connection.Open();
                using (var command = new SqlCommand(
                    ""INSERT INTO Customers (Name, Email, CreatedDate) VALUES (@Name, @Email, @CreatedDate)"",
                    connection))
                {
                    command.Parameters.AddWithValue(""@Name"", customer.Name);
                    command.Parameters.AddWithValue(""@Email"", customer.Email);
                    command.Parameters.AddWithValue(""@CreatedDate"", DateTime.Now);
                    command.ExecuteNonQuery();
                }
            }
        }
    }
}"
            },
            new()
            {
                FilePath = "Models/Customer.cs",
                Language = "csharp",
                Content = @"using System;

namespace LegacySampleApp.Models
{
    public class Customer
    {
        public int Id { get; set; }
        public string Name { get; set; }
        public string Email { get; set; }
        public DateTime CreatedDate { get; set; }
    }
}"
            },
            new()
            {
                FilePath = "Web.config",
                Language = "xml",
                Content = @"<?xml version=""1.0"" encoding=""utf-8""?>
<configuration>
  <connectionStrings>
    <add name=""DefaultConnection""
         connectionString=""Server=localhost;Database=CustomerDb;Integrated Security=True""
         providerName=""System.Data.SqlClient"" />
  </connectionStrings>
  <appSettings>
    <add key=""AppName"" value=""Legacy Customer App"" />
    <add key=""MaxPageSize"" value=""50"" />
  </appSettings>
  <system.web>
    <compilation debug=""true"" targetFramework=""4.7.2"" />
    <httpRuntime targetFramework=""4.7.2"" />
  </system.web>
</configuration>"
            }
        };
    }

    private object MapAgentStatus(AgentStatus s) => new
    {
        name = s.AgentName,
        state = s.State.ToString(),
        message = s.Message,
        progress = s.ProgressPercent,
        startedAt = s.StartedAt,
        completedAt = s.CompletedAt
    };
}
