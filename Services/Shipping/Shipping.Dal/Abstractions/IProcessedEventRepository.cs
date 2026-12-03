namespace Shipping.Dal.Abstractions;

public interface IProcessedEventRepository
{
    Task<bool> TryAddAsync(Guid eventId, CancellationToken ct = default);
}

