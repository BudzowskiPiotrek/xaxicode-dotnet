using XAXICode.Application.Llm.Dto;

namespace XAXICode.Application.Context;

public sealed class TokenEstimator : ITokenEstimator
{
    #region Fields
    public const int CharsPerToken = 4;

    private const int MessageOverheadTokens = 4;
    private const int ToolOverheadTokens = 8;
    private const int ToolUseOverheadTokens = 6;
    #endregion

    #region Methods
    public int EstimateTokens(string? text)
    {
        if (string.IsNullOrEmpty(text))
        {
            return 0;
        }

        return (text.Length + CharsPerToken - 1) / CharsPerToken;
    }

    public int EstimateMessageTokens(LlmMessageDto message)
    {
        ArgumentNullException.ThrowIfNull(message);

        var tokens = MessageOverheadTokens
            + EstimateTokens(message.Content)
            + EstimateTokens(message.ToolCallId)
            + EstimateTokens(message.ToolName);

        if (message.ToolUses is { Count: > 0 } toolUses)
        {
            foreach (var toolUse in toolUses)
            {
                tokens += ToolUseOverheadTokens
                    + EstimateTokens(toolUse.Id)
                    + EstimateTokens(toolUse.Name)
                    + EstimateTokens(toolUse.ArgumentsJson);
            }
        }

        return tokens;
    }

    public int EstimateToolTokens(LlmToolDto tool)
    {
        ArgumentNullException.ThrowIfNull(tool);

        return ToolOverheadTokens
            + EstimateTokens(tool.Name)
            + EstimateTokens(tool.Description)
            + EstimateTokens(tool.ParametersJsonSchema);
    }
    #endregion
}
