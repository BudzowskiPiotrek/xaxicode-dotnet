using Terminal.Gui.ViewBase;
using Terminal.Gui.Views;
using XAXICode.Console.Mvc.Models;

// TextView is the built-in read-only transcript view; its suggested replacement is an external package.
#pragma warning disable CS0618

namespace XAXICode.Console.Mvc.Views;

public sealed class ConsoleView : IDisposable
{
    #region Constants
    private const string Hint = "Enter enviar · /clear nueva conversación · /exit salir";
    private const string HintWithoutClear = "Enter enviar · /exit salir";
    #endregion

    #region Fields
    private readonly Window _window;
    private readonly View _home;
    private readonly View _chat;
    private readonly TextField _homeInput;
    private readonly TextField _chatInput;
    private readonly TextView _transcript;
    private readonly Label _conversationLabel;
    private readonly Label _statusLabel;
    private ConsoleScreen _lastScreen = ConsoleScreen.Home;
    #endregion

    #region Events
    public event EventHandler<string>? SubmitRequested;
    #endregion

    #region Constructors
    public ConsoleView()
    {
        _window = new Window { Title = "XAXICode" };
        _home = BuildHome(out _homeInput);
        _chat = BuildChat(out _chatInput, out _transcript, out _conversationLabel, out _statusLabel);
        _chat.Visible = false;
        _window.Add(_home, _chat);
        _window.Initialized += (_, _) => _homeInput.SetFocus();
    }
    #endregion

    #region Properties
    public Window Window => _window;
    #endregion

    #region Methods
    public void Render(ConsoleModel model)
    {
        var showHome = model.Screen == ConsoleScreen.Home;

        _home.Visible = showHome;
        _chat.Visible = !showHome;
        _homeInput.Enabled = !model.IsBusy;
        _chatInput.Enabled = !model.IsBusy;

        _conversationLabel.Text = model.HasConversation
            ? $"Conversación: {model.ConversationId}"
            : string.Empty;
        _transcript.Text = string.Join("\n\n", model.Messages.Select(FormatMessage));
        _statusLabel.Text = model.IsBusy
            ? "XAXICode está pensando..."
            : model.HasContext
                ? Hint
                : HintWithoutClear;

        if (!showHome)
        {
            _transcript.MoveEnd();
        }

        if (_lastScreen != model.Screen)
        {
            _lastScreen = model.Screen;
            FocusActiveInput();
        }

        _window.SetNeedsDraw();
    }

    public void FocusActiveInput()
    {
        if (_home.Visible)
        {
            _homeInput.SetFocus();
        }
        else
        {
            _chatInput.SetFocus();
        }
    }

    public void Dispose()
    {
        _window.Dispose();
    }
    #endregion

    #region Private Methods
    private View BuildHome(out TextField input)
    {
        var home = new View
        {
            X = 0,
            Y = 0,
            Width = Dim.Fill(),
            Height = Dim.Fill(),
            CanFocus = true,
            TabStop = TabBehavior.NoStop
        };

        var logoWidth = XaxiLogo.Width;
        var logoTop = -(XaxiLogo.Lines.Count / 2) - 2;

        for (var index = 0; index < XaxiLogo.Lines.Count; index++)
        {
            home.Add(new Label
            {
                Text = XaxiLogo.Lines[index],
                X = Pos.Center(),
                Y = Pos.Center() + logoTop + index,
                Width = logoWidth,
                Height = 1
            });
        }

        home.Add(new Label
        {
            Text = "El asistente del vago · tú descansas, yo programo · escribe y pulsa 'Enter' Papu",
            X = Pos.Center(),
            Y = Pos.Center() + 1
        });

        var homeInput = new TextField
        {
            X = Pos.Center(),
            Y = Pos.Center() + 3,
            Width = Dim.Percent(60)
        };
        homeInput.Accepting += (_, eventArgs) =>
        {
            eventArgs.Handled = true;
            AcceptInput(homeInput);
        };
        home.Add(homeInput);
        input = homeInput;

        home.Add(new Label
        {
            Text = HintWithoutClear,
            X = Pos.Center(),
            Y = Pos.Center() + 5
        });

        return home;
    }

    private View BuildChat(
        out TextField input,
        out TextView transcript,
        out Label conversationLabel,
        out Label statusLabel)
    {
        var chat = new View
        {
            X = 0,
            Y = 0,
            Width = Dim.Fill(),
            Height = Dim.Fill(),
            CanFocus = true,
            TabStop = TabBehavior.NoStop
        };

        conversationLabel = new Label
        {
            X = 1,
            Y = 0
        };

        transcript = new TextView
        {
            X = 1,
            Y = 1,
            Width = Dim.Fill(2),
            Height = Dim.Fill(3),
            ReadOnly = true,
            CanFocus = false,
            WordWrap = true
        };

        var chatInput = new TextField
        {
            X = 1,
            Y = Pos.AnchorEnd(2),
            Width = Dim.Fill(2)
        };
        chatInput.Accepting += (_, eventArgs) =>
        {
            eventArgs.Handled = true;
            AcceptInput(chatInput);
        };

        statusLabel = new Label
        {
            Text = Hint,
            X = Pos.Center(),
            Y = Pos.AnchorEnd(1)
        };

        chat.Add(conversationLabel, transcript, chatInput, statusLabel);
        input = chatInput;

        return chat;
    }

    private void AcceptInput(TextField input)
    {
        var text = input.Value?.ToString() ?? string.Empty;

        if (string.IsNullOrWhiteSpace(text))
        {
            return;
        }

        input.Text = string.Empty;
        SubmitRequested?.Invoke(this, text);
    }

    private static string FormatMessage(ConsoleMessage message)
    {
        return message.Kind switch
        {
            ConsoleMessageKind.User => $"> {message.Content}",
            ConsoleMessageKind.Assistant => message.Content,
            ConsoleMessageKind.Tool => $"[Tool] {message.Content}",
            _ => $"[Error] {message.Content}"
        };
    }
    #endregion
}
