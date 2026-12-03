namespace Platform.Shared.Auth.Policies;

public static class AuthorizationPolicies
{
    public const string OrdersRead = "orders:read";
    public const string OrdersCreate = "orders:create";
    public const string OrdersUpdate = "orders:update";
    public const string OrdersDelete = "orders:delete";
    public const string OrdersApprove = "orders:approve";

    public const string ProductsRead = "products:read";
    public const string ProductsCreate = "products:create";
    public const string ProductsUpdate = "products:update";
    public const string ProductsDelete = "products:delete";
    public const string ProductsPublish = "products:publish";

    public const string PaymentsRead = "payments:read";
    public const string PaymentsProcess = "payments:process";
    public const string PaymentsRefund = "payments:refund";

    public const string AdminOnly = "admin.only";
    public const string ManagerOnly = "manager.only";

    public static readonly Dictionary<string, HashSet<string>> RolePermissions =
        new(StringComparer.OrdinalIgnoreCase)
        {
            ["Admin"] = new(StringComparer.OrdinalIgnoreCase)
            {
                OrdersRead, OrdersCreate, OrdersUpdate, OrdersDelete, OrdersApprove,
                ProductsRead, ProductsCreate, ProductsUpdate, ProductsDelete, ProductsPublish,
                PaymentsRead, PaymentsProcess, PaymentsRefund
            },
            ["Manager"] = new(StringComparer.OrdinalIgnoreCase)
            {
                OrdersRead, OrdersUpdate, OrdersApprove,
                ProductsRead, ProductsUpdate, ProductsPublish
            },
            ["User"] = new(StringComparer.OrdinalIgnoreCase)
            {
                OrdersRead, OrdersCreate,
                ProductsRead
            },
            ["Guest"] = new(StringComparer.OrdinalIgnoreCase)
            {
                ProductsRead
            }
        };
}
