using XAXICode.Application.Agent;
using XAXICode.Application.Context;
using XAXICode.Application.Llm;
using XAXICode.Application.Llm.Dto;
using XAXICode.Application.Tools;
using XAXICode.Application.Tools.Dto;

namespace XAXICode.Tests.Agent;

public class AgentOrchestratorTests
{
    private const string ToolName = "test_tool";

    [Fact]
    public async Task RunAsync_WithDirectAnswer_ReturnsContentAndSendsTools()
    {
        //---------------------------------------------------------------------------------------------------------------- Arrange
        var tool = new StubAgentTool(ToolName, _ => new ToolResultDto("unused"));
        var registry = new AssistantToolRegistry([tool], new ToolsOptions { Enabled = [ToolName] });
        var llm = new ScriptedLlmClient(_ => new LlmResponseDto("Hello!"));
        var orchestrator = new AgentOrchestrator(llm, registry, new AgentOrchestratorOptions(), new ContextWindowBuilder(new TokenEstimator(), new ContextBudgetOptions()));
        IReadOnlyList<LlmMessageDto> history = [];

        //---------------------------------------------------------------------------------------------------------------- Act
        var result = await orchestrator.RunAsync(history, "  Hi  ");

        //---------------------------------------------------------------------------------------------------------------- Assert
        Assert.Equal("Hello!", result);
        var request = Assert.Single(llm.Requests);
        Assert.Collection(request.Messages,
            message =>
            {
                Assert.Equal(LlmRole.System, message.Role);
                Assert.False(string.IsNullOrWhiteSpace(message.Content));
            },
            message =>
            {
                Assert.Equal(LlmRole.User, message.Role);
                Assert.Equal("Hi", message.Content);
            });
        var sentTool = Assert.Single(request.Tools!);
        Assert.Equal(ToolName, sentTool.Name);
        Assert.Empty(tool.Calls);
    }

    [Fact]
    public async Task RunAsync_WithToolCall_ExecutesToolAndSendsResultBack()
    {
        //---------------------------------------------------------------------------------------------------------------- Arrange
        var tool = new StubAgentTool(ToolName, arguments => new ToolResultDto($"result:{arguments}"));
        var registry = new AssistantToolRegistry([tool], new ToolsOptions { Enabled = [ToolName] });
        var llm = new ScriptedLlmClient(_ => new LlmResponseDto(null, [new LlmToolUseDto("call-1", ToolName, """{"value":1}""")]), _ => new LlmResponseDto("Final answer"));
        var orchestrator = new AgentOrchestrator(llm, registry, new AgentOrchestratorOptions(), new ContextWindowBuilder(new TokenEstimator(), new ContextBudgetOptions()));

        //---------------------------------------------------------------------------------------------------------------- Act
        var result = await orchestrator.RunAsync([], "Use the tool");

        //---------------------------------------------------------------------------------------------------------------- Assert
        Assert.Equal("Final answer", result);
        Assert.Equal(2, llm.Requests.Count);
        Assert.Equal("""{"value":1}""", Assert.Single(tool.Calls));
        Assert.Collection(llm.Requests[1].Messages,
            message =>
            {
                Assert.Equal(LlmRole.System, message.Role);
                Assert.False(string.IsNullOrWhiteSpace(message.Content));
            },
            message =>
            {
                Assert.Equal(LlmRole.User, message.Role);
                Assert.Equal("Use the tool", message.Content);
            },
            message =>
            {
                Assert.Equal(LlmRole.Assistant, message.Role);
                var toolUse = Assert.Single(message.ToolUses!);
                Assert.Equal("call-1", toolUse.Id);
                Assert.Equal(ToolName, toolUse.Name);
            },
            message =>
            {
                Assert.Equal(LlmRole.Tool, message.Role);
                Assert.Equal("result:{\"value\":1}", message.Content);
                Assert.Equal("call-1", message.ToolCallId);
                Assert.Equal(ToolName, message.ToolName);
            });
    }

