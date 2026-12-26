using XAXICode.Application.Llm.Dto;

namespace XAXICode.Application.Llm;

public interface ILlmClient
{
    Task<LlmResponseDto> CompleteAsync(LlmRequestDto request, CancellationToken cancellationToken = default);
}
