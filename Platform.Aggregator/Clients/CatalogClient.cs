namespace Platform.Aggregator.Clients;

public class CatalogClient(HttpClient httpClient, ILogger<FleetClient> logger) : FleetClient(httpClient, logger);

public class OrdersClient(HttpClient httpClient, ILogger<ShippingClient> logger) : ShippingClient(httpClient, logger);

