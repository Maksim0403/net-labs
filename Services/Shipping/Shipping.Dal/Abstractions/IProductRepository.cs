namespace Shipping.Dal.Abstractions;

public interface IProductRepository
{
    Task UpdateSnapshotAsync(int productId, string name, decimal price, CancellationToken ct = default);
}

