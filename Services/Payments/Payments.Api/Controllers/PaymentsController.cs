using Microsoft.AspNetCore.Mvc;
using Platform.Shared.Auth.Permissions;

namespace Payments.Api.Controllers;

public record ProcessPaymentRequest(decimal Amount, string Currency, string Description);
public record RefundPaymentRequest(long PaymentId, decimal Amount, string Reason);

[ApiController]
[Route("payments")]
[Route("api/payments")]
public class PaymentsController : ControllerBase
{
    private static readonly List<object> DummyPayments = new()
    {
        new { Id = 1L, Amount = 150.00m, Currency = "UAH", Status = "Completed", Description = "Доставка №1", CreatedAt = DateTime.UtcNow.AddHours(-2) },
        new { Id = 2L, Amount = 350.50m, Currency = "UAH", Status = "Completed", Description = "Доставка №2", CreatedAt = DateTime.UtcNow.AddHours(-1) }
    };

   
    [HttpGet]
    [RequirePermission("payments:read")]
    public IActionResult GetPayments()
    {
        return Ok(DummyPayments);
    }

    [HttpPost("process")]
    [RequirePermission("payments:process")]
    public IActionResult ProcessPayment([FromBody] ProcessPaymentRequest request)
    {
        var payment = new
        {
            Id = DateTime.UtcNow.Ticks,
            request.Amount,
            request.Currency,
            Status = "Processed",
            request.Description,
            CreatedAt = DateTime.UtcNow
        };
        DummyPayments.Add(payment);
        return Ok(new { Message = "Платіж успішно оброблено.", Payment = payment });
    }

    [HttpPost("refund")]
    [RequirePermission("payments:refund")]
    public IActionResult RefundPayment([FromBody] RefundPaymentRequest request)
    {
        return Ok(new
        {
            Message = "Кошти за платежем успішно повернено.",
            request.PaymentId,
            request.Amount,
            request.Reason,
            RefundedAt = DateTime.UtcNow
        });
    }
}

