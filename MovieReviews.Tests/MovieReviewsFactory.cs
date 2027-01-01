using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.Hosting;

namespace MovieReviews.Tests;

// Boots the real API in memory, with its own throwaway SQLite file and a test JWT key,
// so tests never touch MovieReviews.db or the developer's user secrets.
public class MovieReviewsFactory : WebApplicationFactory<Program>
{
    public const string AdminEmail = "admin@test.com";
    public const string AdminPassword = "Adm1n!Passw0rd";

    private readonly string _dbPath =
        Path.Combine(Path.GetTempPath(), $"moviereviews-test-{Guid.NewGuid():N}.db");

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");
        builder.UseSetting("ConnectionStrings:MovieReviews", $"Data Source={_dbPath}");
        builder.UseSetting("Seed:DemoReviews", "false");
        builder.UseSetting("Seed:AdminEmail", AdminEmail);
        builder.UseSetting("Seed:AdminPassword", AdminPassword);
        builder.UseSetting("Jwt:Key", "test-only-signing-key-that-is-long-enough-1234567890");
        builder.UseSetting("Jwt:Issuer", "MovieReviews");
        builder.UseSetting("Jwt:Audience", "MovieReviewsClient");
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        foreach (var suffix in new[] { "", "-shm", "-wal" })
        {
            try { File.Delete(_dbPath + suffix); } catch (IOException) { }
        }
    }
}
