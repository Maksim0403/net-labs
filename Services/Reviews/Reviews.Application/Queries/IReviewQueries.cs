using Reviews.Application.Common;
using Reviews.Application.DTOs;

namespace Reviews.Application.Queries;

public interface IReviewQueries
{
    Task<ReviewDto?> GetByIdAsync(string id, CancellationToken ct = default);
    Task<PagedResult<ReviewDto>> GetListAsync(GetReviewsQuery query, CancellationToken ct = default);
}

