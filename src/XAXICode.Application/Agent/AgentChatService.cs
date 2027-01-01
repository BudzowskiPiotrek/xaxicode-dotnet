using XAXICode.Application.Agent.Dto;
using XAXICode.Application.Conversations;
using XAXICode.Application.Conversations.Dto;
using XAXICode.Application.Llm.Dto;
using XAXICode.Domain.Conversations;

namespace XAXICode.Application.Agent;

public sealed class AgentChatService
{
    #region Fields
    private readonly ConversationService _conversations;
    private readonly AgentOrchestrator _orchestrator;
    #endregion

    #region Constructors
    public AgentChatService(
        ConversationService conversations,
        AgentOrchestrator orchestrator)
    {
        _conversations = conversations;
        _orchestrator = orchestrator;
    }
    #endregion

    #region Methods
    public async Task<ConversationDto> CreateConversationAsync(
        string title,
        CancellationToken cancellationToken = default)
    {
        return await _conversations.CreateAsync(title, cancellationToken);
    }

    public async Task<string> SendAsync(
        Guid conversationId,
        string prompt,
        CancellationToken cancellationToken = default,
        Action<ToolCallInfoDto>? onToolCall = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(prompt);

        var normalizedPrompt = prompt.Trim();
        var storedMessages = await _conversations.GetMessagesAsync(conversationId, cancellationToken);

        if (storedMessages is null)
        {
            throw new InvalidOperationException($"Conversation '{conversationId}' was not found.");
        }

        var history = storedMessages
            .Select(message => new LlmMessageDto(ToLlmRole(message.Role), message.Content))
            .ToList();

        await _conversations.AddMessageAsync(
            conversationId,
            MessageRole.User,
            normalizedPrompt,
            cancellationToken);

        var answer = await _orchestrator.RunAsync(
            history,
            normalizedPrompt,
            cancellationToken,
            onToolCall);

        await _conversations.AddMessageAsync(
            conversationId,
            MessageRole.Assistant,
            answer,
            cancellationToken);

        return answer;
    }
    #endregion

    #region Private Methods
    private static LlmRole ToLlmRole(MessageRole role)
    {
        return role switch
        {
            MessageRole.User => LlmRole.User,
            MessageRole.Assistant => LlmRole.Assistant,
            _ => throw new InvalidOperationException(
                $"Unsupported message role '{role}'.")
        };
    }
    #endregion
}
