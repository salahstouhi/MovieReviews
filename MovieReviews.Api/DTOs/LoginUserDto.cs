using System.ComponentModel.DataAnnotations;

public record LoginUserDto
(
    [Required] string Email,
    [Required] string Password
);