using Microsoft.EntityFrameworkCore;

public static class MoviesEndpoints
{
    public static void MapMoviesEndpoints(this WebApplication app)
    {
        var group = app.MapGroup("/movies").WithTags("Movies");

        MapGetMovies(group);
        MapGetMovieById(group);
    }

    private static void MapGetMovies(RouteGroupBuilder group)
    {
        group.MapGet("/", async (MovieReviewsContext dbContext) =>
            await dbContext.Movies
                .Select(m => new MovieDto(m.Id, m.Title))
                .AsNoTracking()
                .ToListAsync());
    }

    private static void MapGetMovieById(RouteGroupBuilder group)
    {
        group.MapGet("/{id:int}", async (int id, MovieReviewsContext dbContext) =>
        {
            var movie = await dbContext.Movies
                .Where(m => m.Id == id)
                .Select(m => new MovieDetailsDto(
                    m.Id,
                    m.Title,
                    m.Reviews
                        .Select(r => new ReviewDto(r.Id, r.MovieId, r.ReviewerName, r.Rating, r.Comment, r.UserId))
                        .ToList()))
                .AsNoTracking()
                .FirstOrDefaultAsync();

            return movie is null ? Results.NotFound() : Results.Ok(movie);
        });
    }
}
