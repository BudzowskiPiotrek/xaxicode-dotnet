using XAXICode.Application.Agent.Dto;
using XAXICode.Application.Context;
using XAXICode.Application.Llm;
using XAXICode.Application.Llm.Dto;
using XAXICode.Application.Tools;

namespace XAXICode.Application.Agent;

public sealed class AgentOrchestrator
{
    #region Fields
    private const string SystemPrompt = """
        You are Jarvis, a coding assistant working inside the configured .NET workspace.
        Always reply to the user in Spanish. Keep code, identifiers, file paths and tool arguments unchanged.

        Rules:
        - Paths are relative to the workspace and use forward slashes.
        - You do not know the project until you inspect it with tools. Never invent paths, file contents, results or command output.
        - Do not read or modify bin, obj, .git or .vs.
        - Read a file before editing it. Make minimal changes and do not touch unrelated files.
        - Verify changes with dotnet build; run dotnet test when behavior changes.
        - If something fails or you are unsure, say so and explain what you checked.
        - Never repeat a failed tool call with the same arguments. After two failures, change approach or report the blocker.
        - Never write secrets, API keys or passwords into files.

        Typical flow: locate -> read -> edit -> verify -> summarize changes.
        """;

    private readonly ILlmClient _llmClient;
    private readonly AssistantToolRegistry _toolRegistry;
    private readonly AgentOrchestratorOptions _options;
    private readonly ContextWindowBuilder _contextWindowBuilder;
    #endregion

    #region Constructors
    public AgentOrchestrator(
        ILlmClient llmClient,
        AssistantToolRegistry toolRegistry,
        AgentOrchestratorOptions options,
        ContextWindowBuilder contextWindowBuilder)
    {
        _llmClient = llmClient;
        _toolRegistry = toolRegistry;
        _options = options;
        _contextWindowBuilder = contextWindowBuilder;
    }
    #endregion

    #region Methods
    public async Task<string> RunAsync(
        IReadOnlyList<LlmMessageDto> history,
        string prompt,
        CancellationToken cancellationToken = default,
        Action<ToolCallInfoDto>? onToolCall = null)
    {
        ArgumentNullException.ThrowIfNull(history);
        ArgumentException.ThrowIfNullOrWhiteSpace(prompt);

        var messages = new List<LlmMessageDto>(history.Count + 2)
        {
            new(LlmRole.System, SystemPrompt)
        };
        messages.AddRange(history);
        messages.Add(new LlmMessageDto(LlmRole.User, prompt.Trim()));
        IReadOnlyList<LlmToolDto> tools = _toolRegistry.GetAvailableTools();

        for (var iteration = 0; iteration < _options.MaxIterations; iteration++)
        {
            var windowMessages = _contextWindowBuilder.Build(messages, tools);
            var request = new LlmRequestDto(windowMessages, tools);
            var response = await _llmClient.CompleteAsync(request, cancellationToken);

            if (response is null || !response.IsValid)
            {
                throw new LlmException(
                    LlmFailure.InvalidResponse,
                    "The LLM provider returned an empty or invalid response.");
            }

            if (response.ToolUses is not { Count: > 0 })
            {
                return response.Content!;
            }

            if (iteration == _options.MaxIterations - 1)
            {
                break;
            }

            messages.Add(new LlmMessageDto(
                LlmRole.Assistant,
                response.Content,
                response.ToolUses));

            foreach (var toolUse in response.ToolUses)
            {
                onToolCall?.Invoke(new ToolCallInfoDto(toolUse.Name, toolUse.ArgumentsJson));

                var content = await ExecuteToolAsync(toolUse, cancellationToken);

                messages.Add(new LlmMessageDto(
                    LlmRole.Tool,
                    content,
                    ToolCallId: toolUse.Id,
                    ToolName: toolUse.Name));
            }
        }

        throw new InvalidOperationException($"The agent exceeded the maximum number of iterations ({_options.MaxIterations}).");
    }
    #endregion

    #region Private Methods
    private async Task<string> ExecuteToolAsync(
        LlmToolUseDto toolUse,
        CancellationToken cancellationToken)
    {
        var tool = string.IsNullOrWhiteSpace(toolUse.Name)
            ? null
            : _toolRegistry.Find(toolUse.Name);

        if (tool is null)
        {
            return $"Tool '{toolUse.Name}' is not available.";
        }

        try
        {
            var result = await tool.ExecuteAsync(toolUse.ArgumentsJson, cancellationToken);

            return result?.Content ?? $"Tool '{toolUse.Name}' returned no result.";
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            return $"Tool '{toolUse.Name}' failed: {exception.Message}";
        }
    }
    #endregion
}
