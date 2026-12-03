namespace Shipping.Domain.Models;

public enum ShipmentStatus : byte
{
    Draft = 0,
    Confirmed = 1,
    InTransit = 2,
    Delivered = 3,
    Cancelled = 4
}

