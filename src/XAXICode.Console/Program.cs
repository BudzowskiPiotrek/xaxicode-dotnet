using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using XAXICode.Application;
using XAXICode.Application.Agent;
using XAXICode.Application.Conversations.Dto;
using XAXICode.Infrastructure;

var builder = Host.CreateApplicationBuilder(new HostApplicationBuilderSettings
{
    Args = args,
    ContentRootPath = AppContext.BaseDirectory
});

// ----------------------------------------------------- Logging
builder.Logging.ClearProviders();
builder.Logging.AddConsole();

// ----------------------------------------------------- Application and Infrastructure
builder.Services.AddApplication();
builder.Services.AddInfrastructure(builder.Configuration);

// ----------------------------------------------------- Host
using var host = builder.Build();
await host.StartAsync();

ConversationDto conversation;
await using (var scope = host.Services.CreateAsyncScope())
{
    var chat = scope.ServiceProvider.GetRequiredService<AgentChatService>();
    conversation = await chat.CreateConversationAsync(DateTime.UtcNow.ToString("yyyy-MM-dd HH:mm:ss"));
}

Console.WriteLine($"Conversation: {conversation.Id}");
Console.WriteLine("Type a message, /clear to start a new conversation, or /exit to quit.");

while (true)
{
    Console.Write("> ");
    var input = Console.ReadLine();

    if (input is null)
    {
        break;
    }

    var prompt = input.Trim();

    if (prompt.Length == 0)
    {
        continue;
    }

    if (prompt.Equals("/exit", StringComparison.OrdinalIgnoreCase))
    {
        break;
    }

    if (prompt.Equals("/clear", StringComparison.OrdinalIgnoreCase))
    {
        await using var newConversationScope = host.Services.CreateAsyncScope();
        var chat = newConversationScope.ServiceProvider.GetRequiredService<AgentChatService>();
        conversation = await chat.CreateConversationAsync(DateTime.UtcNow.ToString("yyyy-MM-dd HH:mm:ss"));
        Console.WriteLine($"Conversation: {conversation.Id}");
        continue;
    }

    try
    {
        await using var scope = host.Services.CreateAsyncScope();
        var chat = scope.ServiceProvider.GetRequiredService<AgentChatService>();
        var answer = await chat.SendAsync(conversation.Id, prompt);
        Console.WriteLine(answer);
    }
    catch (Exception exception)
    {
        Console.Error.WriteLine($"Error: {exception.Message}");
    }
}

await host.StopAsync();
