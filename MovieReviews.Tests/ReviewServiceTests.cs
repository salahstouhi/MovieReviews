using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace MovieReviews.Tests;

// Unit tests for the review rules. No HTTP: we hand the service a throwaway in-memory database
// (the same idea as dragging a different reference into a slot in the Unity Inspector).
public class ReviewServiceTests : IDisposable
{
    private readonly SqliteConnection _connection;

    public ReviewServiceTests()
    {
        // An in-memory SQLite database lives only as long as its connection stays open.
        _connection = new SqliteConnection("DataSource=:memory:");
        _connection.Open();

        using var db = NewContext();
        db.Database.EnsureCreated();
    }

    public void Dispose() => _connection.Dispose();

    // ---- helpers ----

    private MovieReviewsContext NewContext(params IInterceptor[] interceptors)
    {
        var options = new DbContextOptionsBuilder<MovieReviewsContext>()
            .UseSqlite(_connection)
            .AddInterceptors(interceptors)
            .Options;
        return new MovieReviewsContext(options);
    }

    private ReviewService NewService(params IInterceptor[] interceptors) => new(NewContext(interceptors));

    private int SeedMovie(string title = "Test Movie")
    {
        using var db = NewContext();
        var movie = new Movie { Title = title };
        db.Movies.Add(movie);
        db.SaveChanges();
        return movie.Id;
    }

    private string SeedUser(string name = "alice")
    {
        using var db = NewContext();
        var user = new User { Id = Guid.NewGuid().ToString(), UserName = name + Guid.NewGuid().ToString("N")[..6] };
        db.Users.Add(user);
        db.SaveChanges();
        return user.Id;
    }

    private int SeedReview(int movieId, string userId, int rating = 3, string comment = "ok")
    {
        using var db = NewContext();
        var review = new Review { MovieId = movieId, UserId = userId, ReviewerName = "seed", Rating = rating, Comment = comment };
        db.Reviews.Add(review);
        db.SaveChanges();
        return review.Id;
    }

    private Review? Load(int reviewId)
    {
        using var db = NewContext();
        return db.Reviews.AsNoTracking().FirstOrDefault(r => r.Id == reviewId);
    }

    private int CountReviews(int movieId, string userId)
    {
        using var db = NewContext();
        return db.Reviews.Count(r => r.MovieId == movieId && r.UserId == userId);
    }

    // Simulates a competing request: just before our save, another request inserts the same review.
    private sealed class CompetingInsertInterceptor(Func<MovieReviewsContext> otherContext, int movieId, string userId)
        : SaveChangesInterceptor
    {
        private bool _done;

        public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
            DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
        {
            if (!_done)
            {
                _done = true;
                using var other = otherContext();
                other.Reviews.Add(new Review { MovieId = movieId, UserId = userId, ReviewerName = "rival", Rating = 1, Comment = "first" });
                other.SaveChanges();
            }
            return base.SavingChangesAsync(eventData, result, cancellationToken);
        }
    }

    // ---- CreateAsync ----

    [Fact]
    public async Task Create_ValidReview_ReturnsSuccessAndSavesIt()
    {
        var movieId = SeedMovie();
        var userId = SeedUser();

        var result = await NewService().CreateAsync(userId, "alice", new CreateReviewDto(movieId, 4, "Great"));

        Assert.Equal(ReviewOutcome.Success, result.Outcome);
        Assert.NotNull(result.Review);
        var saved = Load(result.Review!.Id);
        Assert.NotNull(saved);
        Assert.Equal(4, saved!.Rating);
        Assert.Equal("Great", saved.Comment);
        Assert.Equal(userId, saved.UserId);
        Assert.Equal("alice", saved.ReviewerName);
    }

    [Fact]
    public async Task Create_UnknownMovie_ReturnsNotFound()
    {
        var userId = SeedUser();

        var result = await NewService().CreateAsync(userId, "alice", new CreateReviewDto(999999, 4, "x"));

        Assert.Equal(ReviewOutcome.NotFound, result.Outcome);
        Assert.Null(result.Review);
    }

    [Fact]
    public async Task Create_SecondReviewOfSameMovieBySameUser_ReturnsConflict()
    {
        var movieId = SeedMovie();
        var userId = SeedUser();
        SeedReview(movieId, userId);

        var result = await NewService().CreateAsync(userId, "alice", new CreateReviewDto(movieId, 5, "Again"));

        Assert.Equal(ReviewOutcome.Conflict, result.Outcome);
        Assert.Equal(1, CountReviews(movieId, userId));
    }

