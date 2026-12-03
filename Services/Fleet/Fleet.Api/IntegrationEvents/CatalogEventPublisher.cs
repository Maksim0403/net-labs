using Platform.EventBus;
using Platform.EventBus.Events;

namespace Fleet.Api.IntegrationEvents;

public class CatalogEventPublisher(IEventPublisher publisher)
{
    public Task PublishAsync<T>(T @event, string routingKey, CancellationToken ct = default)
        where T : IntegrationEvent
        => publisher.PublishAsync(@event, "catalog-events", routingKey, ct);
}

