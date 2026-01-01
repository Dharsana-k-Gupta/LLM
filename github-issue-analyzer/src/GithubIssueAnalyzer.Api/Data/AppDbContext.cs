using GithubIssueAnalyzer.Api.Models;
using Microsoft.EntityFrameworkCore;

namespace GithubIssueAnalyzer.Api.Data
{
    public class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
    {
        public DbSet<IssueEntity> Issues => Set<IssueEntity>();

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<IssueEntity>().HasIndex(i => new { i.Repo, i.GitHubId }).IsUnique();
            base.OnModelCreating(modelBuilder);
        }
    }
}