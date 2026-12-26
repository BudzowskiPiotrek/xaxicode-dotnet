namespace XAXICode.Application.Rag.Dto;

public sealed record RagRetrievalDto(
    bool HasContext,
    IReadOnlyList<RagSourceDto> Sources);
