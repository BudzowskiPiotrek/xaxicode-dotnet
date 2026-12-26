using XAXICode.Application.Llm;
using XAXICode.Application.Llm.Dto;

namespace XAXICode.Tests.Agent;

public sealed class ScriptedLlmClient : ILlmClient
{
    private readonly Queue<Func<LlmRequestDto, LlmResponseDto>> _responses;
    private readonly List<LlmRequestDto> _requests = [];

    public ScriptedLlmClient(params Func<LlmRequestDto, LlmResponseDto>[] responses)
    {
        _responses = new Queue<Func<LlmRequestDto, LlmResponseDto>>(responses);
    }

    public IReadOnlyList<LlmRequestDto> Requests => _requests;

    public Task<LlmResponseDto> CompleteAsync(
        LlmRequestDto request,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        _requests.Add(request);

        if (_responses.Count == 0)
        {
            throw new InvalidOperationException("No scripted LLM response is available.");
        }

        return Task.FromResult(_responses.Dequeue()(request));
    }
}
