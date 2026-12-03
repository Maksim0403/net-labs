using System.Data;

namespace Shipping.Dal.Abstractions;

public interface IUnitOfWork : IAsyncDisposable
{
    ICustomerRepository Customers { get; }
    IShipmentRepository Shipments { get; }
    IServiceTypeRepository ServiceTypes { get; }
    IProcessedEventRepository ProcessedEvents { get; }
    IProductRepository Products { get; }

    Task BeginTransactionAsync(IsolationLevel level = IsolationLevel.ReadCommitted, CancellationToken ct = default);
    Task CommitAsync(CancellationToken ct = default);
    Task RollbackAsync(CancellationToken ct = default);
}