    [Fact]
    public async Task Create_SameMovieByDifferentUsers_BothSucceed()
    {
        var movieId = SeedMovie();
        var alice = SeedUser("alice");
        var bob = SeedUser("bob");
        SeedReview(movieId, alice);

        var result = await NewService().CreateAsync(bob, "bob", new CreateReviewDto(movieId, 2, "Meh"));

        Assert.Equal(ReviewOutcome.Success, result.Outcome);
    }

    [Fact]
    public async Task Create_SameUserDifferentMovies_BothSucceed()
    {
        var movieA = SeedMovie("A");
        var movieB = SeedMovie("B");
        var userId = SeedUser();
        SeedReview(movieA, userId);

        var result = await NewService().CreateAsync(userId, "alice", new CreateReviewDto(movieB, 5, "Fine"));

        Assert.Equal(ReviewOutcome.Success, result.Outcome);
    }

    [Fact]
    public async Task Create_WhenCompetingRequestWinsTheRace_ReturnsConflictInsteadOfThrowing()
    {
        var movieId = SeedMovie();
        var userId = SeedUser();
        // The duplicate check passes (nothing exists yet), then a rival insert lands before our save.
        var rival = new CompetingInsertInterceptor(() => NewContext(), movieId, userId);

        var result = await NewService(rival).CreateAsync(userId, "alice", new CreateReviewDto(movieId, 5, "Second"));

        Assert.Equal(ReviewOutcome.Conflict, result.Outcome);
        Assert.Equal(1, CountReviews(movieId, userId));
    }

    // ---- UpdateAsync ----

    [Fact]
    public async Task Update_ByOwner_ReturnsSuccessAndChangesReview()
    {
        var movieId = SeedMovie();
        var owner = SeedUser();
        var reviewId = SeedReview(movieId, owner, rating: 2, comment: "Meh");

        var result = await NewService().UpdateAsync(reviewId, owner, new UpdateReviewDto(5, "Changed my mind"));

        Assert.Equal(ReviewOutcome.Success, result.Outcome);
        var saved = Load(reviewId)!;
        Assert.Equal(5, saved.Rating);
        Assert.Equal("Changed my mind", saved.Comment);
    }

    [Fact]
    public async Task Update_UnknownReview_ReturnsNotFound()
    {
        var result = await NewService().UpdateAsync(999999, SeedUser(), new UpdateReviewDto(5, "x"));

        Assert.Equal(ReviewOutcome.NotFound, result.Outcome);
    }

    [Fact]
    public async Task Update_ByAnotherUser_ReturnsForbiddenAndLeavesReviewUnchanged()
    {
        var movieId = SeedMovie();
        var owner = SeedUser("owner");
        var other = SeedUser("other");
        var reviewId = SeedReview(movieId, owner, rating: 2, comment: "Meh");

        var result = await NewService().UpdateAsync(reviewId, other, new UpdateReviewDto(1, "hacked"));

        Assert.Equal(ReviewOutcome.Forbidden, result.Outcome);
        var saved = Load(reviewId)!;
        Assert.Equal(2, saved.Rating);
        Assert.Equal("Meh", saved.Comment);
    }

    // ---- DeleteAsync ----

    [Fact]
    public async Task Delete_ByOwner_ReturnsSuccessAndRemovesReview()
    {
        var movieId = SeedMovie();
        var owner = SeedUser();
        var reviewId = SeedReview(movieId, owner);

        var result = await NewService().DeleteAsync(reviewId, owner);

        Assert.Equal(ReviewOutcome.Success, result.Outcome);
        Assert.Null(Load(reviewId));
    }

    [Fact]
    public async Task Delete_ByAdmin_ReturnsSuccessAndRemovesAnotherUsersReview()
    {
        var movieId = SeedMovie();
        var owner = SeedUser("owner");
        var admin = SeedUser("admin");
        var reviewId = SeedReview(movieId, owner);

        var result = await NewService().DeleteAsync(reviewId, admin, isAdmin: true);

        Assert.Equal(ReviewOutcome.Success, result.Outcome);
        Assert.Null(Load(reviewId));
    }

    [Fact]
    public async Task Delete_UnknownReview_ReturnsNotFound()
    {
        var result = await NewService().DeleteAsync(999999, SeedUser());

        Assert.Equal(ReviewOutcome.NotFound, result.Outcome);
    }

    [Fact]
    public async Task Delete_ByAnotherUser_ReturnsForbiddenAndKeepsReview()
    {
        var movieId = SeedMovie();
        var owner = SeedUser("owner");
        var other = SeedUser("other");
        var reviewId = SeedReview(movieId, owner);

        var result = await NewService().DeleteAsync(reviewId, other);

        Assert.Equal(ReviewOutcome.Forbidden, result.Outcome);
        Assert.NotNull(Load(reviewId));
    }
}
