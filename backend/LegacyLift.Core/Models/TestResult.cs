namespace LegacyLift.Core.Models;

/// <summary>
/// Output of the Test Agent — generated unit/integration tests.
/// </summary>
public class TestResult
{
    public List<CodeFile> TestFiles { get; set; } = new();
    public int TestCount { get; set; }
    public string Framework { get; set; } = "xUnit";
    public string Summary { get; set; } = string.Empty;
}
