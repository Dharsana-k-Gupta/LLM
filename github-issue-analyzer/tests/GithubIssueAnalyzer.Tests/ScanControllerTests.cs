using FluentAssertions;
using GithubIssueAnalyzer.Api.Controllers;
using GithubIssueAnalyzer.Api.Models;
using GithubIssueAnalyzer.Api.Services;
using Microsoft.AspNetCore.Mvc;
using Moq;
using System.Threading.Tasks;
using Xunit;

namespace GithubIssueAnalyzer.Tests
{
    public class ScanControllerTests
    {
        [Fact]
        public async Task Post_WithMissingRepo_ReturnsBadRequest()
        {
            var svc = Mock.Of<IIssueService>();
            var controller = new ScanController(svc);
            var result = await controller.Post(new ScanRequest("") as ScanRequest);

            result.Should().BeOfType<BadRequestObjectResult>();
        }

        [Fact]
        public async Task Post_WithValidRepo_ReturnsOkSummary()
        {
            var issueServiceMock = new Mock<IIssueService>();
            issueServiceMock.Setup(s => s.ScanRepositoryAsync("owner/repo"))
                .ReturnsAsync(new ScanResult(3, true));

            var controller = new ScanController(issueServiceMock.Object);

            var result = await controller.Post(new ScanRequest("owner/repo"));

            result.Should().BeOfType<OkObjectResult>();
            var ok = result as OkObjectResult;
            ok!.Value.Should().NotBeNull();
        }
    }
}