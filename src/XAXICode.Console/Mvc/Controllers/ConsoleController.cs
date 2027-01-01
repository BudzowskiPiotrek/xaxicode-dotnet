using Microsoft.Extensions.DependencyInjection;
using Terminal.Gui.App;
using XAXICode.Application.Agent;
using XAXICode.Application.Conversations.Dto;
using XAXICode.Console.Mvc.Models;
using XAXICode.Console.Mvc.Views;

namespace XAXICode.Console.Mvc.Controllers;

public sealed class ConsoleController
{
    #region Fields
    private readonly IApplication _app;
    private readonly ConsoleView _view;
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ConsoleModel _model = new();
    #endregion

    #region Constructors
    public ConsoleController(
        IApplication app,
        ConsoleView view,
        IServiceScopeFactory scopeFactory)
    {
        _app = app;
        _view = view;
        _scopeFactory = scopeFactory;

        _view.SubmitRequested += OnSubmitRequested;
    }
    #endregion

    #region Methods
    public async Task InitializeAsync(CancellationToken cancellationToken = default)
    {
        var conversation = await CreateConversationAsync(cancellationToken);

        _model.StartConversation(conversation.Id);
        _model.ShowHome();
        _view.Render(_model);
    }
    #endregion

    #region Private Methods
    private void OnSubmitRequested(object? sender, string input)
    {
        try
        {
            HandleSubmit(input);
        }
        catch (Exception exception)
        {
            ShowError(exception);
        }
    }

    private void HandleSubmit(string rawInput)
    {
        if (_model.IsBusy)
        {
            return;
        }

        var prompt = rawInput.Trim();

        if (prompt.Length == 0)
        {
            return;
        }

        if (prompt.Equals("/exit", StringComparison.OrdinalIgnoreCase))
        {
            _app.RequestStop();
            return;
        }

        if (prompt.Equals("/clear", StringComparison.OrdinalIgnoreCase))
        {
            if (!_model.HasContext)
            {
                return;
            }

            ClearConversation();
            return;
        }

        SendPrompt(prompt);
    }

    private void ClearConversation()
    {
        _model.SetBusy(true);
        RenderNow();

        try
        {
            var conversation = RunBlocking(() => CreateConversationAsync());

            _model.StartConversation(conversation.Id);
            _model.SetBusy(false);
            _view.FocusActiveInput();
            RenderNow();
        }
        catch (Exception exception)
        {
            ShowError(exception);
        }
    }

    private void SendPrompt(string prompt)
    {
        var conversationId = _model.ConversationId;

        _model.ShowChat();
        _model.AddUserMessage(prompt);
        _model.SetBusy(true);
        RenderNow();

        try
        {
            var answer = RunBlocking(async () =>
            {
                await using var scope = _scopeFactory.CreateAsyncScope();
                var chat = scope.ServiceProvider.GetRequiredService<AgentChatService>();
                return await chat.SendAsync(
                    conversationId,
                    prompt,
                    onToolCall: toolCall => _model.AddToolCall(toolCall.Name, toolCall.ArgumentsJson));
            });

            _model.AddAssistantMessage(answer);
            _model.SetBusy(false);
            _view.FocusActiveInput();
            RenderNow();
        }
        catch (Exception exception)
        {
            ShowError(exception);
        }
    }

    private async Task<ConversationDto> CreateConversationAsync(CancellationToken cancellationToken = default)
    {
        await using var scope = _scopeFactory.CreateAsyncScope();
        var chat = scope.ServiceProvider.GetRequiredService<AgentChatService>();
        return await chat.CreateConversationAsync(DateTime.UtcNow.ToString("yyyy-MM-dd HH:mm:ss"), cancellationToken);
    }

    private void ShowError(Exception exception)
    {
        _model.AddError($"Error: {exception.Message}");
        _model.SetBusy(false);
        _view.FocusActiveInput();
        RenderNow();
    }

    private void RenderNow()
    {
        _view.Render(_model);
        _app.LayoutAndDraw(true);
    }

    private static T RunBlocking<T>(Func<Task<T>> operation)
    {
        return Task.Run(operation).GetAwaiter().GetResult();
    }
    #endregion
}
