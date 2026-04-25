using System.Net;
using CodeShare.Controllers;
using CodeShare.Interfaces;
using CodeShare.Models;
using CodeShare.Models.DTOs;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;
using Moq;

namespace CodeShare.Tests.Controllers;

public class SharesControllerTests
{
    private readonly Mock<ISharingService> _sharingMock = new();
    private readonly Mock<IFileService> _fileServiceMock = new();
    private readonly Mock<ILogger<SharesController>> _loggerMock = new();

    private SharesController CreateController(string remoteIp = "192.168.1.5")
    {
        var controller = new SharesController(
            _sharingMock.Object,
            _fileServiceMock.Object,
            _loggerMock.Object);

        controller.ControllerContext = new ControllerContext
        {
            HttpContext = new DefaultHttpContext
            {
                Connection = { RemoteIpAddress = IPAddress.Parse(remoteIp) }
            }
        };

        return controller;
    }

    private static ShareEntry MakeShare(
        string alias = "myshare",
        string path = "/share",
        bool allowUpload = true,
        bool allowDownload = true)
    {
        return new ShareEntry
        {
            Alias = alias,
            LocalPath = path,
            AllowedIps = new List<string> { "*" },
            AllowUpload = allowUpload,
            AllowDownload = allowDownload
        };
    }

    // --- Discover ---

    [Fact]
    public void DiscoverAccessibleShares_ReturnsOk_WithShareList()
    {
        var shares = new List<ShareEntry>
        {
            MakeShare("alpha", "/path/alpha"),
            MakeShare("beta",  "/path/beta")
        };
        _sharingMock.Setup(s => s.GetSharesForIp("192.168.1.5")).Returns(shares);
        var controller = CreateController();

        var result = controller.DiscoverAccessibleShares() as OkObjectResult;

        Assert.NotNull(result);
        Assert.Equal(200, result!.StatusCode);
    }

    [Fact]
    public void DiscoverAccessibleShares_WithNoShares_ReturnsEmptyList()
    {
        _sharingMock.Setup(s => s.GetSharesForIp("192.168.1.5")).Returns(new List<ShareEntry>());
        var controller = CreateController();

        var result = controller.DiscoverAccessibleShares() as OkObjectResult;

        Assert.NotNull(result);
        var list = result!.Value as IEnumerable<object>;
        Assert.NotNull(list);
        Assert.Empty(list);
    }

    // --- Tree ---

    [Fact]
    public void GetTree_WithValidAliasAndPath_ReturnsOkWithTree()
    {
        var tmpDir = Path.GetTempPath();
        var share = MakeShare("myshare", tmpDir);
        _sharingMock.Setup(s => s.GetShareForIp("myshare", "192.168.1.5")).Returns(share);
        _fileServiceMock.Setup(f => f.GetFullPath(tmpDir, "")).Returns(tmpDir);
        var node = new TreeNode("myshare", "/myshare", true, new List<TreeNode>());
        _fileServiceMock.Setup(f => f.BuildTree(tmpDir, "", "myshare", "/myshare")).Returns(node);
        var controller = CreateController();

        var result = controller.GetTree("myshare", "") as OkObjectResult;

        Assert.NotNull(result);
        Assert.Equal(node, result!.Value);
    }

    [Fact]
    public void GetTree_WithUnknownAlias_ReturnsNotFound()
    {
        _sharingMock.Setup(s => s.GetShareForIp("unknown", "192.168.1.5")).Returns((ShareEntry?)null);
        var controller = CreateController();

        var result = controller.GetTree("unknown");

        Assert.IsType<NotFoundObjectResult>(result);
    }

    [Fact]
    public void GetTree_WithNonExistingDirectory_ReturnsNotFound()
    {
        var nonExisting = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString());
        var share = MakeShare("myshare", "/sharepath");
        _sharingMock.Setup(s => s.GetShareForIp("myshare", "192.168.1.5")).Returns(share);
        _fileServiceMock.Setup(f => f.GetFullPath("/sharepath", "sub")).Returns(nonExisting);
        var controller = CreateController();

        var result = controller.GetTree("myshare", "sub");

