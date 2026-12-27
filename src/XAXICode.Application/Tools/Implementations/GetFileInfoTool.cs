using System.Text.Json;
using XAXICode.Application.Llm.Dto;
using XAXICode.Application.Tools.Dto;

namespace XAXICode.Application.Tools.Implementations;

public sealed class GetFileInfoTool : IAssistantTool
{
    #region Fields
    private const string ParametersJsonSchema = """
        {
          "type": "object",
          "properties": {
            "path": {
              "type": "string",
              "description": "Relative file or directory path inside the workspace."
            }
          },
          "required": ["path"]
        }
        """;

    private readonly string _workspaceRoot;
    #endregion

    #region Constructors
    public GetFileInfoTool(ToolsOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        _workspaceRoot = WorkspaceToolHelper.NormalizeRoot(options.WorkspaceRoot);
    }
    #endregion

    #region Properties
    public LlmToolDto Definition { get; } = new(
        "get_file_info",
        "Gets metadata for a file or directory inside the workspace, including size, extension and timestamps.",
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
        var fullPath = WorkspaceToolHelper.ResolvePath(_workspaceRoot, relativePath);
        var isDirectory = Directory.Exists(fullPath);
        var isFile = File.Exists(fullPath);

        if (!isDirectory && !isFile)
        {
            throw new FileNotFoundException($"Path '{relativePath}' was not found.", fullPath);
        }

        FileSystemInfo info = isDirectory
            ? new DirectoryInfo(fullPath)
            : new FileInfo(fullPath);

        var result = new
        {
            path = WorkspaceToolHelper.ToWorkspacePath(_workspaceRoot, fullPath),
            name = info.Name,
            extension = isDirectory ? string.Empty : info.Extension,
            isDirectory,
            sizeBytes = isDirectory ? (long?)null : ((FileInfo)info).Length,
            createdAtUtc = info.CreationTimeUtc,
            modifiedAtUtc = info.LastWriteTimeUtc
        };

        return Task.FromResult(new ToolResultDto(JsonSerializer.Serialize(result)));
    }
    #endregion
}
