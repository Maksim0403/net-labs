using Shipping.Domain.Models;

namespace Shipping.Dal.Abstractions;

public interface IShipmentRepository : IGenericRepository<Shipment>
{
    Task<Shipment?> GetWithItemsAsync(long shipmentId, CancellationToken ct = default);

    Task<IReadOnlyList<Shipment>> GetPageAsync(long customerId, byte? status, int page, int pageSize, CancellationToken ct = default);

    Task ConfirmAsync(long shipmentId, string confirmedBy, CancellationToken ct = default);

    Task ChangeStatusAsync(long shipmentId, ShipmentStatus newStatus, string changedBy, CancellationToken ct = default);

    Task CancelAsync(long shipmentId, string changedBy, CancellationToken ct = default);

    Task UpdateCourierSnapshotAsync(long courierId, string fullName, string phone, CancellationToken ct = default);
}
