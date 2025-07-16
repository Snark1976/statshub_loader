namespace StatsHubLoader.Domain.Exceptions;

public sealed class RateLimitExceededException(string message) : Exception(message)
{
}