        Assert.IsType<NotFoundObjectResult>(result);
    }

    // --- Exists ---

    [Fact]
    public void CheckExists_WithValidShareAndPath_ReturnsOk()
    {
        var share = MakeShare("myshare", "/sharepath");
        _sharingMock.Setup(s => s.GetShareForIp("myshare", "192.168.1.5")).Returns(share);
        _fileServiceMock.Setup(f => f.GetFullPath("/sharepath", "file.txt")).Returns("/sharepath/file.txt");
        _fileServiceMock.Setup(f => f.PathExists("/sharepath/file.txt", out It.Ref<bool>.IsAny))
            .Returns((string _, out bool isDir) => { isDir = false; return true; });
        var controller = CreateController();

        var result = controller.CheckExists("myshare", "file.txt") as OkObjectResult;

        Assert.NotNull(result);
        var body = result!.Value!;
        var exists = (bool)body.GetType().GetProperty("exists")!.GetValue(body)!;
        Assert.True(exists);
    }

    [Fact]
    public void CheckExists_WithUnknownShare_ReturnsNotFound()
    {
        _sharingMock.Setup(s => s.GetShareForIp("ghost", "192.168.1.5")).Returns((ShareEntry?)null);
        var controller = CreateController();

        var result = controller.CheckExists("ghost", "file.txt");

        Assert.IsType<NotFoundObjectResult>(result);
    }

    // --- Upload ---

    [Fact]
    public async Task Upload_WithNoFile_ReturnsBadRequest()
    {
        var share = MakeShare("myshare", "/sharepath", allowUpload: true);
        _sharingMock.Setup(s => s.GetShareForIp("myshare", "192.168.1.5")).Returns(share);
        var controller = CreateController();
        var request = new UploadRequest { File = null };

        var result = await controller.Upload("myshare", request) as BadRequestObjectResult;

        Assert.NotNull(result);
        Assert.Equal(400, result!.StatusCode);
    }

    [Fact]
    public async Task Upload_WithUploadNotAllowed_Returns403()
    {
        var share = MakeShare("myshare", "/sharepath", allowUpload: false);
        _sharingMock.Setup(s => s.GetShareForIp("myshare", "192.168.1.5")).Returns(share);
        var fileMock = new Mock<IFormFile>();
        fileMock.Setup(f => f.Length).Returns(10);
        var controller = CreateController();
        var request = new UploadRequest { File = fileMock.Object };

        var result = await controller.Upload("myshare", request) as ObjectResult;

        Assert.NotNull(result);
        Assert.Equal(403, result!.StatusCode);
    }

    [Fact]
    public async Task Upload_WithUnknownShare_ReturnsNotFound()
    {
        _sharingMock.Setup(s => s.GetShareForIp("ghost", "192.168.1.5")).Returns((ShareEntry?)null);
        var controller = CreateController();
        var request = new UploadRequest { File = null };

        var result = await controller.Upload("ghost", request);

        Assert.IsType<NotFoundObjectResult>(result);
    }

    [Fact]
    public async Task Upload_WithValidFileAndPermission_ReturnsOk()
    {
        var tmpRoot = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString());
        Directory.CreateDirectory(tmpRoot);
        try
        {
            var share = MakeShare("myshare", tmpRoot, allowUpload: true);
            _sharingMock.Setup(s => s.GetShareForIp("myshare", "192.168.1.5")).Returns(share);

            var fileMock = new Mock<IFormFile>();
            fileMock.Setup(f => f.Length).Returns(5);
            fileMock.Setup(f => f.FileName).Returns("hello.txt");
            fileMock.Setup(f => f.CopyToAsync(It.IsAny<Stream>(), default)).Returns(Task.CompletedTask);

            _fileServiceMock.Setup(f => f.GetFullPath(tmpRoot, "")).Returns(tmpRoot);
            _fileServiceMock.Setup(f => f.SaveFileAsync(tmpRoot, fileMock.Object))
                .ReturnsAsync(Path.Combine(tmpRoot, "hello.txt"));

            var controller = CreateController();
            controller.ControllerContext.HttpContext.Request.Headers["X-Sender-Name"] = "tester";
            var request = new UploadRequest { File = fileMock.Object, Path = "" };

            var result = await controller.Upload("myshare", request) as OkObjectResult;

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

    // --- Download ---

    [Fact]
    public void DownloadFile_WithUnknownShare_ReturnsNotFound()
    {
        _sharingMock.Setup(s => s.GetShareForIp("ghost", "192.168.1.5")).Returns((ShareEntry?)null);
        var controller = CreateController();

        var result = controller.DownloadFile("ghost", "file.txt");

        Assert.IsType<NotFoundObjectResult>(result);
    }

    [Fact]
    public void DownloadFile_WithDownloadNotAllowed_Returns403()
    {
        var share = MakeShare("myshare", "/sharepath", allowDownload: false);
        _sharingMock.Setup(s => s.GetShareForIp("myshare", "192.168.1.5")).Returns(share);
        var controller = CreateController();

        var result = controller.DownloadFile("myshare", "file.txt") as ObjectResult;

        Assert.NotNull(result);
        Assert.Equal(403, result!.StatusCode);
    }

    [Fact]
    public void DownloadFile_WithMissingFile_ReturnsNotFound()
    {
        var nonExisting = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString(), "nope.txt");
        var share = MakeShare("myshare", "/sharepath", allowDownload: true);
        _sharingMock.Setup(s => s.GetShareForIp("myshare", "192.168.1.5")).Returns(share);
        _fileServiceMock.Setup(f => f.GetFullPath("/sharepath", "nope.txt")).Returns(nonExisting);
        var controller = CreateController();

        var result = controller.DownloadFile("myshare", "nope.txt");

        Assert.IsType<NotFoundObjectResult>(result);
    }

    [Fact]
    public void DownloadFile_WithExistingFile_ReturnsPhysicalFile()
    {
        var tmpFile = Path.GetTempFileName();
        try
        {
            var share = MakeShare("myshare", Path.GetDirectoryName(tmpFile)!, allowDownload: true);
            _sharingMock.Setup(s => s.GetShareForIp("myshare", "192.168.1.5")).Returns(share);
            _fileServiceMock
                .Setup(f => f.GetFullPath(share.LocalPath, Path.GetFileName(tmpFile)))
                .Returns(tmpFile);
            var controller = CreateController();

            var result = controller.DownloadFile("myshare", Path.GetFileName(tmpFile));

            Assert.IsType<PhysicalFileResult>(result);
        }
        finally
        {
            File.Delete(tmpFile);
        }
    }

    // --- Upload (additional) ---

    [Fact]
    public async Task Upload_WithZeroLengthFile_ReturnsBadRequest()
    {
        var share = MakeShare("myshare", "/sharepath", allowUpload: true);
        _sharingMock.Setup(s => s.GetShareForIp("myshare", "192.168.1.5")).Returns(share);
        var fileMock = new Mock<IFormFile>();
        fileMock.Setup(f => f.Length).Returns(0);
        var controller = CreateController();
        var request = new UploadRequest { File = fileMock.Object };

        var result = await controller.Upload("myshare", request) as BadRequestObjectResult;

        Assert.NotNull(result);
        Assert.Equal(400, result!.StatusCode);
    }

    // --- CheckExists (additional) ---

    [Fact]
    public void CheckExists_WhenPathDoesNotExist_ReturnsOkWithFalse()
    {
        var share = MakeShare("myshare", "/sharepath");
        _sharingMock.Setup(s => s.GetShareForIp("myshare", "192.168.1.5")).Returns(share);
        _fileServiceMock.Setup(f => f.GetFullPath("/sharepath", "missing.txt")).Returns("/sharepath/missing.txt");
        _fileServiceMock.Setup(f => f.PathExists("/sharepath/missing.txt", out It.Ref<bool>.IsAny))
            .Returns((string _, out bool isDir) => { isDir = false; return false; });
        var controller = CreateController();

        var result = controller.CheckExists("myshare", "missing.txt") as OkObjectResult;

        Assert.NotNull(result);
        var body = result!.Value!;
        var exists = (bool)body.GetType().GetProperty("exists")!.GetValue(body)!;
        Assert.False(exists);
    }

    [Fact]
    public void CheckExists_WhenPathIsDirectory_ReturnsIsDirTrue()
    {
        var share = MakeShare("myshare", "/sharepath");
        _sharingMock.Setup(s => s.GetShareForIp("myshare", "192.168.1.5")).Returns(share);
        _fileServiceMock.Setup(f => f.GetFullPath("/sharepath", "subdir")).Returns("/sharepath/subdir");
        _fileServiceMock.Setup(f => f.PathExists("/sharepath/subdir", out It.Ref<bool>.IsAny))
            .Returns((string _, out bool isDir) => { isDir = true; return true; });
        var controller = CreateController();

        var result = controller.CheckExists("myshare", "subdir") as OkObjectResult;

        Assert.NotNull(result);
        var body = result!.Value!;
        var isDirectory = (bool)body.GetType().GetProperty("is_directory")!.GetValue(body)!;
        Assert.True(isDirectory);
    }

    // --- DiscoverAccessibleShares (additional) ---

    [Fact]
    public void DiscoverAccessibleShares_ResponseContainsExpectedShareProperties()
    {
        var shares = new List<ShareEntry> { MakeShare("alpha", "/path/alpha", allowUpload: true, allowDownload: true) };
        _sharingMock.Setup(s => s.GetSharesForIp("192.168.1.5")).Returns(shares);
        var controller = CreateController();

        var result = controller.DiscoverAccessibleShares() as OkObjectResult;

        Assert.NotNull(result);
        var list = (result!.Value as System.Collections.IEnumerable)!.Cast<object>().ToList();
        Assert.Single(list);
        var item = list[0];
        var alias = item.GetType().GetProperty("alias")?.GetValue(item)?.ToString();
        var allowUpload = (bool)item.GetType().GetProperty("allow_upload")!.GetValue(item)!;
        var allowDownload = (bool)item.GetType().GetProperty("allow_download")!.GetValue(item)!;
        Assert.Equal("alpha", alias);
        Assert.True(allowUpload);
        Assert.True(allowDownload);
    }
}
