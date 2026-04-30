using CodeShare.Interfaces;
using CodeShare.Models;
using CodeShare.Services;
using Microsoft.Extensions.Logging;
using Moq;

namespace CodeShare.Tests.Services;

public class SharingServiceTests
{
    private readonly Mock<ILogger<SharingService>> _loggerMock = new();

    private string CreateTmpRoot()
    {
        var root = Path.Combine(Path.GetTempPath(), "CodeShareTests", Guid.NewGuid().ToString());
        Directory.CreateDirectory(root);
        return root;
    }

    [Theory]
    [InlineData("127.0.0.1")]
    [InlineData("::1")]
    [InlineData("localhost")]
    public async Task GetShareForIp_AfterRemovingBypass_ReturnsNullForLocalhostIfNotExplicitlyAllowed(string remoteIp)
    {
        // Arrange
        var tmpRoot = CreateTmpRoot();
        try
        {
            var sut = new SharingService(_loggerMock.Object);
            await sut.InitializeAsync(tmpRoot);
            var sharePath = Path.Combine(tmpRoot, "myshare");
            Directory.CreateDirectory(sharePath);
            sut.AddShare("test", sharePath, new List<string> { "10.0.0.1" });

            // Act
            var result = sut.GetShareForIp("test", remoteIp);

            // Assert
            Assert.Null(result);
        }
        finally
        {
            // Optional: try to clean up, but don't fail if it's locked
            try { Directory.Delete(tmpRoot, true); } catch { }
        }
    }

    [Fact]
    public async Task GetShareForIp_WithExplicitLocalhost_ReturnsShare()
    {
        // Arrange
        var tmpRoot = CreateTmpRoot();
        try
        {
            var sut = new SharingService(_loggerMock.Object);
            await sut.InitializeAsync(tmpRoot);
            var sharePath = Path.Combine(tmpRoot, "myshare");
            Directory.CreateDirectory(sharePath);
            sut.AddShare("test", sharePath, new List<string> { "127.0.0.1" });

            // Act
            var result = sut.GetShareForIp("test", "127.0.0.1");

            // Assert
            Assert.NotNull(result);
            Assert.Equal("test", result.Alias);
        }
        finally
        {
            try { Directory.Delete(tmpRoot, true); } catch { }
        }
    }
}
