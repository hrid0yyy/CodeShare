using System.Net;
using CodeShare.Controllers;
using CodeShare.Interfaces;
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

    private CodeShareController CreateController()
    {
        var controller = new CodeShareController(
            _loggerMock.Object,
            _settingsMock.Object,
            _fileServiceMock.Object,
            _peerServiceMock.Object);

        controller.ControllerContext = new ControllerContext
        {
            HttpContext = new DefaultHttpContext
            {
                Connection = { RemoteIpAddress = IPAddress.Parse("127.0.0.1") }
            }
        };

        return controller;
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

    // --- Exists ---

    [Fact]
    public void Exists_WithValidPath_ReturnsOkWithResult()
    {
        _fileServiceMock.Setup(f => f.NormalizeRelativePath("src")).Returns("src");
        _fileServiceMock.Setup(f => f.GetDefaultRoot()).Returns("/root");
        _fileServiceMock.Setup(f => f.GetFullPath("/root", "src")).Returns("/root/src");
        _fileServiceMock.Setup(f => f.PathExists("/root/src", out It.Ref<bool>.IsAny))
            .Returns((string _, out bool isDir) => { isDir = true; return true; });
        var controller = CreateController();

        var result = controller.Exists("src") as OkObjectResult;

        Assert.NotNull(result);
        var body = result!.Value!;
        var exists = (bool)body.GetType().GetProperty("exists")!.GetValue(body)!;
        Assert.True(exists);
    }

    [Fact]
    public void Exists_WhenPathDoesNotExist_ReturnsOkWithFalse()
    {
        _fileServiceMock.Setup(f => f.NormalizeRelativePath("gone.txt")).Returns("gone.txt");
        _fileServiceMock.Setup(f => f.GetDefaultRoot()).Returns("/root");
        _fileServiceMock.Setup(f => f.GetFullPath("/root", "gone.txt")).Returns("/root/gone.txt");
        _fileServiceMock.Setup(f => f.PathExists("/root/gone.txt", out It.Ref<bool>.IsAny))
            .Returns((string _, out bool isDir) => { isDir = false; return false; });
        var controller = CreateController();

        var result = controller.Exists("gone.txt") as OkObjectResult;

        Assert.NotNull(result);
        var body = result!.Value!;
        var exists = (bool)body.GetType().GetProperty("exists")!.GetValue(body)!;
        Assert.False(exists);
    }

    [Fact]
    public void Exists_WithInvalidPath_ReturnsBadRequest()
    {
        _fileServiceMock.Setup(f => f.NormalizeRelativePath("../evil")).Returns((string?)null);
        var controller = CreateController();

        var result = controller.Exists("../evil");

        Assert.IsType<BadRequestObjectResult>(result);
    }

    [Fact]
    public void Exists_WithNullPath_ReturnsOk()
    {
        _fileServiceMock.Setup(f => f.NormalizeRelativePath(null)).Returns("");
        _fileServiceMock.Setup(f => f.GetDefaultRoot()).Returns("/root");
        _fileServiceMock.Setup(f => f.GetFullPath("/root", "")).Returns("/root");
        _fileServiceMock.Setup(f => f.PathExists("/root", out It.Ref<bool>.IsAny))
            .Returns((string _, out bool isDir) => { isDir = true; return true; });
        var controller = CreateController();

        var result = controller.Exists(null) as OkObjectResult;

        Assert.NotNull(result);
    }

    // --- Tree ---

    [Fact]
    public void Tree_WithValidDirectory_ReturnsOkWithNode()
    {
        var node = new TreeNode("CodeShare", "/", true, new List<TreeNode>());
        _fileServiceMock.Setup(f => f.NormalizeRelativePath(null)).Returns("");
        _fileServiceMock.Setup(f => f.GetDefaultRoot()).Returns("/root");
        _fileServiceMock.Setup(f => f.GetFullPath("/root", "")).Returns("/root");
        _fileServiceMock.Setup(f => f.BuildTree("/root", "", "CodeShare", "/")).Returns(node);
        var controller = CreateController();

        // The controller checks Directory.Exists, so we need the path to exist.
        // Use temp dir trick: point root to a real existing path.
        var tmpDir = Path.GetTempPath();
        _fileServiceMock.Setup(f => f.NormalizeRelativePath(null)).Returns("");
        _fileServiceMock.Setup(f => f.GetDefaultRoot()).Returns(tmpDir);
        _fileServiceMock.Setup(f => f.GetFullPath(tmpDir, "")).Returns(tmpDir);
        _fileServiceMock.Setup(f => f.BuildTree(tmpDir, "", "CodeShare", "/")).Returns(node);

        var result = controller.Tree(null) as OkObjectResult;

        Assert.NotNull(result);
        Assert.Equal(node, result!.Value);
    }

    [Fact]
    public void Tree_WithInvalidPath_ReturnsBadRequest()
    {
        _fileServiceMock.Setup(f => f.NormalizeRelativePath("../bad")).Returns((string?)null);
        var controller = CreateController();

        var result = controller.Tree("../bad");

        Assert.IsType<BadRequestObjectResult>(result);
    }

    [Fact]
    public void Tree_WithNonExistingDirectory_ReturnsNotFound()
    {
        var nonExisting = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString());
        _fileServiceMock.Setup(f => f.NormalizeRelativePath("missing")).Returns("missing");
        _fileServiceMock.Setup(f => f.GetDefaultRoot()).Returns("/root");
        _fileServiceMock.Setup(f => f.GetFullPath("/root", "missing")).Returns(nonExisting);
        var controller = CreateController();

        var result = controller.Tree("missing");

        Assert.IsType<NotFoundObjectResult>(result);
    }

    // --- Upload ---

    [Fact]
    public async Task Upload_WithNoFile_ReturnsBadRequest()
    {
        var controller = CreateController();
        var request = new UploadRequest { File = null };

        var result = await controller.Upload(request) as BadRequestObjectResult;

        Assert.NotNull(result);
        Assert.Equal(400, result!.StatusCode);
    }

    [Fact]
    public async Task Upload_WithInvalidPath_ReturnsBadRequest()
    {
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
            var fileMock = new Mock<IFormFile>();
            fileMock.Setup(f => f.Length).Returns(5);
            fileMock.Setup(f => f.FileName).Returns("test.txt");
            fileMock.Setup(f => f.CopyToAsync(It.IsAny<Stream>(), default)).Returns(Task.CompletedTask);

            _fileServiceMock.Setup(f => f.NormalizeRelativePath("")).Returns("");
            _fileServiceMock.Setup(f => f.GetDefaultRoot()).Returns(tmpRoot);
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
        var fileMock = new Mock<IFormFile>();
        fileMock.Setup(f => f.Length).Returns(0);
        var controller = CreateController();
        var request = new UploadRequest { File = fileMock.Object, Path = "" };

        var result = await controller.Upload(request) as BadRequestObjectResult;

        Assert.NotNull(result);
        Assert.Equal(400, result!.StatusCode);
    }
}
