using System.Net;
using CodeShare.Server.Controllers;
using CodeShare.Interfaces;
using CodeShare.Models;
using CodeShare.Models.DTOs;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;
using Moq;

namespace CodeShare.Tests.Controllers;

public class CodeShareControllerTests
{
    private readonly Mock<ILogger<CodeShareController>> _loggerMock = new();
    private readonly Mock<ISettingsService> _settingsMock = new();
    private readonly Mock<IFileService> _fileServiceMock = new();
    private readonly Mock<IPeerService> _peerServiceMock = new();
    private readonly Mock<ISharingService> _sharingServiceMock = new();

    private CodeShareController CreateController()
    {
        var controller = new CodeShareController(
            _loggerMock.Object,
            _settingsMock.Object,
            _fileServiceMock.Object,
            _peerServiceMock.Object,
            _sharingServiceMock.Object);

        controller.ControllerContext = new ControllerContext
        {
            HttpContext = new DefaultHttpContext
            {
                Connection = { RemoteIpAddress = IPAddress.Parse("127.0.0.1") }
            }
        };

        return controller;
    }

    private void SetupDefaultShare(bool allowUpload = true, bool allowDownload = true)
    {
        var share = new ShareEntry
        {
            Alias = "default",
            LocalPath = "/root",
            AllowedIps = new List<string> { "*" },
            AllowUpload = allowUpload,
            AllowDownload = allowDownload
        };
        _sharingServiceMock.Setup(s => s.GetShareForIp("default", It.IsAny<string>())).Returns(share);
    }

    // --- Health ---

    [Fact]
    public void Health_ReturnsOk_WithHealthyStatus()
    {
        var controller = CreateController();

        var result = controller.Health() as OkObjectResult;

        Assert.NotNull(result);
        Assert.Equal(200, result.StatusCode);
        var body = result.Value!;
        var status = body.GetType().GetProperty("status")?.GetValue(body)?.ToString();
        Assert.Equal("healthy", status);
    }

    // --- Username ---

    [Fact]
    public void GetUsername_ReturnsCurrentUsername()
    {
        _settingsMock.Setup(s => s.DeveloperName).Returns("alice");
        var controller = CreateController();

        var result = controller.GetUsername() as OkObjectResult;

        Assert.NotNull(result);
        var body = result!.Value!;
        var username = body.GetType().GetProperty("username")?.GetValue(body)?.ToString();
        Assert.Equal("alice", username);
    }

    [Fact]
    public void SetUsername_WithValidName_ReturnsOk()
    {
        _settingsMock.SetupSet(s => s.DeveloperName = "bob");
        _settingsMock.Setup(s => s.DeveloperName).Returns("bob");
        var controller = CreateController();

        var result = controller.SetUsername(new UsernameUpdate { Username = "bob" }) as OkObjectResult;

        Assert.NotNull(result);
        Assert.Equal(200, result!.StatusCode);
    }

    [Fact]
    public void SetUsername_ResponseContainsUpdatedUsername()
    {
        _settingsMock.SetupSet(s => s.DeveloperName = "carol");
        _settingsMock.Setup(s => s.DeveloperName).Returns("carol");
        var controller = CreateController();

        var result = controller.SetUsername(new UsernameUpdate { Username = "carol" }) as OkObjectResult;

        Assert.NotNull(result);
        var body = result!.Value!;
        var currentUsername = body.GetType().GetProperty("current_username")?.GetValue(body)?.ToString();
        Assert.Equal("carol", currentUsername);
    }

    [Fact]
    public void SetUsername_WithEmptyName_ReturnsBadRequest()
    {
        var controller = CreateController();

        var result = controller.SetUsername(new UsernameUpdate { Username = " " }) as BadRequestObjectResult;

        Assert.NotNull(result);
        Assert.Equal(400, result!.StatusCode);
    }

    [Fact]
    public void SetUsername_WithNullName_ReturnsBadRequest()
    {
        var controller = CreateController();

        var result = controller.SetUsername(new UsernameUpdate { Username = null }) as BadRequestObjectResult;

        Assert.NotNull(result);
        Assert.Equal(400, result!.StatusCode);
    }

    // --- Teammates ---

    [Fact]
    public async Task GetTeammates_ReturnsOk_WithTeammateList()
    {
        var teammates = new List<TeammateDto>
        {
            new("alice", "192.168.1.10"),
            new("bob",   "192.168.1.11")
        };
        _peerServiceMock.Setup(p => p.DiscoverTeammatesAsync()).ReturnsAsync(teammates);
        var controller = CreateController();

        var result = await controller.GetTeammates() as OkObjectResult;

        Assert.NotNull(result);
        Assert.Equal(teammates, result!.Value);
    }

