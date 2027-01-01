using Microsoft.EntityFrameworkCore;

public class ReviewService(MovieReviewsContext db) : IReviewService
{
    public async Task<ReviewResult> CreateAsync(string? userId, string userName, CreateReviewDto dto)
    {
        if (!await db.Movies.AnyAsync(m => m.Id == dto.MovieId))
            return ReviewResult.NotFound();

        if (await db.Reviews.AnyAsync(r => r.MovieId == dto.MovieId && r.UserId == userId))
            return ReviewResult.Conflict();

        var review = new Review
        {
            MovieId = dto.MovieId,
            UserId = userId,
            ReviewerName = userName,
            Rating = dto.Rating,
            Comment = dto.Comment
        };

        db.Reviews.Add(review);
        try
        {
            await db.SaveChangesAsync();
        }
        catch (DbUpdateException)
        {
            // Two simultaneous requests can both pass the check above; the unique index stops the second one.
            return ReviewResult.Conflict();
        }

        return ReviewResult.Ok(ToDto(review));
    }

    public async Task<ReviewResult> UpdateAsync(int reviewId, string? userId, UpdateReviewDto dto)
    {
        var review = await db.Reviews.FindAsync(reviewId);
        if (review is null)
            return ReviewResult.NotFound();

        if (review.UserId != userId)
            return ReviewResult.Forbidden();

        review.Rating = dto.Rating;
        review.Comment = dto.Comment;
        await db.SaveChangesAsync();

        return ReviewResult.Done();
    }

    public async Task<ReviewResult> DeleteAsync(int reviewId, string? userId, bool isAdmin = false)
    {
        var review = await db.Reviews.FindAsync(reviewId);
        if (review is null)
            return ReviewResult.NotFound();

        // The owner or an admin may delete a review.
        if (!isAdmin && review.UserId != userId)
            return ReviewResult.Forbidden();

        db.Reviews.Remove(review);
        await db.SaveChangesAsync();

        return ReviewResult.Done();
    }

    private static ReviewDto ToDto(Review r) =>
        new(r.Id, r.MovieId, r.ReviewerName, r.Rating, r.Comment, r.UserId);
}