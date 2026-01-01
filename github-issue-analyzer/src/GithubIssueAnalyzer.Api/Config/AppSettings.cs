namespace GithubIssueAnalyzer.Api.Config
{
    public class OpenAiOptions
    {
        public string ApiKey { get; set; } = string.Empty;
        public string Model { get; set; } = "gpt-3.5-turbo";
    }

    public class GitHubOptions
    {
        public string? Token { get; set; }
    }

    public class DatabaseOptions
    {
        public string Default { get; set; } = "Data Source=issues.db";
    }
}