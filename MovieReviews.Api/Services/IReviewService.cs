public interface IReviewService
{
    Task<ReviewResult> CreateAsync(string? userId, string userName, CreateReviewDto dto);
    Task<ReviewResult> UpdateAsync(int reviewId, string? userId, UpdateReviewDto dto);
    Task<ReviewResult> DeleteAsync(int reviewId, string? userId, bool isAdmin = false);
}
