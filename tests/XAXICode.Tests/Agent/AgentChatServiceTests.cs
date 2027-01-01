using XAXICode.Application.Agent;
using XAXICode.Application.Context;
using XAXICode.Application.Conversations;
using XAXICode.Application.Llm;
using XAXICode.Application.Llm.Dto;
using XAXICode.Application.Tools;
using XAXICode.Domain.Conversations;
using XAXICode.Tests.Conversations;

namespace XAXICode.Tests.Agent;

public class AgentChatServiceTests
{
    [Fact]
    public async Task SendAsync_PersistsUserAndAssistantMessagesAndSendsHistory()
    {
        //---------------------------------------------------------------------------------------------------------------- Arrange
        var repository = new InMemoryConversationRepository();
        var conversations = new ConversationService(repository);
        var registry = new AssistantToolRegistry([], new ToolsOptions());
        var llm = new ScriptedLlmClient(_ => new LlmResponseDto("First answer"), _ => new LlmResponseDto("Second answer"));
        var orchestrator = new AgentOrchestrator(llm, registry, new AgentOrchestratorOptions(), new ContextWindowBuilder(new TokenEstimator(), new ContextBudgetOptions()));
        var chat = new AgentChatService(conversations, orchestrator);
        var conversation = await chat.CreateConversationAsync("Agent chat");

        //---------------------------------------------------------------------------------------------------------------- Act
        var first = await chat.SendAsync(conversation.Id, "First question");
        var second = await chat.SendAsync(conversation.Id, "Second question");

        //---------------------------------------------------------------------------------------------------------------- Assert
        Assert.Equal("First answer", first);
        Assert.Equal("Second answer", second);
        var messages = await conversations.GetMessagesAsync(conversation.Id);
        Assert.NotNull(messages);
        Assert.Collection(messages,
            message =>
            {
                Assert.Equal(MessageRole.User, message.Role);
                Assert.Equal("First question", message.Content);
            },
            message =>
            {
                Assert.Equal(MessageRole.Assistant, message.Role);
                Assert.Equal("First answer", message.Content);
            },
            message =>
            {
                Assert.Equal(MessageRole.User, message.Role);
                Assert.Equal("Second question", message.Content);
            },
            message =>
            {
                Assert.Equal(MessageRole.Assistant, message.Role);
                Assert.Equal("Second answer", message.Content);
            });
        Assert.Collection(llm.Requests[1].Messages,
            message =>
            {
                Assert.Equal(LlmRole.System, message.Role);
                Assert.False(string.IsNullOrWhiteSpace(message.Content));
            },
            message =>
            {
                Assert.Equal(LlmRole.User, message.Role);
                Assert.Equal("First question", message.Content);
            },
            message =>
            {
                Assert.Equal(LlmRole.Assistant, message.Role);
                Assert.Equal("First answer", message.Content);
            },
            message =>
            {
                Assert.Equal(LlmRole.User, message.Role);
                Assert.Equal("Second question", message.Content);
            });
    }

    [Fact]
    public async Task SendAsync_WhenLlmFails_PersistsUserMessageOnly()
    {
        //---------------------------------------------------------------------------------------------------------------- Arrange
        var repository = new InMemoryConversationRepository();
        var conversations = new ConversationService(repository);
        var registry = new AssistantToolRegistry([], new ToolsOptions());
        var llm = new ScriptedLlmClient(_ => throw new LlmException(LlmFailure.ProviderError, "boom"));
        var orchestrator = new AgentOrchestrator(llm, registry, new AgentOrchestratorOptions(), new ContextWindowBuilder(new TokenEstimator(), new ContextBudgetOptions()));
        var chat = new AgentChatService(conversations, orchestrator);
        var conversation = await chat.CreateConversationAsync("Agent chat");

        //---------------------------------------------------------------------------------------------------------------- Act
        var exception = await Assert.ThrowsAsync<LlmException>(() => chat.SendAsync(conversation.Id, "Will fail"));

        //---------------------------------------------------------------------------------------------------------------- Assert
        Assert.Equal(LlmFailure.ProviderError, exception.Failure);
        var messages = await conversations.GetMessagesAsync(conversation.Id);
        Assert.NotNull(messages);
        var message = Assert.Single(messages);
        Assert.Equal(MessageRole.User, message.Role);
        Assert.Equal("Will fail", message.Content);
    }

    [Fact]
    public async Task SendAsync_WithUnknownConversation_ThrowsWithoutCallingLlm()
    {
        //---------------------------------------------------------------------------------------------------------------- Arrange
        var conversations = new ConversationService(new InMemoryConversationRepository());
        var registry = new AssistantToolRegistry([], new ToolsOptions());
        var llm = new ScriptedLlmClient(_ => new LlmResponseDto("unused"));
        var orchestrator = new AgentOrchestrator(llm, registry, new AgentOrchestratorOptions(), new ContextWindowBuilder(new TokenEstimator(), new ContextBudgetOptions()));
        var chat = new AgentChatService(conversations, orchestrator);

        //---------------------------------------------------------------------------------------------------------------- Act
        var exception = await Record.ExceptionAsync(() => chat.SendAsync(Guid.NewGuid(), "Hello"));

        //---------------------------------------------------------------------------------------------------------------- Assert
        Assert.IsType<InvalidOperationException>(exception);
        Assert.Empty(llm.Requests);
    }
}
