using Reviews.Application.DTOs;

namespace Reviews.WebApi.Models;

public sealed record CreateReviewRequest(
    long ShipmentId,
    long CustomerId,
    long CourierId,
    string CourierName,
    string Type,
    int Rating,
    string Text,
    ReviewCriteriaDto? Criteria = null
);

public sealed record UpdateReviewRequest(
    int Rating,
    string Text,
    ReviewCriteriaDto? Criteria,
    int Version
);

public sealed record AddCommentRequest(
    string Author,
    string Text,
    int Version
);

