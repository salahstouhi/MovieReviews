namespace MovieReviews.Tests;

public class DemoDataTests
{
    private static List<Movie> Movies() =>
        Enumerable.Range(1, 40).Select(i => new Movie { Id = i, Title = $"Movie {i}" }).ToList();

    [Fact]
    public void CreateReviews_SameSeed_ProducesSameReviews()
    {
        var first = DemoData.CreateReviews(Movies(), seed: 7);
        var second = DemoData.CreateReviews(Movies(), seed: 7);

        Assert.Equal(
            first.Select(r => (r.MovieId, r.ReviewerName, r.Rating, r.Comment)),
            second.Select(r => (r.MovieId, r.ReviewerName, r.Rating, r.Comment)));
    }

    [Fact]
    public void CreateReviews_ProducesValidReviewsWithNoOwner()
    {
        var reviews = DemoData.CreateReviews(Movies());

        Assert.NotEmpty(reviews);
        Assert.All(reviews, r =>
        {
            Assert.InRange(r.Rating, 1, 5);
            Assert.False(string.IsNullOrWhiteSpace(r.Comment));
            Assert.True(r.Comment.Length <= 1000);
            Assert.False(string.IsNullOrWhiteSpace(r.ReviewerName));
            Assert.Null(r.UserId);
        });
    }

    [Fact]
    public void CreateReviews_NeverGivesOneMovieTwoReviewsFromTheSameName()
    {
        var reviews = DemoData.CreateReviews(Movies());

        foreach (var group in reviews.GroupBy(r => r.MovieId))
            Assert.Equal(group.Count(), group.Select(r => r.ReviewerName).Distinct().Count());
    }

    [Fact]
    public void CreateReviews_AtMostThreePerMovie_AndSomeMoviesAreReviewed()
    {
        var reviews = DemoData.CreateReviews(Movies());

        Assert.All(reviews.GroupBy(r => r.MovieId), g => Assert.InRange(g.Count(), 1, 3));
        Assert.True(reviews.Select(r => r.MovieId).Distinct().Count() > 10);
    }
}
