using System.Text;
using System.Text.Json;
using XAXICode.Application.Llm.Dto;
using XAXICode.Application.Tools.Dto;

namespace XAXICode.Application.Tools.Implementations;

public sealed class WriteFileTool : IAssistantTool
{
    #region Fields
    private const string ParametersJsonSchema = """
        {
          "type": "object",
          "properties": {
            "path": {
              "type": "string",
              "description": "Relative file path inside the workspace."
            },
            "content": {
              "type": "string",
              "description": "Full text content to write to the file."
            },
            "overwrite": {
              "type": "boolean",
              "description": "Whether to overwrite the file if it already exists. Defaults to true."
            }
          },
          "required": ["path", "content"]
        }
        """;

    private readonly string _workspaceRoot;
    #endregion

    #region Constructors
    public WriteFileTool(ToolsOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        _workspaceRoot = WorkspaceToolHelper.NormalizeRoot(options.WorkspaceRoot);
    }
    #endregion

    #region Properties
    public LlmToolDto Definition { get; } = new(
        "write_file", """
        Creates a file, or overwrites it, with the full content. Missing parent directories are created. Set overwrite to false to avoid replacing an existing file.
        """,
        ParametersJsonSchema);
    #endregion

    #region Methods
    public async Task<ToolResultDto> ExecuteAsync(
        string argumentsJson,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var arguments = WorkspaceToolHelper.ParseArguments(argumentsJson);
        var relativePath = WorkspaceToolHelper.GetRequiredString(arguments, "path");
        var content = WorkspaceToolHelper.GetOptionalString(arguments, "content")
            ?? throw new ArgumentException("Tool arguments must include a string 'content'.");
        var overwrite = WorkspaceToolHelper.GetOptionalBoolean(arguments, "overwrite") ?? true;
        var filePath = WorkspaceToolHelper.ResolvePath(_workspaceRoot, relativePath);

        if (Directory.Exists(filePath))
        {
            throw new ArgumentException($"Path '{relativePath}' is a directory.");
        }

        var existed = File.Exists(filePath);

        if (existed && !overwrite)
        {
            throw new InvalidOperationException($"File '{relativePath}' already exists.");
        }

        var parentDirectory = Path.GetDirectoryName(filePath);

        if (!string.IsNullOrEmpty(parentDirectory))
        {
            Directory.CreateDirectory(parentDirectory);
        }

        await File.WriteAllTextAsync(filePath, content, cancellationToken);

        var result = new
        {
            path = WorkspaceToolHelper.ToWorkspacePath(_workspaceRoot, filePath),
            created = !existed,
            overwritten = existed,
            bytesWritten = Encoding.UTF8.GetByteCount(content)
        };

        return new ToolResultDto(JsonSerializer.Serialize(result));
    }
    #endregion
}
