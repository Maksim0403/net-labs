using MongoDB.Bson;
using Reviews.Domain.Entities;

namespace Reviews.Domain.Repositories;

public interface IDiscussionRepository : IRepository<Discussion>
{
    Task<Discussion?> GetByReviewIdAsync(ObjectId reviewId, CancellationToken ct = default);
}

