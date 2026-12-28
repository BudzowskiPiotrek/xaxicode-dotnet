using System.Text.Json;
using XAXICode.Application.Llm.Dto;
using XAXICode.Application.Tools.Dto;

namespace XAXICode.Application.Tools.Implementations;

public sealed class EditFileTool : IAssistantTool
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
            "oldText": {
              "type": "string",
              "description": "Exact existing text to find and replace."
            },
            "newText": {
              "type": "string",
              "description": "Replacement text."
            },
            "replaceAll": {
              "type": "boolean",
              "description": "Whether to replace every occurrence of oldText. Defaults to false."
            }
          },
          "required": ["path", "oldText", "newText"]
        }
        """;

    private readonly string _workspaceRoot;
    #endregion

    #region Constructors
    public EditFileTool(ToolsOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        _workspaceRoot = WorkspaceToolHelper.NormalizeRoot(options.WorkspaceRoot);
    }
    #endregion

    #region Properties
    public LlmToolDto Definition { get; } = new(
        "edit_file", """
        Replaces exact text in an existing file. oldText must match exactly and occur once, unless replaceAll is true.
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
        var oldText = WorkspaceToolHelper.GetRequiredString(arguments, "oldText");
        var newText = WorkspaceToolHelper.GetOptionalString(arguments, "newText")
            ?? throw new ArgumentException("Tool arguments must include a string 'newText'.");
        var replaceAll = WorkspaceToolHelper.GetOptionalBoolean(arguments, "replaceAll") ?? false;
        var filePath = WorkspaceToolHelper.ResolvePath(_workspaceRoot, relativePath);

        if (!File.Exists(filePath))
        {
            throw new FileNotFoundException($"File '{relativePath}' was not found.", filePath);
        }

        var content = await File.ReadAllTextAsync(filePath, cancellationToken);
        string updatedContent;
        int replacements;

        if (replaceAll)
        {
            replacements = CountOccurrences(content, oldText);

            if (replacements == 0)
            {
                throw new InvalidOperationException($"Text to replace was not found in file '{relativePath}'.");
            }

            updatedContent = content.Replace(oldText, newText, StringComparison.Ordinal);
        }
        else
        {
            var index = content.IndexOf(oldText, StringComparison.Ordinal);

            if (index < 0)
            {
                throw new InvalidOperationException($"Text to replace was not found in file '{relativePath}'.");
            }

            if (content.IndexOf(oldText, index + oldText.Length, StringComparison.Ordinal) >= 0)
            {
                throw new InvalidOperationException($"Text to replace occurs multiple times in file '{relativePath}'. " +
                    "Provide more context or set replaceAll to true.");
            }

            replacements = 1;
            updatedContent = string.Concat(
                content.AsSpan(0, index),
                newText,
                content.AsSpan(index + oldText.Length));
        }

        await File.WriteAllTextAsync(filePath, updatedContent, cancellationToken);

        var result = new
        {
            path = WorkspaceToolHelper.ToWorkspacePath(_workspaceRoot, filePath),
            replacements
        };

        return new ToolResultDto(JsonSerializer.Serialize(result));
    }
    #endregion

    #region Private Methods
    private static int CountOccurrences(string content, string value)
    {
        var count = 0;
        var index = 0;

        while ((index = content.IndexOf(value, index, StringComparison.Ordinal)) >= 0)
        {
            count++;
            index += value.Length;
        }

        return count;
    }
    #endregion
}
