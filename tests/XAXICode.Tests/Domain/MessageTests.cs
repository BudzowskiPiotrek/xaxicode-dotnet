using XAXICode.Domain.Conversations;

namespace XAXICode.Tests.Domain;

public class MessageTests
{
    [Fact]
    public void Constructor_CreatesMessageWithTrimmedContent()
    {
        //---------------------------------------------------------------------------------------------------------------- Arrange
        var id = Guid.NewGuid();
        var createdAt = DateTimeOffset.UtcNow;

        //---------------------------------------------------------------------------------------------------------------- Act
        var message = new Message(id, MessageRole.Assistant, "  Hello  ", createdAt);

        //---------------------------------------------------------------------------------------------------------------- Assert
        Assert.Equal(id, message.Id);
        Assert.Equal(MessageRole.Assistant, message.Role);
        Assert.Equal("Hello", message.Content);
        Assert.Equal(createdAt, message.CreatedAt);
    }

    [Fact]
    public void Constructor_RejectsInvalidArguments()
    {
        //---------------------------------------------------------------------------------------------------------------- Arrange
        var id = Guid.NewGuid();
        var createdAt = DateTimeOffset.UtcNow;

        //---------------------------------------------------------------------------------------------------------------- Act and Assert
        Assert.Throws<ArgumentException>(() => new Message(Guid.Empty, MessageRole.User, "Hello", createdAt));
        Assert.Throws<ArgumentOutOfRangeException>(() => new Message(id, (MessageRole)99, "Hello", createdAt));
        Assert.Throws<ArgumentException>(() => new Message(id, MessageRole.User, "   ", createdAt));
    }

    [Fact]
    public void Constructor_RejectsTooLongContent()
    {
        //---------------------------------------------------------------------------------------------------------------- Arrange
        var content = new string('a', Message.ContentMaxLength + 1);

        //---------------------------------------------------------------------------------------------------------------- Act and Assert
        Assert.Throws<ArgumentOutOfRangeException>(
            () => new Message(Guid.NewGuid(), MessageRole.User, content, DateTimeOffset.UtcNow));
    }
}
