using LegacyLift.Core.Models;
using LegacyLift.Core.Interfaces;
using LegacyLift.Agents;
using Microsoft.Extensions.Logging;
using Moq;
using Xunit;

namespace LegacyLift.Tests;

/// <summary>
/// Core agent tests — validate that agents produce expected outputs.
/// </summary>
public class AgentTests
{
    private readonly List<CodeFile> _sampleFiles = new()
    {
        new CodeFile
        {
            FilePath = "Services/CustomerService.cs",
            Language = "csharp",
            Content = @"using System.Data.SqlClient;
using System.Configuration;

namespace SampleApp
{
    public class CustomerService
    {
        public string GetName() { return ""John""; }
    }
}"
        },
        new CodeFile
        {
            FilePath = "Web.config",
            Language = "xml",
            Content = @"<configuration><system.web><compilation targetFramework=""4.7.2"" /></system.web></configuration>"
        }
    };

    [Fact]
    public async Task DiscoveryAgent_ShouldReturn_AnalysisResult()
    {
        // Arrange
        var logger = new Mock<ILogger<DiscoveryAgent>>();
        var agent = new DiscoveryAgent(logger.Object); // no kernel = mock mode

        var input = new AgentInput { Files = _sampleFiles };

        // Act
        var output = await agent.ExecuteAsync(input);

        // Assert
        Assert.True(output.Success);
        Assert.NotNull(output.Analysis);
        Assert.True(output.Analysis!.Classes.Count > 0);
    }

    [Fact]
    public async Task StrategyAgent_ShouldReturn_ModernizationPlan()
    {
        // Arrange
        var logger = new Mock<ILogger<StrategyAgent>>();
        var agent = new StrategyAgent(logger.Object);
        var input = new AgentInput
        {
            Files = _sampleFiles,
            PreviousAnalysis = new AnalysisResult
            {
                Classes = new List<string> { "CustomerService" },
                Dependencies = new List<string> { "System.Data.SqlClient" },
                TotalFiles = 2,
                TotalLinesOfCode = 20
            }
        };

        // Act
        var output = await agent.ExecuteAsync(input);

        // Assert
        Assert.True(output.Success);
        Assert.NotNull(output.Plan);
        Assert.NotEmpty(output.Plan!.Steps);
    }

    [Fact]
    public async Task RefactorAgent_ShouldModernize_CSharpFiles()
    {
        // Arrange
        var logger = new Mock<ILogger<RefactorAgent>>();
        var agent = new RefactorAgent(logger.Object);
        var input = new AgentInput { Files = _sampleFiles };

        // Act
        var output = await agent.ExecuteAsync(input);

        // Assert
        Assert.True(output.Success);
        Assert.NotNull(output.Refactor);
        Assert.True(output.Refactor!.ModernizedFiles.Count > 0);
        Assert.True(output.Refactor.ChangesApplied.Count > 0);
        Assert.Equal("net8.0", output.Refactor.TargetFramework);
    }

    [Fact]
    public async Task TestAgent_ShouldGenerate_Tests()
    {
        // Arrange — need a RefactorResult first
        var refactorLogger = new Mock<ILogger<RefactorAgent>>();
        var refactorAgent = new RefactorAgent(refactorLogger.Object);
        var refactorOutput = await refactorAgent.ExecuteAsync(new AgentInput { Files = _sampleFiles });

        var logger = new Mock<ILogger<TestAgent>>();
        var agent = new TestAgent(logger.Object);
        var input = new AgentInput
        {
            Files = _sampleFiles,
            PreviousRefactor = refactorOutput.Refactor
        };

        // Act
        var output = await agent.ExecuteAsync(input);

        // Assert
        Assert.True(output.Success);
        Assert.NotNull(output.Tests);
        Assert.True(output.Tests!.TestCount > 0);
        Assert.Equal("xUnit", output.Tests.Framework);
    }

