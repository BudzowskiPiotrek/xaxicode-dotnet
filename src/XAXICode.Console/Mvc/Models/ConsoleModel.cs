namespace XAXICode.Console.Mvc.Models;

public enum ConsoleScreen
{
    Home,
    Chat
}

public enum ConsoleMessageKind
{
    User,
    Assistant,
    Tool,
    Error
}

public sealed record ConsoleMessage(ConsoleMessageKind Kind, string Content);

public sealed class ConsoleModel
{
    #region Fields
    private readonly List<ConsoleMessage> _messages = [];
    #endregion

    #region Properties
    public ConsoleScreen Screen { get; private set; } = ConsoleScreen.Home;

    public Guid ConversationId { get; private set; }

    public bool HasConversation => ConversationId != Guid.Empty;

    public bool HasContext => _messages.Count > 0;

    public bool IsBusy { get; private set; }

    public IReadOnlyList<ConsoleMessage> Messages => _messages;
    #endregion

    #region Methods
    public void StartConversation(Guid conversationId)
    {
        ConversationId = conversationId;
        _messages.Clear();
        IsBusy = false;
    }

    public void ShowHome()
    {
        Screen = ConsoleScreen.Home;
    }

    public void ShowChat()
    {
        Screen = ConsoleScreen.Chat;
    }

    public void AddUserMessage(string content)
    {
        _messages.Add(new ConsoleMessage(ConsoleMessageKind.User, content));
    }

    public void AddAssistantMessage(string content)
    {
        _messages.Add(new ConsoleMessage(ConsoleMessageKind.Assistant, content));
    }

    public void AddToolCall(string name, string argumentsJson)
    {
        const int maxArgumentsLength = 300;
        var arguments = argumentsJson.Length > maxArgumentsLength
            ? argumentsJson[..maxArgumentsLength] + "..."
            : argumentsJson;

        _messages.Add(new ConsoleMessage(ConsoleMessageKind.Tool, $"{name} {arguments}"));
    }

    public void AddError(string content)
    {
        _messages.Add(new ConsoleMessage(ConsoleMessageKind.Error, content));
    }

    public void SetBusy(bool isBusy)
    {
        IsBusy = isBusy;
    }
    #endregion
}
