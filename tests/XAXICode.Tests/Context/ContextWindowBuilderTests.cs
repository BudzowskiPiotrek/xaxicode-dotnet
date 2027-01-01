using XAXICode.Application.Context;
using XAXICode.Application.Llm.Dto;

namespace XAXICode.Tests.Context;

public class ContextWindowBuilderTests
{
    private readonly TokenEstimator _estimator = new();
    private readonly ContextBudgetOptions _options = new();

    [Fact]
    public void Build_UnderBudget_ReturnsMessagesUnchanged()
    {
        //---------------------------------------------------------------------------------------------------------------- Arrange
        var builder = CreateBuilder();
        var messages = new List<LlmMessageDto>
        {
            System(),
            new(LlmRole.User, "question"),
            new(LlmRole.Assistant, "answer"),
            new(LlmRole.User, "current")
        };

        //---------------------------------------------------------------------------------------------------------------- Act
        var result = builder.Build(messages);

        //---------------------------------------------------------------------------------------------------------------- Assert
        Assert.Equal(messages, result);
    }

    [Fact]
    public void Build_OverBudget_MasksOldOversizedToolResult()
    {
        //---------------------------------------------------------------------------------------------------------------- Arrange
        var builder = CreateBuilder();
        var hugeContent = new string('a', _options.MaxToolResultChars * 20);
        var messages = new List<LlmMessageDto>
        {
            System(),
            new(LlmRole.User, "old question"),
            new(LlmRole.Assistant, null, [new LlmToolUseDto("call-1", "read_file", "{}")]),
            new(LlmRole.Tool, hugeContent, ToolCallId: "call-1", ToolName: "read_file"),
            new(LlmRole.User, "new question")
        };

        //---------------------------------------------------------------------------------------------------------------- Act
        var result = builder.Build(messages);

        //---------------------------------------------------------------------------------------------------------------- Assert
        var toolMessage = Assert.Single(result, message => message.Role == LlmRole.Tool);
        Assert.NotEqual(hugeContent, toolMessage.Content);
        Assert.True(toolMessage.Content!.Length < hugeContent.Length);
        Assert.Equal("call-1", toolMessage.ToolCallId);
        Assert.Equal("read_file", toolMessage.ToolName);
        Assert.True(FitsBudget(result));
    }

    [Fact]
    public void Build_OverBudget_KeepsToolUseAndToolResultTogether()
    {
        //---------------------------------------------------------------------------------------------------------------- Arrange
        var builder = CreateBuilder();
        var messages = new List<LlmMessageDto> { System() };
        var toolContent = new string('r', _options.MaxToolResultChars - 1);

        for (var index = 0; index < 20; index++)
        {
            var callId = $"call-{index}";
            messages.Add(new LlmMessageDto(LlmRole.User, $"use tool {index}"));
            messages.Add(new LlmMessageDto(LlmRole.Assistant, null, [new LlmToolUseDto(callId, "read_file", "{}")]));
            messages.Add(new LlmMessageDto(LlmRole.Tool, toolContent, ToolCallId: callId, ToolName: "read_file"));
        }

        messages.Add(new LlmMessageDto(LlmRole.User, "final question"));

        //---------------------------------------------------------------------------------------------------------------- Act
        var result = builder.Build(messages);

        //---------------------------------------------------------------------------------------------------------------- Assert
        Assert.True(result.Count < messages.Count);
        Assert.True(FitsBudget(result));
        Assert.Equal("final question", result[^1].Content);
        AssertPairInvariant(result);
    }

    [Fact]
    public void Build_WhenCurrentToolResultIsHuge_TruncatesItWithinBudget()
    {
        //---------------------------------------------------------------------------------------------------------------- Arrange
        var builder = CreateBuilder();
        var messages = new List<LlmMessageDto>
        {
            System(),
            new(LlmRole.User, "read the file"),
            new(LlmRole.Assistant, null, [new LlmToolUseDto("call-1", "read_file", "{}")]),
            new(LlmRole.Tool, new string('x', 200_000), ToolCallId: "call-1", ToolName: "read_file")
        };

        //---------------------------------------------------------------------------------------------------------------- Act
        var result = builder.Build(messages);

        //---------------------------------------------------------------------------------------------------------------- Assert
        var toolMessage = Assert.Single(result, message => message.Role == LlmRole.Tool);
        Assert.True(toolMessage.Content!.Length < 200_000);
        Assert.Equal("read the file", result.Single(message => message.Role == LlmRole.User).Content);
        Assert.True(FitsBudget(result));
    }

    [Fact]
    public void Build_WhenCurrentUserMessageIsTooLarge_TruncatesItWithinBudget()
    {
        //---------------------------------------------------------------------------------------------------------------- Arrange
        var builder = CreateBuilder();
        var messages = new List<LlmMessageDto>
        {
            System(),
            new(LlmRole.User, new string('q', 200_000))
        };

        //---------------------------------------------------------------------------------------------------------------- Act
        var result = builder.Build(messages);

        //---------------------------------------------------------------------------------------------------------------- Assert
        Assert.Equal(LlmRole.System, result[0].Role);
        Assert.Equal(LlmRole.User, result[^1].Role);
        Assert.True(result[^1].Content!.Length < 200_000);
        Assert.True(FitsBudget(result));
    }

    [Fact]
    public void Build_AccountsForToolsTokens()
    {
        //---------------------------------------------------------------------------------------------------------------- Arrange
        var builder = CreateBuilder();
        var tool = new LlmToolDto("big_tool", new string('d', 60_000), """{"type":"object"}""");
        var messages = new List<LlmMessageDto>
        {
            System(),
            new(LlmRole.User, new string('q', 100_000))
        };

        //---------------------------------------------------------------------------------------------------------------- Act
        var result = builder.Build(messages, [tool]);

        //---------------------------------------------------------------------------------------------------------------- Assert
        Assert.True(FitsBudget(result, tool));
    }

    private ContextWindowBuilder CreateBuilder()
    {
        return new ContextWindowBuilder(_estimator, _options);
    }

    private bool FitsBudget(IReadOnlyList<LlmMessageDto> messages, params LlmToolDto[] tools)
    {
        var tokens = messages.Sum(_estimator.EstimateMessageTokens)
            + tools.Sum(_estimator.EstimateToolTokens);

        return tokens <= _options.MaxContextTokens - _options.ReserveOutputTokens;
    }

    private static void AssertPairInvariant(IReadOnlyList<LlmMessageDto> messages)
    {
        var assistantToolIds = messages
            .Where(message => message.Role == LlmRole.Assistant && message.ToolUses is { Count: > 0 })
            .SelectMany(message => message.ToolUses!.Select(toolUse => toolUse.Id))
            .ToList();
        var toolIds = messages
            .Where(message => message.Role == LlmRole.Tool)
            .Select(message => message.ToolCallId)
            .ToList();

        Assert.Equal(assistantToolIds.Order(), toolIds.Order());
    }

    private static LlmMessageDto System()
    {
        return new LlmMessageDto(LlmRole.System, "You are a test assistant.");
    }
}
