using System.Text.Json;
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

        db.Movies.AddRange(titles.Distinct().Select(t => new Movie { Title = t }));
        await db.SaveChangesAsync();
    }
}
