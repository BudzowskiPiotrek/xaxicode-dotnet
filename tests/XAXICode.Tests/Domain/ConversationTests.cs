using XAXICode.Domain.Conversations;

namespace XAXICode.Tests.Domain;

public class ConversationTests
{
    [Fact]
    public void Constructor_CreatesEmptyConversationWithTrimmedTitle()
    {
        //---------------------------------------------------------------------------------------------------------------- Arrange
        var id = Guid.NewGuid();
        var createdAt = DateTimeOffset.UtcNow.AddMinutes(-5);

        //---------------------------------------------------------------------------------------------------------------- Act
        var conversation = new Conversation(id, "  Session  ", createdAt);

        //---------------------------------------------------------------------------------------------------------------- Assert
        Assert.Equal(id, conversation.Id);
        Assert.Equal("Session", conversation.Title);
        Assert.Equal(createdAt, conversation.CreatedAt);
        Assert.Equal(createdAt, conversation.UpdatedAt);
        Assert.Empty(conversation.Messages);
    }

    [Fact]
    public void Constructor_RejectsEmptyIdAndEmptyTitle()
    {
        //---------------------------------------------------------------------------------------------------------------- Arrange
        var createdAt = DateTimeOffset.UtcNow;

        //---------------------------------------------------------------------------------------------------------------- Act and Assert
        Assert.Throws<ArgumentException>(() => new Conversation(Guid.Empty, "Session", createdAt));
        Assert.Throws<ArgumentException>(() => new Conversation(Guid.NewGuid(), "   ", createdAt));
    }

    [Fact]
    public void Constructor_RejectsTooLongTitle()
    {
        //---------------------------------------------------------------------------------------------------------------- Arrange
        var title = new string('a', Conversation.TitleMaxLength + 1);

        //---------------------------------------------------------------------------------------------------------------- Act and Assert
        Assert.Throws<ArgumentOutOfRangeException>(
            () => new Conversation(Guid.NewGuid(), title, DateTimeOffset.UtcNow));
    }

    [Fact]
    public void AddMessage_AddsMessageAndUpdatesUpdatedAt()
    {
        //---------------------------------------------------------------------------------------------------------------- Arrange
        var createdAt = DateTimeOffset.UtcNow.AddMinutes(-5);
        var messageAt = DateTimeOffset.UtcNow;
        var conversation = new Conversation(Guid.NewGuid(), "Session", createdAt);

        //---------------------------------------------------------------------------------------------------------------- Act
        var message = conversation.AddMessage(MessageRole.User, "Hello", messageAt);

        //---------------------------------------------------------------------------------------------------------------- Assert
        Assert.Single(conversation.Messages);
        Assert.Same(message, conversation.Messages[0]);
        Assert.Equal(messageAt, conversation.UpdatedAt);
    }
}
