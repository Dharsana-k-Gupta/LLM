using GithubIssueAnalyzer.Api.Data;
using GithubIssueAnalyzer.Api.Infrastructure;
using GithubIssueAnalyzer.Api.Repositories;
using GithubIssueAnalyzer.Api.Services;
using GithubIssueAnalyzer.Api.Config;
using Microsoft.EntityFrameworkCore;
using Microsoft.Data.Sqlite;

var builder = WebApplication.CreateBuilder(args);

// Configuration
builder.Configuration.AddJsonFile("appsettings.json", optional: true, reloadOnChange: true);
builder.Configuration.AddEnvironmentVariables();

// Bind configuration sections to strongly-typed options
builder.Services.Configure<OpenAiOptions>(builder.Configuration.GetSection("OpenAI"));
builder.Services.Configure<GitHubOptions>(builder.Configuration.GetSection("GitHub"));
builder.Services.Configure<DatabaseOptions>(builder.Configuration.GetSection("ConnectionStrings"));
builder.Services.Configure<FeaturesOptions>(builder.Configuration.GetSection("Features"));

// Database
var features = builder.Configuration.GetSection("Features").Get<FeaturesOptions>() ?? new FeaturesOptions();
if (features.UseInMemoryDatabase)
{
    // Use an in-memory SQLite database and keep the connection open for the app lifetime
    var memoryConnection = new SqliteConnection("Data Source=:memory:");
    memoryConnection.Open();
    builder.Services.AddSingleton(memoryConnection);
    builder.Services.AddDbContext<AppDbContext>(options => options.UseSqlite(memoryConnection));
}
else
{
    var connectionString = builder.Configuration.GetConnectionString("Default") ?? "Data Source=issues.db"; 
    builder.Services.AddDbContext<AppDbContext>(options => options.UseSqlite(connectionString));
}

// Http
builder.Services.AddHttpClient();

// Register services - applying Singleton where appropriate
builder.Services.AddSingleton<IGitHubClient, GitHubClient>(); // singleton client
builder.Services.AddSingleton<ILlmClient, OpenAiLlmClient>(); // singleton LLM client
builder.Services.AddSingleton<ILocalAnalyzer, LocalAnalyzer>(); // local analyzer fallback
builder.Services.AddScoped<IIssueRepository, IssueRepository>(); // repo scoped to request
builder.Services.AddScoped<IIssueService, IssueService>();

builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

var app = builder.Build();

using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    db.Database.EnsureCreated();
}

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseHttpsRedirection();

// Root endpoint: provide a brief API overview to avoid 404 at '/'
app.MapGet("/", () => Results.Json(new
{
    message = "GitHub Issue Analyzer API",
    endpoints = new[] { "POST /scan", "POST /analyze" },
    swagger = app.Environment.IsDevelopment() ? "/swagger" : "(disabled in non-development)"
}));

app.MapControllers();

app.Run();
