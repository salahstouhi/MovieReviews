using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;

namespace MovieReviews.Tests;

public class ApiTests : IClassFixture<MovieReviewsFactory>
{
    private const string Password = "Passw0rd!";
    private readonly MovieReviewsFactory _factory;

    public ApiTests(MovieReviewsFactory factory) => _factory = factory;

    // ---- helpers ----

    private async Task<(HttpClient Client, AuthResponseDto Auth)> NewUserAsync()
    {
        var client = _factory.CreateClient();
        var name = "user" + Guid.NewGuid().ToString("N")[..8];
        var response = await client.PostAsJsonAsync("/users/register",
            new RegisterUserDto(name, $"{name}@test.com", Password));
        response.EnsureSuccessStatusCode();

        var auth = (await response.Content.ReadFromJsonAsync<AuthResponseDto>())!;
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth.Token);
        return (client, auth);
    }

    private async Task<int> FirstMovieIdAsync()
    {
        var movies = await _factory.CreateClient().GetFromJsonAsync<List<MovieDto>>("/movies");
        return movies!.First().Id;
    }

    private static async Task<ReviewDto> CreateReviewAsync(HttpClient client, int movieId, int rating = 4, string comment = "Great")
    {
        var response = await client.PostAsJsonAsync("/reviews", new CreateReviewDto(movieId, rating, comment));
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<ReviewDto>())!;
    }

    // ---- auth ----

    [Fact]
    public async Task Register_ReturnsToken()
    {
        var (_, auth) = await NewUserAsync();
        Assert.False(string.IsNullOrWhiteSpace(auth.Token));
    }

    [Theory]
    [InlineData("abc")]
    [InlineData("abc@")]
    [InlineData("@test.com")]
    [InlineData("a b@test.com")]
    public async Task Register_WithInvalidEmail_Returns400(string email)
    {
        var name = "user" + Guid.NewGuid().ToString("N")[..8];
        var response = await _factory.CreateClient().PostAsJsonAsync("/users/register",
            new RegisterUserDto(name, email, Password));
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Login_WithWrongPassword_Returns401()
    {
        var (_, auth) = await NewUserAsync();
        var response = await _factory.CreateClient().PostAsJsonAsync("/users/login",
            new LoginUserDto(auth.Email, "WrongPassw0rd!"));
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Login_WithCorrectPassword_ReturnsToken()
    {
        var (_, auth) = await NewUserAsync();
        var response = await _factory.CreateClient().PostAsJsonAsync("/users/login",
            new LoginUserDto(auth.Email, Password));
        response.EnsureSuccessStatusCode();
        var body = await response.Content.ReadFromJsonAsync<AuthResponseDto>();
        Assert.False(string.IsNullOrWhiteSpace(body!.Token));
    }

    // ---- reviews ----

    [Fact]
    public async Task CreateReview_WithoutToken_Returns401()
    {
        var movieId = await FirstMovieIdAsync();
        var response = await _factory.CreateClient().PostAsJsonAsync("/reviews",
            new CreateReviewDto(movieId, 5, "Nice"));
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task CreateReview_AppearsInMovieDetails()
    {
        var (client, auth) = await NewUserAsync();
        var movieId = await FirstMovieIdAsync();

        var created = await CreateReviewAsync(client, movieId, 5, "Loved it");

        var movie = await client.GetFromJsonAsync<MovieDetailsDto>($"/movies/{movieId}");
        var review = Assert.Single(movie!.Reviews, r => r.Id == created.Id);
        Assert.Equal(auth.UserId, review.UserId);
        Assert.Equal(5, review.Rating);
    }

    [Fact]
    public async Task CreateReview_ForUnknownMovie_Returns404()
    {
        var (client, _) = await NewUserAsync();
        var response = await client.PostAsJsonAsync("/reviews", new CreateReviewDto(999999, 3, "?"));
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(6)]
    [InlineData(-1)]
    public async Task CreateReview_WithRatingOutOfRange_Returns400(int rating)
    {
        var (client, _) = await NewUserAsync();
        var movieId = await FirstMovieIdAsync();
        var response = await client.PostAsJsonAsync("/reviews", new CreateReviewDto(movieId, rating, "x"));
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task CreateReview_WithTooLongComment_Returns400()
    {
        var (client, _) = await NewUserAsync();
        var movieId = await FirstMovieIdAsync();
        var response = await client.PostAsJsonAsync("/reviews",
            new CreateReviewDto(movieId, 3, new string('a', 1001)));
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task CreateReview_TwiceForSameMovie_Returns409()
    {
        var (client, _) = await NewUserAsync();
        var movieId = await FirstMovieIdAsync();
        await CreateReviewAsync(client, movieId);

        var second = await client.PostAsJsonAsync("/reviews", new CreateReviewDto(movieId, 1, "Again"));

        Assert.Equal(HttpStatusCode.Conflict, second.StatusCode);
        var mine = await client.GetFromJsonAsync<List<MyReviewDto>>("/reviews/mine");
        Assert.Single(mine!);
    }

    [Fact]
    public async Task CreateReview_SameMovieByDifferentUsers_IsAllowed()
    {
        var (alice, _) = await NewUserAsync();
        var (bob, _) = await NewUserAsync();
        var movieId = await FirstMovieIdAsync();

        await CreateReviewAsync(alice, movieId);
        await CreateReviewAsync(bob, movieId);
    }

    [Fact]
    public async Task CreateReview_AfterDeletingOwnReview_IsAllowedAgain()
    {
        var (client, _) = await NewUserAsync();
        var movieId = await FirstMovieIdAsync();
        var first = await CreateReviewAsync(client, movieId);
        await client.DeleteAsync($"/reviews/{first.Id}");

        await CreateReviewAsync(client, movieId);
    }

    [Fact]
    public async Task GetReview_Unknown_Returns404()
    {
        var response = await _factory.CreateClient().GetAsync("/reviews/999999");
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task GetReviews_FilteredByMovie_ReturnsOnlyThatMovie()
    {
        var (client, _) = await NewUserAsync();
        var movies = await client.GetFromJsonAsync<List<MovieDto>>("/movies");
        var movieA = movies![0].Id;
        var movieB = movies[1].Id;
        await CreateReviewAsync(client, movieA);
        await CreateReviewAsync(client, movieB);

        var reviews = await client.GetFromJsonAsync<List<ReviewDto>>($"/reviews?movieId={movieA}");

        Assert.NotEmpty(reviews!);
        Assert.All(reviews!, r => Assert.Equal(movieA, r.MovieId));
    }

    [Fact]
    public async Task GetMine_ReturnsOnlyMyReviews()
    {
        var (alice, _) = await NewUserAsync();
        var (bob, _) = await NewUserAsync();
        var movieId = await FirstMovieIdAsync();
        var aliceReview = await CreateReviewAsync(alice, movieId);
        await CreateReviewAsync(bob, movieId);

        var mine = await alice.GetFromJsonAsync<List<MyReviewDto>>("/reviews/mine");

        var only = Assert.Single(mine!);
        Assert.Equal(aliceReview.Id, only.Id);
    }

    // ---- ownership ----

    [Fact]
    public async Task UpdateReview_ByOwner_Returns204AndPersists()
    {
        var (client, _) = await NewUserAsync();
        var review = await CreateReviewAsync(client, await FirstMovieIdAsync(), 2, "Meh");

        var response = await client.PutAsJsonAsync($"/reviews/{review.Id}", new UpdateReviewDto(5, "Changed my mind"));

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        var updated = await client.GetFromJsonAsync<ReviewDto>($"/reviews/{review.Id}");
        Assert.Equal(5, updated!.Rating);
        Assert.Equal("Changed my mind", updated.Comment);
    }

    [Fact]
    public async Task UpdateReview_ByAnotherUser_Returns403()
    {
        var (owner, _) = await NewUserAsync();
        var (other, _) = await NewUserAsync();
        var review = await CreateReviewAsync(owner, await FirstMovieIdAsync());

        var response = await other.PutAsJsonAsync($"/reviews/{review.Id}", new UpdateReviewDto(1, "hacked"));

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task DeleteReview_ByAnotherUser_Returns403_AndReviewSurvives()
    {
        var (owner, _) = await NewUserAsync();
        var (other, _) = await NewUserAsync();
        var review = await CreateReviewAsync(owner, await FirstMovieIdAsync());

        var response = await other.DeleteAsync($"/reviews/{review.Id}");

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        var still = await owner.GetAsync($"/reviews/{review.Id}");
        Assert.Equal(HttpStatusCode.OK, still.StatusCode);
    }

    [Fact]
    public async Task DeleteReview_ByOwner_Returns204_ThenNotFound()
    {
        var (client, _) = await NewUserAsync();
        var review = await CreateReviewAsync(client, await FirstMovieIdAsync());

        var response = await client.DeleteAsync($"/reviews/{review.Id}");

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"/reviews/{review.Id}")).StatusCode);
    }
}
