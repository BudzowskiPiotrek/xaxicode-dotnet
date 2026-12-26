using XAXICode.Application.Vectors.Dto;

namespace XAXICode.Application.Vectors;

public interface IVectorStore
{
    Task UpsertAsync(VectorRecordDto record, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<VectorSearchResultDto>> SearchAsync(VectorSearchQueryDto query, CancellationToken cancellationToken = default);
}
