using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;

namespace MovieReviews.Tests;

public class AdminMovieTests : IClassFixture<MovieReviewsFactory>
{
    private const string Password = "Passw0rd!";
    private readonly MovieReviewsFactory _factory;

    public AdminMovieTests(MovieReviewsFactory factory) => _factory = factory;

    // ---- helpers ----

    private static string UniqueTitle() => "Movie " + Guid.NewGuid().ToString("N")[..10];

    private HttpClient AnonymousClient() => _factory.CreateClient();

    private async Task<HttpClient> AdminClientAsync()
    {
        var client = _factory.CreateClient();
        var response = await client.PostAsJsonAsync("/users/login",
            new LoginUserDto(MovieReviewsFactory.AdminEmail, MovieReviewsFactory.AdminPassword));
        response.EnsureSuccessStatusCode();
        var auth = (await response.Content.ReadFromJsonAsync<AuthResponseDto>())!;
        Assert.Contains("Admin", auth.Roles);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth.Token);
        return client;
    }

    private async Task<HttpClient> UserClientAsync()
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

    private static async Task<MovieDto> CreateMovieAsync(HttpClient admin, string? title = null)
    {
        var response = await admin.PostAsJsonAsync("/movies", new CreateMovieDto(title ?? UniqueTitle()));
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<MovieDto>())!;
    }

    // ---- create ----

    [Fact]
    public async Task CreateMovie_Anonymous_Returns401()
    {
        var response = await AnonymousClient().PostAsJsonAsync("/movies", new CreateMovieDto(UniqueTitle()));
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task CreateMovie_AsNormalUser_Returns403()
    {
        var response = await (await UserClientAsync()).PostAsJsonAsync("/movies", new CreateMovieDto(UniqueTitle()));
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task CreateMovie_AsAdmin_Returns201AndMovieIsReadable()
    {
        var admin = await AdminClientAsync();
        var title = UniqueTitle();

        var response = await admin.PostAsJsonAsync("/movies", new CreateMovieDto(title));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var movie = (await response.Content.ReadFromJsonAsync<MovieDto>())!;
        Assert.Equal(title, movie.Title);
        Assert.Equal($"/movies/{movie.Id}", response.Headers.Location!.OriginalString);
        Assert.Equal(HttpStatusCode.OK, (await AnonymousClient().GetAsync($"/movies/{movie.Id}")).StatusCode);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task CreateMovie_WithBlankTitle_Returns400(string title)
    {
        var response = await (await AdminClientAsync()).PostAsJsonAsync("/movies", new CreateMovieDto(title));
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task CreateMovie_WithTooLongTitle_Returns400()
    {
        var response = await (await AdminClientAsync()).PostAsJsonAsync("/movies", new CreateMovieDto(new string('x', 201)));
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task CreateMovie_TrimsTitle()
    {
        var admin = await AdminClientAsync();
        var title = UniqueTitle();

        var movie = await CreateMovieAsync(admin, $"  {title}  ");

        Assert.Equal(title, movie.Title);
    }

    [Fact]
    public async Task CreateMovie_DuplicateTitle_Returns409_IgnoringCase()
    {
        var admin = await AdminClientAsync();
        var title = UniqueTitle();
        await CreateMovieAsync(admin, title);

        var same = await admin.PostAsJsonAsync("/movies", new CreateMovieDto(title));
        var differentCase = await admin.PostAsJsonAsync("/movies", new CreateMovieDto(title.ToUpperInvariant()));

        Assert.Equal(HttpStatusCode.Conflict, same.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, differentCase.StatusCode);
    }

    // ---- update ----

    [Fact]
    public async Task UpdateMovie_Anonymous_Returns401()
    {
        var response = await AnonymousClient().PutAsJsonAsync("/movies/1", new CreateMovieDto(UniqueTitle()));
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task UpdateMovie_AsNormalUser_Returns403()
    {
        var response = await (await UserClientAsync()).PutAsJsonAsync("/movies/1", new CreateMovieDto(UniqueTitle()));
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task UpdateMovie_AsAdmin_Returns204AndRenames()
    {
        var admin = await AdminClientAsync();
        var movie = await CreateMovieAsync(admin);
        var newTitle = UniqueTitle();

        var response = await admin.PutAsJsonAsync($"/movies/{movie.Id}", new CreateMovieDto(newTitle));

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        var loaded = await AnonymousClient().GetFromJsonAsync<MovieDetailsDto>($"/movies/{movie.Id}");
        Assert.Equal(newTitle, loaded!.Title);
    }

    [Fact]
    public async Task UpdateMovie_UnknownId_Returns404()
    {
        var response = await (await AdminClientAsync()).PutAsJsonAsync("/movies/999999", new CreateMovieDto(UniqueTitle()));
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task UpdateMovie_ToAnotherMoviesTitle_Returns409()
    {
        var admin = await AdminClientAsync();
        var first = await CreateMovieAsync(admin);
        var second = await CreateMovieAsync(admin);

        var response = await admin.PutAsJsonAsync($"/movies/{second.Id}", new CreateMovieDto(first.Title.ToLowerInvariant()));

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    [Fact]
    public async Task UpdateMovie_KeepingItsOwnTitle_Returns204()
    {
        var admin = await AdminClientAsync();
        var movie = await CreateMovieAsync(admin);

        var response = await admin.PutAsJsonAsync($"/movies/{movie.Id}", new CreateMovieDto(movie.Title));

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
    }

    // ---- delete ----

    [Fact]
    public async Task DeleteMovie_Anonymous_Returns401()
    {
        var response = await AnonymousClient().DeleteAsync("/movies/1");
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task DeleteMovie_AsNormalUser_Returns403()
    {
        var response = await (await UserClientAsync()).DeleteAsync("/movies/1");
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task DeleteMovie_UnknownId_Returns404()
    {
        var response = await (await AdminClientAsync()).DeleteAsync("/movies/999999");
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task DeleteMovie_AsAdmin_Returns204AndRemovesItsReviews()
    {
        var admin = await AdminClientAsync();
        var user = await UserClientAsync();
        var movie = await CreateMovieAsync(admin);
        var reviewResponse = await user.PostAsJsonAsync("/reviews", new CreateReviewDto(movie.Id, 4, "Good"));
        Assert.Equal(HttpStatusCode.Created, reviewResponse.StatusCode);
        var review = (await reviewResponse.Content.ReadFromJsonAsync<ReviewDto>())!;

        var response = await admin.DeleteAsync($"/movies/{movie.Id}");

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await AnonymousClient().GetAsync($"/movies/{movie.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await AnonymousClient().GetAsync($"/reviews/{review.Id}")).StatusCode);
    }

    // ---- review delete: owner or admin ----

    [Fact]
    public async Task DeleteReview_ByAdmin_Returns204ForAnotherUsersReview()
    {
        var admin = await AdminClientAsync();
        var owner = await UserClientAsync();
        var movie = await CreateMovieAsync(admin);
        var review = (await (await owner.PostAsJsonAsync("/reviews", new CreateReviewDto(movie.Id, 3, "Ok")))
            .Content.ReadFromJsonAsync<ReviewDto>())!;

        var response = await admin.DeleteAsync($"/reviews/{review.Id}");

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await AnonymousClient().GetAsync($"/reviews/{review.Id}")).StatusCode);
    }

    [Fact]
    public async Task DeleteReview_ByOtherNormalUser_Returns403()
    {
        var admin = await AdminClientAsync();
        var owner = await UserClientAsync();
        var other = await UserClientAsync();
        var movie = await CreateMovieAsync(admin);
        var review = (await (await owner.PostAsJsonAsync("/reviews", new CreateReviewDto(movie.Id, 3, "Ok")))
            .Content.ReadFromJsonAsync<ReviewDto>())!;

        var response = await other.DeleteAsync($"/reviews/{review.Id}");

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }
}
