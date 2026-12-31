using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;

namespace MovieReviews.Tests;

// Own fixture instance = own fresh database, so the rankings below are fully predictable.
public class TopMoviesTests : IClassFixture<MovieReviewsFactory>
{
    private const string Password = "Passw0rd!";
    private readonly MovieReviewsFactory _factory;

    public TopMoviesTests(MovieReviewsFactory factory) => _factory = factory;

    private async Task<HttpClient> NewUserAsync()
    {
        var client = _factory.CreateClient();
        var name = "user" + Guid.NewGuid().ToString("N")[..8];
        var response = await client.PostAsJsonAsync("/users/register",
            new RegisterUserDto(name, $"{name}@test.com", Password));
        response.EnsureSuccessStatusCode();
        var auth = (await response.Content.ReadFromJsonAsync<AuthResponseDto>())!;
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth.Token);
        return client;
    }

    private async Task ReviewAsync(HttpClient client, int movieId, int rating)
    {
        var response = await client.PostAsJsonAsync("/reviews", new CreateReviewDto(movieId, rating, "ok"));
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    }

    private async Task<List<MovieDto>> MoviesAsync() =>
        (await _factory.CreateClient().GetFromJsonAsync<List<MovieDto>>("/movies"))!;

    private async Task<List<TopMovieDto>> TopAsync(string query = "") =>
        (await _factory.CreateClient().GetFromJsonAsync<List<TopMovieDto>>("/movies/top" + query))!;

    // The database is shared by every test in this class, so each test seeds its own movies
    // (picked by offset) and only asserts about those movies.
    // movie A: 5,4 -> 4.5 (2 reviews) | movie B: 5 -> 5.0 (1 review) | movie C: 3,3,3 -> 3.0 (3 reviews)
    private async Task<(int A, int B, int C)> SeedScenarioAsync(int offset)
    {
        var movies = await MoviesAsync();
        var (a, b, c) = (movies[offset].Id, movies[offset + 1].Id, movies[offset + 2].Id);
        var u1 = await NewUserAsync();
        var u2 = await NewUserAsync();
        var u3 = await NewUserAsync();

        await ReviewAsync(u1, a, 5);
        await ReviewAsync(u2, a, 4);
        await ReviewAsync(u1, b, 5);
        await ReviewAsync(u1, c, 3);
        await ReviewAsync(u2, c, 3);
        await ReviewAsync(u3, c, 3);
        return (a, b, c);
    }

    [Fact]
    public async Task Top_RanksByAverage_WithCorrectAveragesAndCounts()
    {
        var (a, b, c) = await SeedScenarioAsync(offset: 0);

        var top = (await TopAsync("?limit=50")).Where(t => t.Id == a || t.Id == b || t.Id == c).ToList();

        Assert.Equal([b, a, c], top.Select(t => t.Id).ToArray());
        Assert.Equal((5.0, 1), (top[0].AverageRating, top[0].ReviewCount));
        Assert.Equal((4.5, 2), (top[1].AverageRating, top[1].ReviewCount));
        Assert.Equal((3.0, 3), (top[2].AverageRating, top[2].ReviewCount));
    }

    [Fact]
    public async Task Top_ExcludesMoviesWithNoReviews()
    {
        await SeedScenarioAsync(offset: 3);

        var top = await TopAsync("?limit=50");
        var total = (await MoviesAsync()).Count;

        Assert.True(top.Count < total);
        Assert.All(top, t => Assert.True(t.ReviewCount >= 1));
    }

    [Fact]
    public async Task Top_MinReviews_FiltersOutThinlyReviewedMovies()
    {
        var (a, b, c) = await SeedScenarioAsync(offset: 6);

        var top = (await TopAsync("?minReviews=2&limit=50")).Select(t => t.Id).ToList();

        Assert.Contains(a, top);
        Assert.Contains(c, top);
        Assert.DoesNotContain(b, top);
    }

    [Fact]
    public async Task Top_Limit_ReturnsAtMostThatMany()
    {
        await SeedScenarioAsync(offset: 9);

        var top = await TopAsync("?limit=1");

        Assert.Single(top);
        Assert.Equal(5.0, top[0].AverageRating);
    }

    [Theory]
    [InlineData("?limit=0")]
    [InlineData("?limit=-5")]
    [InlineData("?limit=1000")]
    [InlineData("?minReviews=0")]
    [InlineData("?minReviews=-3")]
    public async Task Top_OutOfRangeParameters_AreClampedNotRejected(string query)
    {
        await SeedScenarioAsync(offset: 12);

        var response = await _factory.CreateClient().GetAsync("/movies/top" + query);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task Top_TiesOnAverage_BrokenByReviewCount()
    {
        var movies = await MoviesAsync();
        var (x, y) = (movies[15].Id, movies[16].Id);
        var u1 = await NewUserAsync();
        var u2 = await NewUserAsync();
        await ReviewAsync(u1, x, 4);
        await ReviewAsync(u1, y, 4);
        await ReviewAsync(u2, y, 4);

        var top = (await TopAsync("?limit=50")).Where(t => t.Id == x || t.Id == y).Select(t => t.Id).ToArray();

        Assert.Equal([y, x], top);
    }
}
