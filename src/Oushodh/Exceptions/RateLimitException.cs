namespace Oushodh;

/// <summary>429 <c>rate_limited</c>, <c>quota_exceeded</c>, <c>daily_page_limit</c>, <c>daily_search_limit</c>, <c>sweep_paused</c> or <c>daily_limit</c>. <see cref="RetryAfter"/> comes from the Retry-After header. Only <c>rate_limited</c> is retried: the other codes wait until the month end or the Dhaka midnight.</summary>
public sealed class RateLimitException(string message, int status, string? code, TimeSpan? retryAfter)
    : OushodhException(message, status, code)
{
    public TimeSpan? RetryAfter { get; } = retryAfter;
}
