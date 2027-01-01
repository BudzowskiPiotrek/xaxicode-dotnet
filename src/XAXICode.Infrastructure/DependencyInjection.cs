using XAXICode.Application.Agent;
using XAXICode.Application.Context;
using XAXICode.Application.Conversations;
using XAXICode.Application.Documents;
using XAXICode.Application.Embeddings;
using XAXICode.Application.Llm;
using XAXICode.Application.Rag;
using XAXICode.Application.Tools;
using XAXICode.Application.Vectors;
using XAXICode.Infrastructure.Agent;
using XAXICode.Infrastructure.Context;
using XAXICode.Infrastructure.Conversations;
using XAXICode.Infrastructure.Documents;
using XAXICode.Infrastructure.Embeddings;
using XAXICode.Infrastructure.Llm;
using XAXICode.Infrastructure.Persistence;
using XAXICode.Infrastructure.Persistence.Context;
using XAXICode.Infrastructure.Rag;
using XAXICode.Infrastructure.Tools;
using XAXICode.Infrastructure.Vectors;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace XAXICode.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        // PostgreSQL ---------------------------------------------------------------------------
        services.AddOptions<PostgresOptions>()
                .Bind(configuration.GetSection(PostgresOptions.SectionName))
                .ValidateOnStart();

        services.AddSingleton<IValidateOptions<PostgresOptions>, PostgresOptionsValidator>();

        services.AddDbContext<ConversationDbContext>((serviceProvider, options) =>
        {
            var postgres = serviceProvider.GetRequiredService<IOptions<PostgresOptions>>().Value;

            options.UseNpgsql(postgres.Postgres);
        });

        // Agent orchestrator -------------------------------------------------------------------
        services.AddOptions<AgentOrchestratorOptions>()
                .Bind(configuration.GetSection(AgentOrchestratorOptions.SectionName))
                .ValidateOnStart();

        services.AddSingleton<IValidateOptions<AgentOrchestratorOptions>, AgentOrchestratorOptionsValidator>();
        services.AddSingleton(provider => provider.GetRequiredService<IOptions<AgentOrchestratorOptions>>().Value);

        // Context budget -----------------------------------------------------------------------
        services.AddOptions<ContextBudgetOptions>()
                .Bind(configuration.GetSection(ContextBudgetOptions.SectionName))
                .ValidateOnStart();

        services.AddSingleton<IValidateOptions<ContextBudgetOptions>, ContextBudgetOptionsValidator>();
        services.AddSingleton(provider => provider.GetRequiredService<IOptions<ContextBudgetOptions>>().Value);

        // Conversation services ----------------------------------------------------------------
        services.AddScoped<IConversationRepository, EfConversationRepository>();

        // Vector storage -----------------------------------------------------------------------
        services.AddScoped<IVectorStore, PostgresVectorStore>();

        // RAG ----------------------------------------------------------------------------------
        services.AddOptions<RagOptions>()
                .Bind(configuration.GetSection(RagOptions.SectionName))
                .ValidateOnStart();

        services.AddSingleton<IValidateOptions<RagOptions>, RagOptionsValidator>();
        services.AddSingleton(provider => provider.GetRequiredService<IOptions<RagOptions>>().Value);

        // Assistant tools ----------------------------------------------------------------------
        services.AddOptions<ToolsOptions>()
                .Bind(configuration.GetSection(ToolsOptions.SectionName))
                .ValidateOnStart();

        services.AddSingleton<IValidateOptions<ToolsOptions>, ToolsOptionsValidator>();
        services.AddSingleton(provider => provider.GetRequiredService<IOptions<ToolsOptions>>().Value);

        // Document ingestion -------------------------------------------------------------------
        services.AddOptions<DocumentExtractionOptions>()
                .Bind(configuration.GetSection(DocumentExtractionOptions.SectionName))
                .ValidateOnStart();

        services.AddSingleton<IValidateOptions<DocumentExtractionOptions>, DocumentExtractionOptionsValidator>();
        services.AddSingleton<IDocumentTextExtractor, PlainTextDocumentTextExtractor>();

        // LLM services -------------------------------------------------------------------------
        var provider = configuration["Llm:Provider"];

        if (string.IsNullOrWhiteSpace(provider))
        {
            provider = "OpenAI";
        }

        switch (provider.Trim().ToLowerInvariant())
        {
            case "openai":
                services.AddOptions<OpenAiLlmOptions>()
                        .Bind(configuration.GetSection(OpenAiLlmOptions.SectionName))
                        .ValidateOnStart();

                services.AddSingleton<IValidateOptions<OpenAiLlmOptions>, OpenAiLlmOptionsValidator>();
                services.AddSingleton<ILlmClient, OpenAiLlmClient>();
                break;

            case "google":
                services.AddOptions<GoogleLlmOptions>()
                        .Bind(configuration.GetSection(GoogleLlmOptions.SectionName))
                        .ValidateOnStart();

                services.AddSingleton<IValidateOptions<GoogleLlmOptions>, GoogleLlmOptionsValidator>();
                services.AddSingleton<ILlmClient, GoogleLlmClient>();
                break;

            default:
                throw new InvalidOperationException(
                    "Llm:Provider must be 'OpenAI' or 'Google'.");
        }

        // Embedding services -------------------------------------------------------------------
        services.AddOptions<EmbeddingClientOptions>()
                .Bind(configuration.GetSection(EmbeddingClientOptions.SectionName))
                .ValidateOnStart();

        services.AddSingleton<IValidateOptions<EmbeddingClientOptions>, EmbeddingClientOptionsValidator>();
        services.AddSingleton<IEmbeddingGenerator, ClientEmbeddingGenerator>();

        // Shared Http Client -------------------------------------------------------------------
        services.AddSingleton(_ => new HttpClient
        {
            Timeout = Timeout.InfiniteTimeSpan
        });

        return services;
    }
}
