using System.Text.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

public static class DataExtensions
{
    public static void AddMovieReviewsDB(this WebApplicationBuilder builder)
    {
        var connectionString = builder.Configuration.GetConnectionString("MovieReviews");
        builder.Services.AddSqlite<MovieReviewsContext>(connectionString);
    }

    public static async Task MigrateDatabaseAsync(this WebApplication app)
    {
        using var scope = app.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<MovieReviewsContext>();
        await db.Database.MigrateAsync();
    }

    // Fills the Movies table from Data/movies.json, only when the table is empty.
    // On a brand new database it can also add demo reviews (see Seed:DemoReviews).
    public static async Task SeedMoviesAsync(this WebApplication app)
    {
        using var scope = app.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<MovieReviewsContext>();

        if (await db.Movies.AnyAsync())
        {
            return;
        }

        var path = Path.Combine(app.Environment.ContentRootPath, "Data", "movies.json");
        var titles = JsonSerializer.Deserialize<List<string>>(await File.ReadAllTextAsync(path)) ?? [];

        var movies = titles.Distinct().Select(t => new Movie { Title = t }).ToList();
        db.Movies.AddRange(movies);
        await db.SaveChangesAsync();

        // Demo reviews are added only once, together with the movies, and only when enabled in configuration.
        if (app.Configuration.GetValue<bool>("Seed:DemoReviews"))
        {
            db.Reviews.AddRange(DemoData.CreateReviews(movies));
            await db.SaveChangesAsync();
        }
    }
    public static async Task SeedRolesAsync(this WebApplication app)
    {
        using var scope = app.Services.CreateScope();
        var roles = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<User>>();

        if (!await roles.RoleExistsAsync("Admin"))
        {
            await roles.CreateAsync(new IdentityRole("Admin"));
        }

        var adminEmail = app.Configuration.GetValue<string>("Seed:AdminEmail");
        var adminPassword = app.Configuration.GetValue<string>("Seed:AdminPassword");
        if (adminEmail == null || adminPassword == null)
            return;
        var adminUser = await users.FindByEmailAsync(adminEmail);
        if (adminUser == null)
        {
            adminUser = new User { UserName = adminEmail, Email = adminEmail };
            var created = await users.CreateAsync(adminUser, adminPassword);
            if (!created.Succeeded)
            {
                throw new InvalidOperationException($"Failed to create admin user: {string.Join(", ", created.Errors.Select(e => e.Description))}");
            }
        }
        if (!await users.IsInRoleAsync(adminUser, "Admin"))
        {
            await users.AddToRoleAsync(adminUser, "Admin");
        }
    }
}
