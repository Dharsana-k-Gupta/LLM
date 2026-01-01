namespace GithubIssueAnalyzer.Api.Infrastructure
{
    public sealed record GitHubIssueDto
    {
        public long Id { get; init; }
        public string Title { get; init; } = string.Empty;
        public string? Body { get; init; }
        public string Html_Url { get; init; } = string.Empty;
        public DateTime Created_At { get; init; }
        public object? PullRequest { get; init; }
    }
}