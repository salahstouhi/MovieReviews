using Microsoft.AspNetCore.Identity;

public static class UserEndpoint
{
    public static void MapUserEndpoints(this WebApplication app)
    {
        var group = app.MapGroup("/users").WithTags("Users");
        MapRegisterUser(group);
        MapLoginUser(group);
    }

    private static void MapRegisterUser(RouteGroupBuilder group)
    {
        group.MapPost("/register", async (RegisterUserDto registerUserDto, UserManager<User> userManager, TokenService tokens) =>
        {
            var user = new User
            {
                UserName = registerUserDto.UserName,
                Email = registerUserDto.Email
            };

            var result = await userManager.CreateAsync(user, registerUserDto.Password);

            if (!result.Succeeded)
                return Results.BadRequest(result.Errors);

            return Results.Ok(await tokens.CreateAuthResponseAsync(user));
        });
    }

    private static void MapLoginUser(RouteGroupBuilder group)
    {
        group.MapPost("/login", async (LoginUserDto loginUserDto, UserManager<User> userManager, SignInManager<User> signInManager, TokenService tokens) =>
        {
            var user = await userManager.FindByEmailAsync(loginUserDto.Email);
            if (user == null)
                return Results.Unauthorized();

            var result = await signInManager.CheckPasswordSignInAsync(user, loginUserDto.Password, lockoutOnFailure: true);
            if (!result.Succeeded)
                return Results.Unauthorized();

            return Results.Ok(await tokens.CreateAuthResponseAsync(user));
        });
    }
}