using Microsoft.Data.Sqlite;
using System.IO;

var dbPath = Path.Combine("..","src","GithubIssueAnalyzer.Api","issues.db");
Directory.CreateDirectory(Path.GetDirectoryName(dbPath)!);

if (File.Exists(dbPath)) File.Delete(dbPath);

using var conn = new SqliteConnection($"Data Source={dbPath}");
conn.Open();

using var cmd = conn.CreateCommand();
cmd.CommandText = @"CREATE TABLE issues (
    Id INTEGER PRIMARY KEY AUTOINCREMENT,
    GitHubId INTEGER NOT NULL,
    Repo TEXT NOT NULL,
    Title TEXT NOT NULL,
    Body TEXT NULL,
    HtmlUrl TEXT NOT NULL,
    CreatedAt TEXT NOT NULL
);
CREATE UNIQUE INDEX IX_issues_Repo_GitHubId ON issues (Repo, GitHubId);
";
cmd.ExecuteNonQuery();

using var insert = conn.CreateCommand();
insert.CommandText = "INSERT INTO issues (GitHubId, Repo, Title, Body, HtmlUrl, CreatedAt) VALUES (?,?,?,?,?,?)";
insert.Parameters.AddWithValue("@p1", 1);
insert.Parameters.AddWithValue("@p2", "dotnet/aspnetcore");
insert.Parameters.AddWithValue("@p3", "Sample issue");
insert.Parameters.AddWithValue("@p4", "This is a seeded issue for testing fallback.");
insert.Parameters.AddWithValue("@p5", "https://github.com/dotnet/aspnetcore/issues/1");
insert.Parameters.AddWithValue("@p6", DateTime.UtcNow.ToString("o"));
insert.ExecuteNonQuery();

Console.WriteLine($"Seeded DB at: {Path.GetFullPath(dbPath)}");
