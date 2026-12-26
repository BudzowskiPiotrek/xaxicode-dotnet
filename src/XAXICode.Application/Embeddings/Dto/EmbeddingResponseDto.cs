namespace XAXICode.Application.Embeddings.Dto;

public sealed record EmbeddingResponseDto(IReadOnlyList<float> Vector);
