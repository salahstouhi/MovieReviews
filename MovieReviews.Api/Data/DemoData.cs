// Generates believable demo reviews for a fresh development database.
// The reviews have no owner (UserId is null), so they appear on the movie pages but nobody can edit or delete them.
public static class DemoData
{
    private static readonly string[] Reviewers =
    [
        "Maya", "Omar", "Lina", "Karim", "Nour", "Ziad", "Sara", "Hadi",
        "Rana", "Tarek", "Dana", "Elie", "Yara", "Fadi", "Layla", "Sami"
    ];

    private static readonly string[] Great =
    [
        "A masterpiece. I would happily watch it again tomorrow.",
        "Brilliant from start to finish, the performances really carry it.",
        "Everything works here: the story, the pacing and the ending.",
        "One of my all-time favourites. Highly recommended."
    ];

    private static readonly string[] Good =
    [
        "Really enjoyable, with a few slow moments in the middle.",
        "Strong film with great scenes. Worth your time.",
        "Better than I expected, and the cast is excellent.",
        "Solid and memorable, though not quite perfect."
    ];

    private static readonly string[] Average =
    [
        "It has its moments, but it did not fully win me over.",
        "Decent, but it felt longer than it needed to be.",
        "Good ideas, uneven execution."
    ];

    private static readonly string[] Poor =
    [
        "I wanted to like it more, but it never really clicked for me.",
        "Overrated in my opinion. The hype did not match what I saw."
    ];

    // The same seed always produces the same reviews, so every fresh database looks identical.
    public static List<Review> CreateReviews(IEnumerable<Movie> movies, int seed = 42)
    {
        var random = new Random(seed);
        var reviews = new List<Review>();

        foreach (var movie in movies)
        {
            var count = random.Next(0, 4); // 0 to 3 reviews per movie
            var names = Reviewers.OrderBy(_ => random.Next()).Take(count);

            foreach (var name in names)
            {
                var rating = PickRating(random);
                reviews.Add(new Review
                {
                    MovieId = movie.Id,
                    UserId = null,
                    ReviewerName = name,
                    Rating = rating,
                    Comment = PickComment(random, rating)
                });
            }
        }

        return reviews;
    }

    // Skewed towards the high end, like real ratings of well-known films.
    private static int PickRating(Random random) => random.Next(100) switch
    {
        < 8 => 2,
        < 20 => 3,
        < 55 => 4,
        _ => 5
    };

    private static string PickComment(Random random, int rating)
    {
        var pool = rating switch { 5 => Great, 4 => Good, 3 => Average, _ => Poor };
        return pool[random.Next(pool.Length)];
    }
}