    [Fact]
    public async Task RunAsync_WhenToolKeepsCalling_StopsAfterFourIterations()
    {
        //---------------------------------------------------------------------------------------------------------------- Arrange
        var tool = new StubAgentTool(ToolName, _ => new ToolResultDto("result"));
        var registry = new AssistantToolRegistry([tool], new ToolsOptions { Enabled = [ToolName] });
        var options = new AgentOrchestratorOptions();
        var responses = Enumerable.Range(0, options.MaxIterations).Select(index => (Func<LlmRequestDto, LlmResponseDto>)(_ => new LlmResponseDto(null, [new LlmToolUseDto($"call-{index}", ToolName, "{}")]))).ToArray();
        var llm = new ScriptedLlmClient(responses);
        var orchestrator = new AgentOrchestrator(llm, registry, options, new ContextWindowBuilder(new TokenEstimator(), new ContextBudgetOptions()));

        //---------------------------------------------------------------------------------------------------------------- Act
        var exception = await Record.ExceptionAsync(() => orchestrator.RunAsync([], "Loop forever"));

        //---------------------------------------------------------------------------------------------------------------- Assert
        Assert.IsType<InvalidOperationException>(exception);
        Assert.Equal(options.MaxIterations, llm.Requests.Count);
        Assert.Equal(options.MaxIterations - 1, tool.Calls.Count);
    }

    [Fact]
    public async Task RunAsync_UsesConfiguredMaxIterations()
    {
        //---------------------------------------------------------------------------------------------------------------- Arrange
        var tool = new StubAgentTool(ToolName, _ => new ToolResultDto("result"));
        var registry = new AssistantToolRegistry([tool], new ToolsOptions { Enabled = [ToolName] });
        var options = new AgentOrchestratorOptions { MaxIterations = 2 };
        var responses = Enumerable.Range(0, options.MaxIterations).Select(index => (Func<LlmRequestDto, LlmResponseDto>)(_ => new LlmResponseDto(null, [new LlmToolUseDto($"call-{index}", ToolName, "{}")]))).ToArray();
        var llm = new ScriptedLlmClient(responses);
        var orchestrator = new AgentOrchestrator(llm, registry, options, new ContextWindowBuilder(new TokenEstimator(), new ContextBudgetOptions()));

        //---------------------------------------------------------------------------------------------------------------- Act
        var exception = await Record.ExceptionAsync(() => orchestrator.RunAsync([], "Loop forever"));

        //---------------------------------------------------------------------------------------------------------------- Assert
        Assert.IsType<InvalidOperationException>(exception);
        Assert.Equal(2, llm.Requests.Count);
        Assert.Single(tool.Calls);
    }

    [Fact]
    public async Task RunAsync_WithUnknownTool_SendsErrorToModelWithoutExecuting()
    {
        //---------------------------------------------------------------------------------------------------------------- Arrange
        var registry = new AssistantToolRegistry([], new ToolsOptions());
        var llm = new ScriptedLlmClient(_ => new LlmResponseDto(null, [new LlmToolUseDto("call-1", "missing_tool", "{}")]), _ => new LlmResponseDto("Recovered"));
        var orchestrator = new AgentOrchestrator(llm, registry, new AgentOrchestratorOptions(), new ContextWindowBuilder(new TokenEstimator(), new ContextBudgetOptions()));

        //---------------------------------------------------------------------------------------------------------------- Act
        var result = await orchestrator.RunAsync([], "Use missing tool");

        //---------------------------------------------------------------------------------------------------------------- Assert
        Assert.Equal("Recovered", result);
        Assert.Equal(2, llm.Requests.Count);
        var toolMessage = Assert.Single(llm.Requests[1].Messages, message => message.Role == LlmRole.Tool);
        Assert.Equal("Tool 'missing_tool' is not available.", toolMessage.Content);
        Assert.Equal("call-1", toolMessage.ToolCallId);
        Assert.Equal("missing_tool", toolMessage.ToolName);
    }

