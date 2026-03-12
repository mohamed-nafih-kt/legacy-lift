namespace LegacyLift.Core.Models;

/// <summary>
/// Represents a single source code file in the project.
/// </summary>
public class CodeFile
{
    public string FilePath { get; set; } = string.Empty;
    public string Content { get; set; } = string.Empty;
    public string Language { get; set; } = "csharp";
    public long SizeBytes => System.Text.Encoding.UTF8.GetByteCount(Content);
}
