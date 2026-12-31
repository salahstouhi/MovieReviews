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
}
