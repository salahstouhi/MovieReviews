using System.ComponentModel.DataAnnotations;

public record CreateMovieDto(
    [Required][StringLength(200, MinimumLength = 1)] string Title
);
