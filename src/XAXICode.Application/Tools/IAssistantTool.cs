using XAXICode.Application.Llm.Dto;
using XAXICode.Application.Tools.Dto;

namespace XAXICode.Application.Tools;

public interface IAssistantTool
{
    LlmToolDto Definition { get; }

    Task<ToolResultDto> ExecuteAsync(string argumentsJson, CancellationToken cancellationToken = default);
}
