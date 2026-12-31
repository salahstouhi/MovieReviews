public record ReviewResult(ReviewOutcome Outcome, ReviewDto? Review = null)
{
    public static ReviewResult Ok(ReviewDto review) => new(ReviewOutcome.Success, review);
    public static ReviewResult Done() => new(ReviewOutcome.Success);
    public static ReviewResult NotFound() => new(ReviewOutcome.NotFound);
    public static ReviewResult Forbidden() => new(ReviewOutcome.Forbidden);
    public static ReviewResult Conflict() => new(ReviewOutcome.Conflict);
}

public enum ReviewOutcome { Success, NotFound, Forbidden, Conflict }

