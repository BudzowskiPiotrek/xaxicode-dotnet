using XAXICode.Application.Agent;
using XAXICode.Application.Context;
using XAXICode.Application.Conversations;
using XAXICode.Application.Documents;
using XAXICode.Application.Rag;
using XAXICode.Application.Tools;
using XAXICode.Application.Tools.Implementations;
using Microsoft.Extensions.DependencyInjection;

namespace XAXICode.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddScoped<ConversationService>();
        services.AddSingleton<ITokenEstimator, TokenEstimator>();
        services.AddSingleton<ContextWindowBuilder>();
        services.AddScoped<AgentOrchestrator>();
        services.AddScoped<AgentChatService>();
        services.AddScoped<DocumentIngestionService>();
        services.AddScoped<RagService>();
        services.AddScoped<IAssistantTool, RagSearchTool>();
        services.AddScoped<IAssistantTool, ListDirectoryTool>();
        services.AddScoped<IAssistantTool, ReadFileTool>();
        services.AddScoped<IAssistantTool, SearchFilesTool>();
        services.AddScoped<IAssistantTool, GetFileInfoTool>();
        services.AddScoped<IAssistantTool, WriteFileTool>();
        services.AddScoped<IAssistantTool, EditFileTool>();
        services.AddScoped<IAssistantTool, ApplyPatchTool>();
        services.AddScoped<IAssistantTool, FinishTaskTool>();
        services.AddScoped<AssistantToolRegistry>();

        return services;
    }
}
