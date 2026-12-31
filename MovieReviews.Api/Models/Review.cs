public class Review
{
    public int Id { get; set; }
    public required string ReviewerName { get; set; }
    public Movie? Movie { get; set; }
    public int MovieId { get; set; }
    public int Rating { get; set; }
    public required string Comment { get; set; }

    // Owner of the review. Null for reviews created before accounts existed.
    public string? UserId { get; set; }
    public User? User { get; set; }
}
