using XAXICode.Application.Llm.Dto;
using XAXICode.Application.Tools;
using XAXICode.Application.Tools.Dto;

namespace XAXICode.Tests.Agent;

internal sealed class StubAgentTool : IAssistantTool
{
    private readonly Func<string, ToolResultDto> _execute;
    private readonly List<string> _calls = [];

    public StubAgentTool(string name, Func<string, ToolResultDto> execute)
    {
        Definition = new LlmToolDto(name, "Stub tool.", """{"type":"object"}""");
        _execute = execute;
    }

    public LlmToolDto Definition { get; }

    public IReadOnlyList<string> Calls => _calls;

    public Task<ToolResultDto> ExecuteAsync(
        string argumentsJson,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        _calls.Add(argumentsJson);

        return Task.FromResult(_execute(argumentsJson));
    }
}
