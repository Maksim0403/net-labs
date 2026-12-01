using Fleet.Bll.Services;
using Microsoft.AspNetCore.Mvc;
using Platform.Shared.Auth.Extensions;
using Platform.Shared.Auth.Permissions;

namespace Fleet.Api.Controllers;

public record ChangePriceRequest(decimal NewPrice);
public record RenameProductRequest(string NewName);
public record CreateProductRequest(string Name, decimal Price, string? Sku = null);
public record UpdateProductRequest(string Name, decimal Price);

/// <summary>
/// Контролер каталогу продуктів відповідно до матриці permissions (Таблиця 3.3.2).
/// </summary>
[ApiController]
[Route("products")]
[Route("api/products")]
public class ProductsController(ICatalogService catalogService) : ControllerBase
{
    private static readonly List<object> CatalogItems =
    [
        new { Id = 1, Sku = "DEL-STD", Name = "Standard Delivery", Price = 120.00m, Published = true },
        new { Id = 2, Sku = "DEL-EXP", Name = "Express Delivery", Price = 250.00m, Published = true }
    ];

    [HttpGet]
    [RequirePermission("products:read")]
    public IActionResult GetProducts()
    {
        return Ok(CatalogItems);
    }

    [HttpPost]
    [RequirePermission("products:create")]
    public IActionResult CreateProduct([FromBody] CreateProductRequest request)
    {
        var created = new
        {
            Id = CatalogItems.Count + 1,
            Sku = request.Sku ?? $"PRD-{CatalogItems.Count + 1:000}",
            request.Name,
            request.Price,
            Published = false,
            CreatedBy = User.GetUsername()
        };
        CatalogItems.Add(created);
        return Created($"/products/{created.Id}", created);
    }

    [HttpPut("{id:int}")]
    [RequirePermission("products:update")]
    public IActionResult UpdateProduct(int id, [FromBody] UpdateProductRequest request)
    {
        return Ok(new { ProductId = id, request.Name, request.Price, UpdatedBy = User.GetUsername() });
    }

    [HttpDelete("{id:int}")]
    [RequirePermission("products:delete")]
    public IActionResult DeleteProduct(int id)
    {
        return NoContent();
    }

    [HttpPost("{id:int}/publish")]
    [RequirePermission("products:publish")]
    public IActionResult PublishProduct(int id)
    {
        return Ok(new { ProductId = id, Published = true, PublishedBy = User.GetUsername() });
    }

    [HttpPut("{id:int}/price")]
    [RequirePermission("products:update")]
    public async Task<IActionResult> ChangePrice(int id, [FromBody] ChangePriceRequest request, CancellationToken ct)
    {
        await catalogService.ChangePriceAsync(id, request.NewPrice, ct);
        return Ok(new { ProductId = id, request.NewPrice, Message = "Price updated and event published" });
    }

    [HttpPut("{id:int}/rename")]
    [RequirePermission("products:update")]
    public async Task<IActionResult> Rename(int id, [FromBody] RenameProductRequest request, CancellationToken ct)
    {
        await catalogService.RenameProductAsync(id, request.NewName, ct);
        return Ok(new { ProductId = id, request.NewName, Message = "Product renamed and event published" });
    }
}
