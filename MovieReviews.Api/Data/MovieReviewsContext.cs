using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

public class MovieReviewsContext : IdentityDbContext<User>
{
    public MovieReviewsContext(DbContextOptions<MovieReviewsContext> options) : base(options)
    {
    }

    public DbSet<Movie> Movies => Set<Movie>();
    public DbSet<Review> Reviews => Set<Review>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        // Movie titles are unique, ignoring case (SQLite NOCASE collation applies to the index and to comparisons).
        modelBuilder.Entity<Movie>()
            .Property(m => m.Title)
            .UseCollation("NOCASE");
        modelBuilder.Entity<Movie>()
            .HasIndex(m => m.Title)
            .IsUnique();

        // One review per user per movie (reviews from before accounts existed have a null UserId and are exempt).
        modelBuilder.Entity<Review>()
            .HasIndex(r => new { r.UserId, r.MovieId })
            .IsUnique();
    }
}
