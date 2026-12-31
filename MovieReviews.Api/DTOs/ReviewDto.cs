public record ReviewDto
(
    int Id,
    int MovieId,
    string ReviewerName,
    int Rating,
    string Comment,
    string? UserId
);
