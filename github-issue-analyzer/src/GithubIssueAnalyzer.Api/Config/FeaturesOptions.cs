namespace GithubIssueAnalyzer.Api.Config
{
    public class FeaturesOptions
    {
        public bool UseInMemoryDatabase { get; set; } = false;
        public bool UseLocalLlmFallback { get; set; } = true;
    }
}