    [Fact]
    public async Task GetTeammates_WithEmptyList_ReturnsOkWithEmptyList()
    {
        _peerServiceMock.Setup(p => p.DiscoverTeammatesAsync()).ReturnsAsync(new List<TeammateDto>());
        var controller = CreateController();

        var result = await controller.GetTeammates() as OkObjectResult;

        Assert.NotNull(result);
        var list = result!.Value as List<TeammateDto>;
        Assert.NotNull(list);
        Assert.Empty(list);
    }

    // --- Upload ---

    [Fact]
    public async Task Upload_WithNoFile_ReturnsBadRequest()
    {
        SetupDefaultShare();
        var controller = CreateController();
        var request = new UploadRequest { File = null };

        var result = await controller.Upload(request) as BadRequestObjectResult;

        Assert.NotNull(result);
        Assert.Equal(400, result!.StatusCode);
    }

    [Fact]
    public async Task Upload_WithInvalidPath_ReturnsBadRequest()
    {
        SetupDefaultShare();
        var fileMock = new Mock<IFormFile>();
        fileMock.Setup(f => f.Length).Returns(10);
        _fileServiceMock.Setup(f => f.NormalizeRelativePath("../evil")).Returns((string?)null);
        var controller = CreateController();
        var request = new UploadRequest { File = fileMock.Object, Path = "../evil" };

        var result = await controller.Upload(request) as BadRequestObjectResult;

        Assert.NotNull(result);
        Assert.Equal(400, result!.StatusCode);
    }

    [Fact]
    public async Task Upload_WithValidFileAndPath_ReturnsOk()
    {
        var tmpRoot = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString());
        Directory.CreateDirectory(tmpRoot);
        try
        {
            SetupDefaultShare();
            _sharingServiceMock.Setup(s => s.GetShareForIp("default", It.IsAny<string>()))
                .Returns(new ShareEntry { Alias = "default", LocalPath = tmpRoot, AllowedIps = new List<string> { "*" }, AllowUpload = true });

            var fileMock = new Mock<IFormFile>();
            fileMock.Setup(f => f.Length).Returns(5);
            fileMock.Setup(f => f.FileName).Returns("test.txt");
            fileMock.Setup(f => f.CopyToAsync(It.IsAny<Stream>(), default)).Returns(Task.CompletedTask);

            _fileServiceMock.Setup(f => f.NormalizeRelativePath("")).Returns("");
            _fileServiceMock.Setup(f => f.GetFullPath(tmpRoot, "")).Returns(tmpRoot);
            _fileServiceMock.Setup(f => f.SaveFileAsync(tmpRoot, fileMock.Object))
                .ReturnsAsync(Path.Combine(tmpRoot, "test.txt"));

            var controller = CreateController();
            var request = new UploadRequest { File = fileMock.Object, Path = "" };

            var result = await controller.Upload(request) as OkObjectResult;

            Assert.NotNull(result);
            Assert.Equal(200, result!.StatusCode);
            var body = result.Value!;
            var status = body.GetType().GetProperty("status")?.GetValue(body)?.ToString();
            Assert.Equal("success", status);
        }
        finally
        {
            if (Directory.Exists(tmpRoot))
                Directory.Delete(tmpRoot, recursive: true);
        }
    }

    [Fact]
    public async Task Upload_WithZeroLengthFile_ReturnsBadRequest()
    {
        SetupDefaultShare();
        var fileMock = new Mock<IFormFile>();
        fileMock.Setup(f => f.Length).Returns(0);
        var controller = CreateController();
        var request = new UploadRequest { File = fileMock.Object, Path = "" };

        var result = await controller.Upload(request) as BadRequestObjectResult;

        Assert.NotNull(result);
        Assert.Equal(400, result!.StatusCode);
    }

    [Fact]
    public async Task Upload_WhenShareAccessDenied_ReturnsNotFound()
    {
        _sharingServiceMock.Setup(s => s.GetShareForIp("default", It.IsAny<string>())).Returns((ShareEntry?)null);
        var fileMock = new Mock<IFormFile>();
        fileMock.Setup(f => f.Length).Returns(10);
        var controller = CreateController();
        var request = new UploadRequest { File = fileMock.Object, Path = "" };

        var result = await controller.Upload(request);

        Assert.IsType<NotFoundObjectResult>(result);
    }

    [Fact]
    public async Task Upload_WhenUploadPermissionDisabled_Returns403()
    {
        SetupDefaultShare(allowUpload: false);
        var fileMock = new Mock<IFormFile>();
        fileMock.Setup(f => f.Length).Returns(10);
        var controller = CreateController();
        var request = new UploadRequest { File = fileMock.Object, Path = "" };

        var result = await controller.Upload(request) as ObjectResult;

        Assert.NotNull(result);
        Assert.Equal(403, result!.StatusCode);
    }
}
