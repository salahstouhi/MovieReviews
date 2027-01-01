using Microsoft.EntityFrameworkCore;

public static class MoviesEndpoints
{
    public static void MapMoviesEndpoints(this WebApplication app)
    {
        var group = app.MapGroup("/movies").WithTags("Movies");

        MapGetMovies(group);
        MapGetTopMovies(group);
        MapGetMovieById(group);
        MapCreateMovie(group);
        MapUpdateMovie(group);
        MapDeleteMovie(group);
    }

    private static void MapGetMovies(RouteGroupBuilder group)
    {
        group.MapGet("/", async (MovieReviewsContext dbContext) =>
            await dbContext.Movies
                .Select(m => new MovieDto(m.Id, m.Title))
                .AsNoTracking()
                .ToListAsync());
    }

    // Top-rated movies: average rating and review count per movie, computed in SQL.
    // minReviews keeps a single 5-star review from outranking a movie with many good ones.
    private static void MapGetTopMovies(RouteGroupBuilder group)
    {
        group.MapGet("/top", async (MovieReviewsContext dbContext, int limit = 10, int minReviews = 1) =>
        {
            limit = Math.Clamp(limit, 1, 50);
            minReviews = Math.Max(minReviews, 1);

            var top = await dbContext.Movies
                .Where(m => m.Reviews.Count >= minReviews)
                .Select(m => new
                {
                    m.Id,
                    m.Title,
                    Average = m.Reviews.Average(r => r.Rating),
                    Count = m.Reviews.Count
                })
                .OrderByDescending(x => x.Average)
                .ThenByDescending(x => x.Count)
                .ThenBy(x => x.Title)
                .Take(limit)
                .AsNoTracking()
                .ToListAsync();

            return top.Select(x => new TopMovieDto(x.Id, x.Title, Math.Round(x.Average, 2), x.Count));
        });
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

    private static void MapCreateMovie(RouteGroupBuilder group)
    {
        group.MapPost("/", async (CreateMovieDto movieDto, MovieReviewsContext dbContext) =>
        {
            var title = movieDto.Title.Trim();
            if (title.Length == 0)
            {
                return Results.BadRequest("Title cannot be blank.");
            }

            if (await TitleTakenAsync(dbContext, title, exceptId: null))
            {
                return DuplicateTitle(title);
            }

            var movie = new Movie { Title = title };
            dbContext.Movies.Add(movie);

            try
            {
                await dbContext.SaveChangesAsync();
            }
            catch (DbUpdateException)
            {
                // Lost a race with another request that inserted the same title.
                return DuplicateTitle(title);
            }

            return Results.Created($"/movies/{movie.Id}", new MovieDto(movie.Id, movie.Title));
        }).RequireAuthorization("AdminOnly");
    }

    private static void MapUpdateMovie(RouteGroupBuilder group)
    {
        group.MapPut("/{id:int}", async (int id, CreateMovieDto movieDto, MovieReviewsContext dbContext) =>
        {
            var title = movieDto.Title.Trim();
            if (title.Length == 0)
            {
                return Results.BadRequest("Title cannot be blank.");
            }

            var movie = await dbContext.Movies.FindAsync(id);
            if (movie is null)
            {
                return Results.NotFound();
            }

            if (await TitleTakenAsync(dbContext, title, exceptId: id))
            {
                return DuplicateTitle(title);
            }

            movie.Title = title;

            try
            {
                await dbContext.SaveChangesAsync();
            }
            catch (DbUpdateException)
            {
                return DuplicateTitle(title);
            }

            return Results.NoContent();
        }).RequireAuthorization("AdminOnly");
    }

    private static void MapDeleteMovie(RouteGroupBuilder group)
    {
        group.MapDelete("/{id:int}", async (int id, MovieReviewsContext dbContext) =>
        {
            var movie = await dbContext.Movies.FindAsync(id);
            if (movie is null)
            {
                return Results.NotFound();
            }

            dbContext.Movies.Remove(movie);
            await dbContext.SaveChangesAsync();
            return Results.NoContent();
        }).RequireAuthorization("AdminOnly");
    }

    private static Task<bool> TitleTakenAsync(MovieReviewsContext dbContext, string title, int? exceptId) =>
        dbContext.Movies.AnyAsync(m => m.Title == title && m.Id != exceptId);

    private static IResult DuplicateTitle(string title) =>
        Results.Conflict($"A movie with the title '{title}' already exists.");
}