    [Fact]
    public async Task ValidationAgent_ShouldAssess_ModernizedCode()
    {
        // Arrange — chain through previous agents
        var refactorLogger = new Mock<ILogger<RefactorAgent>>();
        var refactorAgent = new RefactorAgent(refactorLogger.Object);
        var refactorOutput = await refactorAgent.ExecuteAsync(new AgentInput { Files = _sampleFiles });

        var logger = new Mock<ILogger<ValidationAgent>>();
        var agent = new ValidationAgent(logger.Object);
        var input = new AgentInput
        {
            Files = _sampleFiles,
            PreviousRefactor = refactorOutput.Refactor
        };

        // Act
        var output = await agent.ExecuteAsync(input);

        // Assert
        Assert.True(output.Success);
        Assert.NotNull(output.Validation);
        Assert.True(output.Validation!.ConfidenceScore > 0);
    }

    [Fact]
    public void ModernizationJob_ShouldHave_StrongId()
    {
        // Job IDs should be full GUIDs (32 hex chars) to prevent guessing
        var job = new ModernizationJob();
        Assert.Equal(32, job.Id.Length);
        Assert.True(job.Id.All(c => char.IsAsciiHexDigitLower(c)), "Job ID should be lowercase hex");
        Assert.NotEqual(new ModernizationJob().Id, job.Id);
    }

    [Fact]
    public async Task ModernizationJob_AgentLogs_ShouldBeThreadSafe()
    {
        // Writing from multiple threads while reading should not throw
        var job = new ModernizationJob();
        var cts = new CancellationTokenSource(TimeSpan.FromSeconds(3));

        var writeTask = Task.Run(() =>
        {
            for (int i = 0; i < 500 && !cts.IsCancellationRequested; i++)
                job.AddLog("TestAgent", $"Log {i}");
        });

        var readTask = Task.Run(() =>
        {
            for (int i = 0; i < 500 && !cts.IsCancellationRequested; i++)
            {
                var snapshot = job.AgentLogs; // should return a copy
                _ = snapshot.Count;
            }
        });

        // Should not throw "Collection was modified"
        await Task.WhenAll(writeTask, readTask);
        Assert.True(job.AgentLogs.Count > 0);
    }

    [Fact]
    public async Task SecurityAgent_ShouldReturn_SecurityResult()
    {
        // Arrange
        var logger = new Mock<ILogger<SecurityAgent>>();
        var agent = new SecurityAgent(logger.Object); // no kernel = mock/Roslyn mode

        var input = new AgentInput { Files = _sampleFiles };

        // Act
        var output = await agent.ExecuteAsync(input);

        // Assert
        Assert.True(output.Success);
        Assert.NotNull(output.Security);
        Assert.True(output.Security!.SecurityScore >= 0 && output.Security.SecurityScore <= 100,
            "Security score should be between 0 and 100");
        Assert.NotNull(output.Security.Vulnerabilities);
        Assert.NotEmpty(output.Security.OverallRiskLevel);
    }

    [Fact]
    public async Task SecurityAgent_ShouldDetect_SqlInjection()
    {
        // Arrange — file with a string-concatenated SQL query
        var logger = new Mock<ILogger<SecurityAgent>>();
        var agent = new SecurityAgent(logger.Object);

        var vulnerableFiles = new List<CodeFile>
        {
            new()
            {
                FilePath = "VulnerableService.cs",
                Language = "csharp",
                Content = @"using System.Data.SqlClient;
namespace Test
{
    public class VulnerableService
    {
        public void Search(string userInput)
        {
            var conn = new SqlConnection(""connStr"");
            var cmd = new SqlCommand(""SELECT * FROM Users WHERE Name = '"" + userInput + ""'"", conn);
            cmd.ExecuteReader();
        }
    }
}"
            }
        };

        var input = new AgentInput { Files = vulnerableFiles };

        // Act
        var output = await agent.ExecuteAsync(input);

        // Assert — should find at least the SQL injection vulnerability
        Assert.True(output.Success);
        Assert.NotNull(output.Security);
        Assert.True(output.Security!.Vulnerabilities.Any(v =>
            v.Category.Contains("SQL", StringComparison.OrdinalIgnoreCase) ||
            v.Title.Contains("SQL", StringComparison.OrdinalIgnoreCase)),
            "Should detect SQL injection vulnerability");
    }
}
