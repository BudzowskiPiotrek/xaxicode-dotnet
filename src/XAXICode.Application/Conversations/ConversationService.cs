using XAXICode.Application.Conversations.Dto;
using XAXICode.Domain.Conversations;

namespace XAXICode.Application.Conversations;

public sealed class ConversationService
{
    #region Fields
    private readonly IConversationRepository _repository;
    #endregion

    #region Constructors
    public ConversationService(IConversationRepository repository)
    {
        _repository = repository;
    }
    #endregion

    #region Methods
    public async Task<ConversationDto> CreateAsync(
        string title,
        CancellationToken cancellationToken = default)
    {
        var conversation = new Conversation(
            Guid.NewGuid(),
            title,
            DateTimeOffset.UtcNow);

        await _repository.AddAsync(conversation, cancellationToken);

        return ConversationDto.FromDomain(conversation);
    }

    public async Task<ConversationDto?> GetAsync(
        Guid id,
        CancellationToken cancellationToken = default)
    {
        var conversation = await _repository.FindByIdAsync(id, cancellationToken);

        return conversation is null
            ? null
            : ConversationDto.FromDomain(conversation);
    }

    public async Task<MessageDto?> AddMessageAsync(
        Guid id,
        MessageRole role,
        string content,
        CancellationToken cancellationToken = default)
    {
        var conversation = await _repository.FindByIdAsync(id, cancellationToken);

        if (conversation is null)
        {
            return null;
        }

        var message = conversation.AddMessage(
            role,
            content,
            DateTimeOffset.UtcNow);

        await _repository.UpdateAsync(conversation, cancellationToken);

        return MessageDto.FromDomain(message);
    }

    public async Task<IReadOnlyList<MessageDto>?> GetMessagesAsync(
        Guid id,
        CancellationToken cancellationToken = default)
    {
        var conversation = await _repository.FindByIdAsync(id, cancellationToken);

        return conversation?.Messages
            .Select(MessageDto.FromDomain)
            .ToArray();
    }
    #endregion
}