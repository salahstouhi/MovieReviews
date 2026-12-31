public class Movie
{
    public int Id { get; set; }
    public required string Title { get; set; }
    public List<Review> Reviews { get; set; } = [];
}
