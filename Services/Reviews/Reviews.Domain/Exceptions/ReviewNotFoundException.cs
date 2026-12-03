namespace Reviews.Domain.Exceptions;

public sealed class ReviewNotFoundException : DomainException
{
    public ReviewNotFoundException(string id) : base($"Відгук з ідентифікатором '{id}' не знайдено.") { }
}

