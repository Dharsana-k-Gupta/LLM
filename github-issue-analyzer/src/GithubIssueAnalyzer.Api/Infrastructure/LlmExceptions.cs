using System;

namespace GithubIssueAnalyzer.Api.Infrastructure
{
    public class LlmQuotaExceededException : Exception
    {
        public LlmQuotaExceededException() { }
        public LlmQuotaExceededException(string message) : base(message) { }
        public LlmQuotaExceededException(string message, Exception inner) : base(message, inner) { }
    }

    public class LlmRateLimitException(string message, int? retryAfterSeconds = null) : Exception(message)
    {
        public int? RetryAfterSeconds { get; } = retryAfterSeconds;
    }
}