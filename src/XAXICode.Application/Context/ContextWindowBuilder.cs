using System.Text;
using XAXICode.Application.Llm.Dto;

namespace XAXICode.Application.Context;

public sealed class ContextWindowBuilder
{
    #region Fields
    private const int TruncationMarginChars = 32;

    private readonly ITokenEstimator _estimator;
    private readonly ContextBudgetOptions _options;
    #endregion

    #region Constructors
    public ContextWindowBuilder(ITokenEstimator estimator, ContextBudgetOptions options)
    {
        ArgumentNullException.ThrowIfNull(estimator);
        ArgumentNullException.ThrowIfNull(options);

        _estimator = estimator;
        _options = options;
    }
    #endregion

    #region Methods
    public IReadOnlyList<LlmMessageDto> Build(
        IReadOnlyList<LlmMessageDto> messages,
        IReadOnlyList<LlmToolDto>? tools = null)
    {
        ArgumentNullException.ThrowIfNull(messages);

        var budget = _options.MaxContextTokens - _options.ReserveOutputTokens;
        var toolTokens = EstimateTools(tools);
        var working = messages.ToList();

        if (!IsOverBudget(working, toolTokens, budget))
        {
            return working;
        }

        MaskOldToolResults(working, budget, toolTokens);
        DropOldestMessages(working, budget, toolTokens);
        ShrinkToolResults(working, budget, toolTokens);
        ShrinkLastUserMessage(working, budget, toolTokens);

        return working;
    }
    #endregion

    #region Private Methods
    private bool IsOverBudget(IReadOnlyList<LlmMessageDto> messages, int toolTokens, int budget)
    {
        return EstimateTotal(messages, toolTokens) > budget;
    }

    private int EstimateTotal(IReadOnlyList<LlmMessageDto> messages, int toolTokens)
    {
        var tokens = toolTokens;

        foreach (var message in messages)
        {
            tokens += _estimator.EstimateMessageTokens(message);
        }

        return tokens;
    }

    private int EstimateTools(IReadOnlyList<LlmToolDto>? tools)
    {
        if (tools is not { Count: > 0 })
        {
            return 0;
        }

        var tokens = 0;

        foreach (var tool in tools)
        {
            tokens += _estimator.EstimateToolTokens(tool);
        }

        return tokens;
    }

    private void MaskOldToolResults(List<LlmMessageDto> messages, int budget, int toolTokens)
    {
        var newestToolGroupStart = FindNewestToolGroupStart(messages);

        for (var index = 0; index < newestToolGroupStart && IsOverBudget(messages, toolTokens, budget); index++)
        {
            var message = messages[index];

            if (message.Role != LlmRole.Tool ||
                message.Content is null ||
                message.Content.Length <= _options.MaxToolResultChars)
            {
                continue;
            }

            messages[index] = message with
            {
                Content = BuildOmittedPlaceholder(message.Content.Length, message.ToolName)
            };
        }
    }

    private void DropOldestMessages(List<LlmMessageDto> messages, int budget, int toolTokens)
    {
        while (IsOverBudget(messages, toolTokens, budget) && TryRemoveOldestChunk(messages))
        {
        }
    }

    private static bool TryRemoveOldestChunk(List<LlmMessageDto> messages)
    {
        var start = CountLeadingSystemMessages(messages);
        var protectedStart = FindLastUserMessageIndex(messages);

        if (start >= protectedStart)
        {
            return false;
        }

        var end = start + 1;

        if (messages[start].Role == LlmRole.Assistant && messages[start].ToolUses is { Count: > 0 })
        {
            while (end < messages.Count && messages[end].Role == LlmRole.Tool)
            {
                end++;
            }
        }

        if (end > protectedStart)
        {
            return false;
        }

        messages.RemoveRange(start, end - start);

        return true;
    }

    private void ShrinkToolResults(List<LlmMessageDto> messages, int budget, int toolTokens)
    {
        for (var index = 0; index < messages.Count && IsOverBudget(messages, toolTokens, budget); index++)
        {
            if (messages[index].Role == LlmRole.Tool && !string.IsNullOrEmpty(messages[index].Content))
            {
                ShrinkMessage(
                    messages,
                    index,
                    budget,
                    toolTokens,
                    "tool result",
                    "Re-run the tool with a narrower range or query if you need more.");
            }
        }
    }

    private void ShrinkLastUserMessage(List<LlmMessageDto> messages, int budget, int toolTokens)
    {
        var index = FindLastUserMessageIndex(messages);

        if (messages.Count == 0 ||
            index < CountLeadingSystemMessages(messages) ||
            messages[index].Role != LlmRole.User)
        {
            return;
        }

        ShrinkMessage(
            messages,
            index,
            budget,
            toolTokens,
            "user message",
            "The prompt was shortened to fit the context budget.");
    }

    private void ShrinkMessage(
        List<LlmMessageDto> messages,
        int index,
        int budget,
        int toolTokens,
        string label,
        string instruction)
    {
        var message = messages[index];
        var content = message.Content ?? string.Empty;
        var keep = content.Length;

        while (keep > 0)
        {
            var overflow = EstimateTotal(messages, toolTokens) - budget;

            if (overflow <= 0)
            {
                return;
            }

            keep = Math.Max(0, keep - overflow * TokenEstimator.CharsPerToken - TruncationMarginChars);
            messages[index] = message with
            {
                Content = BuildTruncatedContent(content, keep, label, instruction)
            };
        }
    }

    private static int CountLeadingSystemMessages(IReadOnlyList<LlmMessageDto> messages)
    {
        var index = 0;

        while (index < messages.Count && messages[index].Role == LlmRole.System)
        {
            index++;
        }

        return index;
    }

    private static int FindLastUserMessageIndex(IReadOnlyList<LlmMessageDto> messages)
    {
        for (var index = messages.Count - 1; index >= 0; index--)
        {
            if (messages[index].Role == LlmRole.User)
            {
                return index;
            }
        }

        return messages.Count - 1;
    }

    private static int FindNewestToolGroupStart(IReadOnlyList<LlmMessageDto> messages)
    {
        if (messages.Count == 0 || messages[^1].Role != LlmRole.Tool)
        {
            return messages.Count;
        }

        var index = messages.Count - 1;

        while (index > 0 && messages[index - 1].Role == LlmRole.Tool)
        {
            index--;
        }

        return index;
    }

    private static string BuildOmittedPlaceholder(int originalChars, string? toolName)
    {
        var name = string.IsNullOrWhiteSpace(toolName) ? "unknown" : toolName;

        return $"[Tool result omitted to save context: {originalChars} chars from '{name}'. Re-run the tool if needed.]";
    }

    private static string BuildTruncatedContent(
        string content,
        int keepChars,
        string label,
        string instruction)
    {
        var builder = new StringBuilder();

        if (keepChars > 0)
        {
            builder.Append(content, 0, Math.Min(keepChars, content.Length));
            builder.Append('\n');
        }

        var removed = Math.Max(0, content.Length - keepChars);
        builder.Append($"[Truncated {label}: {removed} of {content.Length} chars removed to fit the context budget. {instruction}]");

        return builder.ToString();
    }
    #endregion
}
