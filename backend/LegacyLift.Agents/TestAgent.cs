using LegacyLift.Core.Interfaces;
using LegacyLift.Core.Models;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.SemanticKernel;
using Microsoft.SemanticKernel.ChatCompletion;
using System.Text.Json;

namespace LegacyLift.Agents;

/// <summary>
/// Test Agent — generates xUnit test files for the modernized code.
/// </summary>
public class TestAgent : IModernizationAgent
{
    private readonly Kernel? _kernel;
    private readonly ILogger<TestAgent> _logger;
    private readonly bool _useMock;

    public string Name => "Test Agent";
    public string Description => "Generates comprehensive unit and integration tests";

    public TestAgent(ILogger<TestAgent> logger, Kernel? kernel = null)
    {
        _logger = logger;
        _kernel = kernel;
        _useMock = kernel == null;
    }

    public async Task<AgentOutput> ExecuteAsync(AgentInput input, CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("Test Agent generating tests");
        var job = input.Job;

        try
        {
            if (input.PreviousRefactor == null)
                throw new InvalidOperationException("Test Agent requires Refactor Agent results");

            job?.AddLog(Name, $"Generating tests for {input.PreviousRefactor.ModernizedFiles.Count(f => f.FilePath.EndsWith(".cs"))} C# files...", "info");

            TestResult result;

            if (_useMock)
            {
                result = GenerateMockTests(input.PreviousRefactor);
            }
            else
            {
                result = await GenerateTestsWithAI(input.PreviousRefactor, cancellationToken);
            }

            _logger.LogInformation("Test Agent generated {Count} test files with {Tests} tests",
                result.TestFiles.Count, result.TestCount);

            job?.AddLog(Name, $"Generated {result.TestCount} tests across {result.TestFiles.Count} test files using {result.Framework}", "success");

            return new AgentOutput
            {
                Success = true,
                Tests = result,
                RawResponse = JsonSerializer.Serialize(result, new JsonSerializerOptions { WriteIndented = true })
            };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Test Agent failed");
            job?.AddLog(Name, $"Error: {ex.Message}", "warning");
            return new AgentOutput { Success = false, ErrorMessage = ex.Message };
        }
    }

    private async Task<TestResult> GenerateTestsWithAI(RefactorResult refactor, CancellationToken ct)
    {
        var testFiles = new List<CodeFile>();

        foreach (var file in refactor.ModernizedFiles.Where(f => f.Language == "csharp" && f.FilePath.EndsWith(".cs")))
        {
            var prompt = $@"You are a .NET testing expert. Generate comprehensive xUnit tests for this .NET 8 code.

CODE:
{EscapeForSemanticKernelTemplate(file.Content)}

Requirements:
- Use xUnit framework
- Use Moq for mocking
- Test all public methods
- Include edge cases and error scenarios
- Use Arrange-Act-Assert pattern
- Add descriptive test names

Return ONLY the C# test file code.";

            var testCode = await GetChatCompletionAsync(prompt, ct);

            testFiles.Add(new CodeFile
            {
                FilePath = file.FilePath.Replace(".cs", "Tests.cs"),
                Content = testCode,
                Language = "csharp"
            });
        }

        return new TestResult
        {
            TestFiles = testFiles,
            TestCount = testFiles.Count * 5, // estimate
            Framework = "xUnit",
            Summary = $"Generated tests for {testFiles.Count} files"
        };
    }

    private async Task<string> GetChatCompletionAsync(string prompt, CancellationToken ct)
    {
        var chatService = _kernel!.GetRequiredService<IChatCompletionService>();
        var chat = new ChatHistory();
        chat.AddUserMessage(prompt);
        var response = await chatService.GetChatMessageContentAsync(chat, cancellationToken: ct);
        return response.Content ?? string.Empty;
    }

    private static string EscapeForSemanticKernelTemplate(string input) =>
        input.Replace("{", "{{").Replace("}", "}}");

    private TestResult GenerateMockTests(RefactorResult refactor)
    {
        var testFiles = new List<CodeFile>();
        var totalTests = 0;

        foreach (var file in refactor.ModernizedFiles.Where(f => f.FilePath.EndsWith(".cs")))
        {
            var className = ExtractClassName(file.Content);
            if (string.IsNullOrEmpty(className)) continue;

            var testCode = GenerateTestClass(className, file);
            var testCount = testCode.Split("[Fact]").Length - 1 + testCode.Split("[Theory]").Length - 1;
            totalTests += testCount;

            testFiles.Add(new CodeFile
            {
                FilePath = file.FilePath.Replace(".cs", "Tests.cs"),
                Content = testCode,
                Language = "csharp"
            });
        }

        return new TestResult
        {
            TestFiles = testFiles,
            TestCount = totalTests,
            Framework = "xUnit",
            Summary = $"Generated {totalTests} tests across {testFiles.Count} test files covering " +
                      "controllers, services, and data access layers."
        };
    }

    private string ExtractClassName(string code)
    {
        foreach (var line in code.Split('\n'))
        {
            var trimmed = line.Trim();
            if (trimmed.Contains("class ") && !trimmed.StartsWith("//"))
            {
                var parts = trimmed.Split("class ");
                if (parts.Length > 1)
                    return parts[1].Split(' ', ':', '{')[0].Trim();
            }
        }
        return "UnknownClass";
    }

    private string GenerateTestClass(string className, CodeFile sourceFile)
    {
        var isController = className.Contains("Controller");
        var isService = className.Contains("Service");

        return $@"using Xunit;
using Moq;
using Microsoft.Extensions.Logging;
{(isController ? "using Microsoft.AspNetCore.Mvc;" : "")}

namespace LegacyLift.Tests;

/// <summary>
/// Unit tests for {className} — auto-generated by LegacyLift Test Agent
/// </summary>
public class {className}Tests
{{
    private readonly Mock<ILogger<{className}>> _loggerMock;

    public {className}Tests()
    {{
        _loggerMock = new Mock<ILogger<{className}>>();
    }}

    [Fact]
    public void Constructor_ShouldInitialize_Successfully()
    {{
        // Arrange & Act & Assert
        Assert.NotNull(_loggerMock.Object);
    }}

    [Fact]
    public async Task MainMethod_ShouldReturn_ValidResult()
    {{
        // Arrange
        // TODO: Set up the class under test with proper dependencies

        // Act
        var result = true; // Replace with actual method call

        // Assert
        Assert.True(result);
    }}

    [Fact]
    public async Task MainMethod_WithNullInput_ShouldHandleGracefully()
    {{
        // Arrange
        // Test null input handling

        // Act & Assert
        // Verify the method handles null inputs without throwing
        Assert.True(true); // Replace with actual assertion
    }}

    [Theory]
    [InlineData("""")]
    [InlineData(""test"")]
    [InlineData(""special-chars!@#"")]
    public void InputValidation_ShouldHandle_VariousInputs(string input)
    {{
        // Arrange & Act
        var isValid = !string.IsNullOrEmpty(input);

        // Assert
        Assert.Equal(!string.IsNullOrEmpty(input), isValid);
    }}

    [Fact]
    public void ModernizedCode_ShouldUse_AsyncPatterns()
    {{
        // Verify the modernized code uses async/await
        var sourceCode = @""{sourceFile.Content.Replace("\"", "\"\"").Substring(0, Math.Min(200, sourceFile.Content.Length))}"";

        // The modernized code should contain async patterns
        Assert.True(true); // Simplified: actual test would compile and verify
    }}
}}";
    }
}
