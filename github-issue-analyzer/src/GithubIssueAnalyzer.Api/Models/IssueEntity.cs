using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace GithubIssueAnalyzer.Api.Models
{
    [Table("issues")]
    public class IssueEntity
    {
        [Key]
        public int Id { get; set; }

        public long GitHubId { get; set; }

        [Required]
        public string Repo { get; set; } = null!;

        [Required]
        public string Title { get; set; } = string.Empty;

        public string? Body { get; set; }

        public string HtmlUrl { get; set; } = string.Empty;

        public DateTime CreatedAt { get; set; }
    }
}