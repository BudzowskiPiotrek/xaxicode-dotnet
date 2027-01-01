using XAXICode.Application.Llm.Dto;
using XAXICode.Application.Tools.Dto;

namespace XAXICode.Application.Tools.Implementations;

public sealed class FinishTaskTool : IAssistantTool
{
    #region Fields
    private const string ParametersJsonSchema = """
        {
          "type": "object",
          "properties": {
            "summary": {
              "type": "string",
              "description": "Short summary of the work completed and the final result."
            }
          },
          "required": ["summary"]
        }
        """;
    #endregion

    #region Properties
    public LlmToolDto Definition { get; } = new(
        "finish_task",
        "Call this when the requested task is fully completed to end the task loop. Provide a concise summary of what was done.",
        ParametersJsonSchema);
    #endregion

    #region Methods
    public Task<ToolResultDto> ExecuteAsync(
        string argumentsJson,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var arguments = WorkspaceToolHelper.ParseArguments(argumentsJson);
        var summary = WorkspaceToolHelper.GetRequiredString(arguments, "summary");

        return Task.FromResult(new ToolResultDto(summary));
    }
    #endregion
}
