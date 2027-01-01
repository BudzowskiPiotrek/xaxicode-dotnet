using XAXICode.Application.Context;
using XAXICode.Application.Llm.Dto;

namespace XAXICode.Tests.Context;

public class ContextWindowBuilderTests
{
    private readonly TokenEstimator _estimator = new();

    [Fact]
    public void Build_UnderBudget_ReturnsMessagesUnchanged()
    {
        //---------------------------------------------------------------------------------------------------------------- Arrange
        var builder = CreateBuilder(maxContextTokens: 1000, reserveOutputTokens: 50, maxToolResultChars: 100);
        var messages = BuildHistory(toolResultChars: 50);

        //---------------------------------------------------------------------------------------------------------------- Act
        var result = builder.Build(messages);

        //---------------------------------------------------------------------------------------------------------------- Assert
        Assert.Equal(messages, result);
    }

    [Fact]
    public void Build_OverBudget_MasksOldOversizedToolResult()
    {
        //---------------------------------------------------------------------------------------------------------------- Arrange
        var builder = CreateBuilder(maxContextTokens: 400, reserveOutputTokens: 50, maxToolResultChars: 100);
        var messages = new List<LlmMessageDto>
        {
            System(),
            new(LlmRole.User, "old question"),
            new(LlmRole.Assistant, null, [new LlmToolUseDto("call-1", "read_file", "{}")]),
            new(LlmRole.Tool, new string('a', 4000), ToolCallId: "call-1", ToolName: "read_file"),
            new(LlmRole.User, "new question")
        };

        //---------------------------------------------------------------------------------------------------------------- Act
        var result = builder.Build(messages);

        //---------------------------------------------------------------------------------------------------------------- Assert
        var toolMessage = Assert.Single(result, message => message.Role == LlmRole.Tool);
        Assert.Contains("omitted", toolMessage.Content);
        Assert.Equal("call-1", toolMessage.ToolCallId);
        Assert.Equal("read_file", toolMessage.ToolName);
        Assert.True(EstimateTotal(result) <= 350);
    }

    [Fact]
    public void Build_OverBudget_DropsOldestMessagesKeepingSystemAndLastUserMessage()
    {
        //---------------------------------------------------------------------------------------------------------------- Arrange
        var builder = CreateBuilder(maxContextTokens: 320, reserveOutputTokens: 20, maxToolResultChars: 500);
        var messages = new List<LlmMessageDto> { System() };

        for (var index = 0; index < 12; index++)
        {
            messages.Add(new LlmMessageDto(LlmRole.User, $"question {index} " + new string('q', 80)));
            messages.Add(new LlmMessageDto(LlmRole.Assistant, $"answer {index} " + new string('a', 80)));
        }

        var lastUser = new LlmMessageDto(LlmRole.User, "final question");
        messages.Add(lastUser);

        //---------------------------------------------------------------------------------------------------------------- Act
        var result = builder.Build(messages);

        //---------------------------------------------------------------------------------------------------------------- Assert
        Assert.Equal(LlmRole.System, result[0].Role);
        Assert.Equal(lastUser, result[^1]);
        Assert.True(result.Count < messages.Count);
        Assert.True(EstimateTotal(result) <= 300);
    }

    [Fact]
    public void Build_OverBudget_DropsAssistantToolUseTogetherWithToolResult()
    {
        //---------------------------------------------------------------------------------------------------------------- Arrange
        var builder = CreateBuilder(maxContextTokens: 200, reserveOutputTokens: 20, maxToolResultChars: 10_000);
        var messages = new List<LlmMessageDto>
        {
            System(),
            new(LlmRole.User, "old question"),
            new(LlmRole.Assistant, null, [new LlmToolUseDto("call-1", "read_file", "{}")]),
            new(LlmRole.Tool, new string('r', 600), ToolCallId: "call-1", ToolName: "read_file"),
            new(LlmRole.User, "final question")
        };

        //---------------------------------------------------------------------------------------------------------------- Act
        var result = builder.Build(messages);

        //---------------------------------------------------------------------------------------------------------------- Assert
        Assert.DoesNotContain(result, message => message.Role == LlmRole.Tool);
        Assert.DoesNotContain(result, message => message.Role == LlmRole.Assistant && message.ToolUses is { Count: > 0 });
        Assert.Equal("final question", result[^1].Content);
        Assert.True(EstimateTotal(result) <= 180);
    }

