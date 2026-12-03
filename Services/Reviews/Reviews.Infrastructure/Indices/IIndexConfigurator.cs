namespace Reviews.Infrastructure.Indices;

public interface IIndexConfigurator
{
    Task EnsureIndexesAsync(CancellationToken ct = default);
}

