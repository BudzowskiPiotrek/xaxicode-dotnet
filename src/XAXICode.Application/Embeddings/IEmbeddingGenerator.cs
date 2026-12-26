using XAXICode.Application.Embeddings.Dto;

namespace XAXICode.Application.Embeddings;

public interface IEmbeddingGenerator
{
    Task<EmbeddingResponseDto> GenerateAsync(EmbeddingRequestDto request, CancellationToken cancellationToken = default);
}