    [Fact]
    public async Task RunAsync_WhenToolThrows_SendsErrorToModel()
    {
        //---------------------------------------------------------------------------------------------------------------- Arrange
        var tool = new StubAgentTool(ToolName, _ => throw new InvalidOperationException("boom"));
        var registry = new AssistantToolRegistry([tool], new ToolsOptions { Enabled = [ToolName] });
        var llm = new ScriptedLlmClient(_ => new LlmResponseDto(null, [new LlmToolUseDto("call-1", ToolName, "{}")]), _ => new LlmResponseDto("Recovered"));
        var orchestrator = new AgentOrchestrator(llm, registry, new AgentOrchestratorOptions(), new ContextWindowBuilder(new TokenEstimator(), new ContextBudgetOptions()));

        //---------------------------------------------------------------------------------------------------------------- Act
        var result = await orchestrator.RunAsync([], "Use failing tool");

        //---------------------------------------------------------------------------------------------------------------- Assert
        Assert.Equal("Recovered", result);
        var toolMessage = Assert.Single(llm.Requests[1].Messages, message => message.Role == LlmRole.Tool);
        Assert.Equal("Tool 'test_tool' failed: boom", toolMessage.Content);
    }

    [Fact]
    public async Task RunAsync_WhenHistoryExceedsBudget_SendsTrimmedContext()
    {
        //---------------------------------------------------------------------------------------------------------------- Arrange
        var registry = new AssistantToolRegistry([], new ToolsOptions());
        var llm = new ScriptedLlmClient(_ => new LlmResponseDto("Answer"));
        var estimator = new TokenEstimator();
        var budget = new ContextBudgetOptions();
        var orchestrator = new AgentOrchestrator(
            llm,
            registry,
            new AgentOrchestratorOptions(),
            new ContextWindowBuilder(estimator, budget));
        var history = new List<LlmMessageDto>();

        for (var index = 0; index < 200; index++)
        {
            history.Add(new LlmMessageDto(LlmRole.User, $"question {index} " + new string('q', 1000)));
            history.Add(new LlmMessageDto(LlmRole.Assistant, $"answer {index} " + new string('a', 1000)));
        }

        //---------------------------------------------------------------------------------------------------------------- Act
        await orchestrator.RunAsync(history, "current prompt");

        //---------------------------------------------------------------------------------------------------------------- Assert
        var request = Assert.Single(llm.Requests);
        Assert.True(request.Messages.Count < history.Count + 2);
        Assert.True(request.Messages.Sum(estimator.EstimateMessageTokens) <= budget.MaxContextTokens - budget.ReserveOutputTokens);
        Assert.Equal("current prompt", request.Messages[^1].Content);
        Assert.Equal(LlmRole.System, request.Messages[0].Role);
    }

    [Fact]
    public async Task RunAsync_WithInvalidProviderResponse_ThrowsLlmException()
    {
        //---------------------------------------------------------------------------------------------------------------- Arrange
        var registry = new AssistantToolRegistry([], new ToolsOptions());
        var llm = new ScriptedLlmClient(_ => new LlmResponseDto(null));
        var orchestrator = new AgentOrchestrator(llm, registry, new AgentOrchestratorOptions(), new ContextWindowBuilder(new TokenEstimator(), new ContextBudgetOptions()));

        //---------------------------------------------------------------------------------------------------------------- Act
        var exception = await Assert.ThrowsAsync<LlmException>(() => orchestrator.RunAsync([], "Hello"));

        //---------------------------------------------------------------------------------------------------------------- Assert
        Assert.Equal(LlmFailure.InvalidResponse, exception.Failure);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task RunAsync_WithEmptyPrompt_ThrowsArgumentException(string prompt)
    {
        //---------------------------------------------------------------------------------------------------------------- Arrange
        var registry = new AssistantToolRegistry([], new ToolsOptions());
        var llm = new ScriptedLlmClient(_ => new LlmResponseDto("unused"));
        var orchestrator = new AgentOrchestrator(llm, registry, new AgentOrchestratorOptions(), new ContextWindowBuilder(new TokenEstimator(), new ContextBudgetOptions()));

        //---------------------------------------------------------------------------------------------------------------- Act
        var exception = await Record.ExceptionAsync(() => orchestrator.RunAsync([], prompt));

        //---------------------------------------------------------------------------------------------------------------- Assert
        Assert.IsType<ArgumentException>(exception);
        Assert.Empty(llm.Requests);
    }
}