    [Fact]
    public void Build_WhenCurrentToolResultIsHuge_TruncatesItWithinBudget()
    {
        //---------------------------------------------------------------------------------------------------------------- Arrange
        var builder = CreateBuilder(maxContextTokens: 400, reserveOutputTokens: 20, maxToolResultChars: 100);
        var messages = new List<LlmMessageDto>
        {
            System(),
            new(LlmRole.User, "read the file"),
            new(LlmRole.Assistant, null, [new LlmToolUseDto("call-1", "read_file", "{}")]),
            new(LlmRole.Tool, new string('x', 8000), ToolCallId: "call-1", ToolName: "read_file")
        };

        //---------------------------------------------------------------------------------------------------------------- Act
        var result = builder.Build(messages);

        //---------------------------------------------------------------------------------------------------------------- Assert
        var toolMessage = Assert.Single(result, message => message.Role == LlmRole.Tool);
        Assert.Contains("Truncated", toolMessage.Content);
        Assert.True(toolMessage.Content!.Length < 8000);
        Assert.True(EstimateTotal(result) <= 380);
        Assert.Equal("read the file", result.Single(message => message.Role == LlmRole.User).Content);
    }

    [Fact]
    public void Build_WhenCurrentUserMessageIsTooLarge_TruncatesItWithinBudget()
    {
        //---------------------------------------------------------------------------------------------------------------- Arrange
        var builder = CreateBuilder(maxContextTokens: 300, reserveOutputTokens: 20, maxToolResultChars: 100);
        var messages = new List<LlmMessageDto>
        {
            System(),
            new(LlmRole.User, new string('q', 5000))
        };

        //---------------------------------------------------------------------------------------------------------------- Act
        var result = builder.Build(messages);

        //---------------------------------------------------------------------------------------------------------------- Assert
        Assert.Equal(LlmRole.System, result[0].Role);
        Assert.Equal(LlmRole.User, result[^1].Role);
        Assert.Contains("shortened", result[^1].Content);
        Assert.True(EstimateTotal(result) <= 280);
    }

    [Fact]
    public void Build_AccountsForToolsTokens()
    {
        //---------------------------------------------------------------------------------------------------------------- Arrange
        var builder = CreateBuilder(maxContextTokens: 200, reserveOutputTokens: 20, maxToolResultChars: 100);
        var tools = new List<LlmToolDto>
        {
            new("big_tool", new string('d', 400), """{"type":"object"}""")
        };
        var messages = new List<LlmMessageDto>
        {
            System(),
            new(LlmRole.User, new string('q', 400))
        };

        //---------------------------------------------------------------------------------------------------------------- Act
        var result = builder.Build(messages, tools);

        //---------------------------------------------------------------------------------------------------------------- Assert
        var toolTokens = _estimator.EstimateToolTokens(tools[0]);
        Assert.True(EstimateTotal(result) + toolTokens <= 180);
        Assert.Contains("shortened", result[^1].Content);
    }

    private ContextWindowBuilder CreateBuilder(int maxContextTokens, int reserveOutputTokens, int maxToolResultChars)
    {
        return new ContextWindowBuilder(
            _estimator,
            new ContextBudgetOptions
            {
                MaxContextTokens = maxContextTokens,
                ReserveOutputTokens = reserveOutputTokens,
                MaxToolResultChars = maxToolResultChars
            });
    }

    private List<LlmMessageDto> BuildHistory(int toolResultChars)
    {
        return
        [
            System(),
            new LlmMessageDto(LlmRole.User, "question"),
            new LlmMessageDto(LlmRole.Assistant, "answer"),
            new LlmMessageDto(LlmRole.User, "use tool"),
            new LlmMessageDto(LlmRole.Assistant, null, [new LlmToolUseDto("call-1", "read_file", "{}")]),
            new LlmMessageDto(LlmRole.Tool, new string('r', toolResultChars), ToolCallId: "call-1", ToolName: "read_file"),
            new LlmMessageDto(LlmRole.User, "current")
        ];
    }

    private static LlmMessageDto System()
    {
        return new LlmMessageDto(LlmRole.System, "You are a test assistant.");
    }

    private int EstimateTotal(IReadOnlyList<LlmMessageDto> messages)
    {
        return messages.Sum(_estimator.EstimateMessageTokens);
    }
}
