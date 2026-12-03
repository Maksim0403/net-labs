namespace Reviews.Domain.Repositories;

public interface IProcessedEventRepository
{
    Task<bool> TryAddAsync(Guid eventId, CancellationToken ct = default);
}

