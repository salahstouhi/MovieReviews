using System.Security.Claims;
using Microsoft.EntityFrameworkCore;

public static class ReviewsEndpoints
{
    private const string GetReviewEndpointName = "GetReview";

    public static void MapReviewsEndpoints(this WebApplication app)
    {
        var group = app.MapGroup("/reviews").WithTags("Reviews");

        MapGetReviews(group);
        MapGetMyReviews(group);
        MapGetReviewById(group);
        MapAddReview(group);
        MapUpdateReview(group);
        MapDeleteReview(group);
    }

    private static ReviewDto ToDto(Review r) =>
        new(r.Id, r.MovieId, r.ReviewerName, r.Rating, r.Comment, r.UserId);

    // GET /reviews or GET /reviews?movieId=5
    private static void MapGetReviews(RouteGroupBuilder group)
    {
        group.MapGet("/", async (int? movieId, MovieReviewsContext dbContext) =>
        {
            var query = dbContext.Reviews.AsQueryable();
            if (movieId is not null)
            {
                query = query.Where(r => r.MovieId == movieId);
            }

            return await query
                .Select(r => new ReviewDto(r.Id, r.MovieId, r.ReviewerName, r.Rating, r.Comment, r.UserId))
                .AsNoTracking()
                .ToListAsync();
        });
    }

    // GET /reviews/mine  (reviews written by the logged-in user)
    private static void MapGetMyReviews(RouteGroupBuilder group)
    {
        group.MapGet("/mine", async (ClaimsPrincipal user, MovieReviewsContext dbContext) =>
        {
            var userId = user.FindFirstValue(ClaimTypes.NameIdentifier);

            return await dbContext.Reviews
                .Where(r => r.UserId == userId)
                .OrderByDescending(r => r.Id)
                .Select(r => new MyReviewDto(r.Id, r.MovieId, r.Movie!.Title, r.Rating, r.Comment))
                .AsNoTracking()
                .ToListAsync();
        }).RequireAuthorization();
    }

    private static void MapGetReviewById(RouteGroupBuilder group)
    {
        group.MapGet("/{id:int}", async (int id, MovieReviewsContext dbContext) =>
        {
            var review = await dbContext.Reviews.FindAsync(id);
            return review is null ? Results.NotFound() : Results.Ok(ToDto(review));
        }).WithName(GetReviewEndpointName);
    }

    // POST /reviews  (the reviewer is the logged-in user)
    private static void MapAddReview(RouteGroupBuilder group)
    {
        group.MapPost("/", async (CreateReviewDto dto, ClaimsPrincipal user, IReviewService reviews) =>
        {
            var userId = user.FindFirstValue(ClaimTypes.NameIdentifier);
            var userName = user.FindFirstValue(ClaimTypes.Name) ?? "Anonymous";

            var result = await reviews.CreateAsync(userId, userName, dto);
            return result.Outcome switch
            {
                ReviewOutcome.NotFound => Results.NotFound($"Movie {dto.MovieId} does not exist."),
                ReviewOutcome.Conflict => Results.Conflict("You have already reviewed this movie. Edit your existing review instead."),
                _ => Results.CreatedAtRoute(GetReviewEndpointName, new { id = result.Review!.Id }, result.Review)
            };
        }).RequireAuthorization();
    }

    // PUT /reviews/{id}  (owner only; the movie itself cannot be changed)
    private static void MapUpdateReview(RouteGroupBuilder group)
    {
        group.MapPut("/{id:int}", async (int id, UpdateReviewDto dto, ClaimsPrincipal user, IReviewService reviews) =>
        {
            var result = await reviews.UpdateAsync(id, user.FindFirstValue(ClaimTypes.NameIdentifier), dto);
            return ToHttp(result);
        }).RequireAuthorization();
    }

    // DELETE /reviews/{id}  (owner or admin)
    private static void MapDeleteReview(RouteGroupBuilder group)
    {
        group.MapDelete("/{id:int}", async (int id, ClaimsPrincipal user, IReviewService reviews) =>
        {
            var result = await reviews.DeleteAsync(id, user.FindFirstValue(ClaimTypes.NameIdentifier), user.IsInRole("Admin"));
            return ToHttp(result);
        }).RequireAuthorization();
    }

    private static IResult ToHttp(ReviewResult result) => result.Outcome switch
    {
        ReviewOutcome.NotFound => Results.NotFound(),
        ReviewOutcome.Forbidden => Results.Forbid(),
        _ => Results.NoContent()
    };
}
