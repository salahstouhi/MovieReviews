using System.ComponentModel.DataAnnotations;

public record RegisterUserDto
(
    [Required] string UserName,
    [Required][EmailAddress]
    [RegularExpression(@"^[^@\s]+@[^@\s]+\.[^@\s]+$", ErrorMessage = "Email must look like name@domain.com.")]
    string Email,
    [Required] string Password
);