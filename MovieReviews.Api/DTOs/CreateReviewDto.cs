using System.ComponentModel.DataAnnotations;

public record CreateReviewDto
(
    int MovieId,
    [Range(1, 5)] int Rating,
    [Required][StringLength(1000)] string Comment
);
