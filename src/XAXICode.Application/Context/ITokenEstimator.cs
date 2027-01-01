using XAXICode.Application.Llm.Dto;

namespace XAXICode.Application.Context;

public interface ITokenEstimator
{
    int EstimateTokens(string? text);

    int EstimateMessageTokens(LlmMessageDto message);

    int EstimateToolTokens(LlmToolDto tool);
}
