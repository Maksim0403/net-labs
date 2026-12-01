using Microsoft.AspNetCore.Mvc;
using Platform.Shared.Auth.Extensions;
using Platform.Shared.Auth.Permissions;
using Shipping.Bll.Abstractions;
using Shipping.Bll.Dto;

namespace Shipping.Api.Controllers;

/// <summary>
/// REST-ендпоінти замовлень відповідно до матриці permissions (Таблиця 3.3.1).
/// </summary>
[ApiController]
[Route("orders")]
[Route("api/orders")]
public class OrdersController : ControllerBase
{
    private readonly IShipmentService _shipments;
    private readonly ILogger<OrdersController> _logger;

    public OrdersController(IShipmentService shipments, ILogger<OrdersController> logger)
    {
        _shipments = shipments;
        _logger = logger;
    }

    [HttpGet]
    [RequirePermission("orders:read")]
    public async Task<ActionResult<IReadOnlyList<ShipmentDto>>> GetOrders(
        [FromQuery] long customerId = 1, [FromQuery] byte? status = null,
        [FromQuery] int page = 1, [FromQuery] int pageSize = 20,
        CancellationToken ct = default)
    {
        _logger.LogInformation("User {UserId} requested orders list.", User.GetUserId());
        var result = await _shipments.GetCustomerShipmentsAsync(customerId, status, page, pageSize, ct);
        return Ok(result);
    }

    [HttpPost]
    [RequirePermission("orders:create")]
    public async Task<ActionResult<ShipmentDto>> CreateOrder([FromBody] CreateShipmentDto input, CancellationToken ct)
    {
        var created = await _shipments.CreateAsync(input, ct);
        return Created($"/orders/{created.Id}", created);
    }

    [HttpPut("{id:long}")]
    [RequirePermission("orders:update")]
    public async Task<IActionResult> UpdateOrder(long id, [FromBody] string newStatus, CancellationToken ct)
    {
        await _shipments.ChangeStatusAsync(id, newStatus, ct);
        return Ok(new { OrderId = id, Status = newStatus, UpdatedBy = User.GetUsername() });
    }

    [HttpDelete("{id:long}")]
    [RequirePermission("orders:delete")]
    public async Task<IActionResult> DeleteOrder(long id, CancellationToken ct)
    {
        await _shipments.CancelAsync(id, ct);
        return NoContent();
    }

    [HttpPost("{id:long}/approve")]
    [RequirePermission("orders:approve")]
    public async Task<IActionResult> ApproveOrder(long id, CancellationToken ct)
    {
        await _shipments.ConfirmAsync(id, ct);
        return Ok(new { OrderId = id, ApprovedBy = User.GetUsername() });
    }
}

