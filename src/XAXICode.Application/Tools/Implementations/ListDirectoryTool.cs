using System.Text.Json;
using XAXICode.Application.Llm.Dto;
using XAXICode.Application.Tools.Dto;

namespace XAXICode.Application.Tools.Implementations;

public sealed class ListDirectoryTool : IAssistantTool
{
    #region Fields
    private const int MaxEntries = 500;
    private const string ParametersJsonSchema = """
        {
          "type": "object",
          "properties": {
            "path": {
              "type": "string",
              "description": "Relative directory path inside the workspace. Defaults to the workspace root."
            }
          }
        }
        """;

    private readonly string _workspaceRoot;
    #endregion

    #region Constructors
    public ListDirectoryTool(ToolsOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        _workspaceRoot = WorkspaceToolHelper.NormalizeRoot(options.WorkspaceRoot);
    }
    #endregion

    #region Properties
    public LlmToolDto Definition { get; } = new(
        "list_directory", """
        Lists immediate files and subdirectories of a workspace directory (not recursive, max 500). Omit path for root.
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
        var requestedPath = WorkspaceToolHelper.GetOptionalString(arguments, "path");
        var directoryPath = WorkspaceToolHelper.ResolvePath(_workspaceRoot, requestedPath);

        if (!Directory.Exists(directoryPath))
        {
            throw new DirectoryNotFoundException($"Directory '{requestedPath ?? "."}' was not found.");
        }

        var entries = Directory
            .EnumerateFileSystemEntries(directoryPath)
            .Select(entryPath => new
            {
                name = Path.GetFileName(entryPath),
                type = Directory.Exists(entryPath) ? "directory" : "file"
            })
            .OrderBy(entry => entry.type == "directory" ? 0 : 1)
            .ThenBy(entry => entry.name, StringComparer.Ordinal)
            .ToList();

        var result = new
        {
            path = WorkspaceToolHelper.ToWorkspacePath(_workspaceRoot, directoryPath),
            entries = entries.Take(MaxEntries).ToList(),
            truncated = entries.Count > MaxEntries
        };

        return Task.FromResult(new ToolResultDto(JsonSerializer.Serialize(result)));
    }
    #endregion
}
