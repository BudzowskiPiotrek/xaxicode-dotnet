using System.Text.Json;
using XAXICode.Application.Llm.Dto;
using XAXICode.Application.Tools.Dto;

namespace XAXICode.Application.Tools.Implementations;

public sealed class ReadFileTool : IAssistantTool
{
    #region Fields
    private const int MaxLinesPerRead = 500;

    private static readonly HashSet<string> IgnoredDirectories = new(StringComparer.OrdinalIgnoreCase)
    {
        "bin",
        "obj",
        ".git",
        ".vs"
    };

    private const string ParametersJsonSchema = """
        {
          "type": "object",
          "properties": {
            "path": {
              "type": "string",
              "description": "Relative file path inside the workspace."
            },
            "startLine": {
              "type": "integer",
              "minimum": 1,
              "description": "Optional 1-based first line to read."
            },
            "endLine": {
              "type": "integer",
              "minimum": 1,
              "description": "Optional 1-based last line to read, inclusive."
            }
          },
          "required": ["path"]
        }
        """;

    private readonly string _workspaceRoot;
    #endregion

    #region Constructors
    public ReadFileTool(ToolsOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        _workspaceRoot = WorkspaceToolHelper.NormalizeRoot(options.WorkspaceRoot);
    }
    #endregion

    #region Properties
    public LlmToolDto Definition { get; } = new(
        "read_file", """
        Reads a text file from the configured workspace. 
        Supports reading the entire file or a specific line range.
        Use this tool to inspect source code, understand implementations and analyze dependencies.
        The workspace root is already configured, provide a relative file path.
        """,
        ParametersJsonSchema);
    #endregion

    #region Methods
    public Task<ToolResultDto> ExecuteAsync(
        string argumentsJson,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var arguments = WorkspaceToolHelper.ParseArguments(argumentsJson);
        var relativePath = WorkspaceToolHelper.GetRequiredString(arguments, "path");
        var startLine = WorkspaceToolHelper.GetOptionalInt32(arguments, "startLine");
        var endLine = WorkspaceToolHelper.GetOptionalInt32(arguments, "endLine");

        if (startLine is < 1)
        {
            throw new ArgumentException("Tool argument 'startLine' must be at least 1.");
        }

        if (endLine is < 1)
        {
            throw new ArgumentException("Tool argument 'endLine' must be at least 1.");
        }

        if (startLine.HasValue && endLine.HasValue && endLine < startLine)
        {
            throw new ArgumentException("Tool argument 'endLine' cannot be less than 'startLine'.");
        }

        var filePath = WorkspaceToolHelper.ResolvePath(_workspaceRoot, relativePath);

        foreach (var segment in Path.GetRelativePath(_workspaceRoot, filePath).Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar))
        {
            if (IgnoredDirectories.Contains(segment))
            {
                throw new FileNotFoundException($"File '{relativePath}' was not found.", filePath);
            }
        }

        if (!File.Exists(filePath))
        {
            throw new FileNotFoundException($"File '{relativePath}' was not found.", filePath);
        }

        var lines = File.ReadAllLines(filePath);
        var totalLines = lines.Length;
        var workspacePath = WorkspaceToolHelper.ToWorkspacePath(_workspaceRoot, filePath);

        if (totalLines == 0)
        {
            var emptyResult = new
            {
                path = workspacePath,
                startLine = 0,
                endLine = 0,
                totalLines = 0,
                content = string.Empty
            };

            return Task.FromResult(new ToolResultDto(JsonSerializer.Serialize(emptyResult)));
        }

        var requestedStart = startLine ?? 1;
        var requestedEnd = endLine ?? totalLines;

        if (requestedStart > totalLines)
        {
            throw new ArgumentException($"Tool argument 'startLine' cannot exceed total lines ({totalLines}).");
        }

        var actualEnd = Math.Min(requestedEnd, totalLines);
        var lineCount = actualEnd - requestedStart + 1;

        if (lineCount > MaxLinesPerRead)
        {
            throw new ArgumentException($"Requested line range exceeds the maximum of {MaxLinesPerRead} lines.");
        }

        var selectedLines = lines
            .Skip(requestedStart - 1)
            .Take(lineCount);

        var result = new
        {
            path = workspacePath,
            startLine = requestedStart,
            endLine = actualEnd,
            totalLines,
            content = string.Join("\n", selectedLines)
        };

        return Task.FromResult(new ToolResultDto(JsonSerializer.Serialize(result)));
    }
    #endregion
}
