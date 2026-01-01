namespace GithubIssueAnalyzer.Api.Models
{
    public record ScanRequest(string Repo);
    public record AnalyzeRequest(string Repo, string Prompt);

    public record ScanResult(int IssuesFetched, bool CachedSuccessfully);
}