using CodeShare.Services;
using Microsoft.AspNetCore.Http;
using Moq;

namespace CodeShare.Tests.Services;

public class FileServiceTests : IDisposable
{
    private readonly string _tmpRoot = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString());
    private readonly FileService _sut;

    public FileServiceTests()
    {
        Directory.CreateDirectory(_tmpRoot);
        _sut = new FileService(_tmpRoot);
    }

    public void Dispose()
    {
        if (Directory.Exists(_tmpRoot))
            Directory.Delete(_tmpRoot, recursive: true);
    }

    // --- NormalizeRelativePath ---

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void NormalizeRelativePath_WithNullOrWhitespace_ReturnsEmpty(string? input)
    {
        var result = _sut.NormalizeRelativePath(input);

        Assert.Equal(string.Empty, result);
    }

    [Fact]
    public void NormalizeRelativePath_WithSimplePath_ReturnsTrimmedPath()
    {
        var result = _sut.NormalizeRelativePath("src/main");

        Assert.Equal(Path.Combine("src", "main"), result);
    }

    [Fact]
    public void NormalizeRelativePath_WithLeadingAndTrailingSlashes_ReturnsNormalized()
    {
        var result = _sut.NormalizeRelativePath("/src/main/");

        Assert.Equal(Path.Combine("src", "main"), result);
    }

    [Fact]
    public void NormalizeRelativePath_WithBackslashes_ReturnsPlatformPath()
    {
        var result = _sut.NormalizeRelativePath(@"src\main");

        Assert.Equal(Path.Combine("src", "main"), result);
    }

    [Theory]
    [InlineData("../evil")]
    [InlineData("src/../secret")]
    [InlineData("./current")]
    public void NormalizeRelativePath_WithDotSegments_ReturnsNull(string input)
    {
        var result = _sut.NormalizeRelativePath(input);

        Assert.Null(result);
    }

    [Fact]
    public void NormalizeRelativePath_WithSingleSegment_ReturnsThatSegment()
    {
        var result = _sut.NormalizeRelativePath("readme.txt");

        Assert.Equal("readme.txt", result);
    }

    // --- GetFullPath ---

    [Fact]
    public void GetFullPath_CombinesRootAndRelative()
    {
        var result = _sut.GetFullPath("/root", "subdir/file.txt");

        Assert.Equal(Path.Combine("/root", "subdir/file.txt"), result);
    }

    [Fact]
    public void GetFullPath_StripsLeadingSlashFromRelative()
    {
        var result = _sut.GetFullPath("/root", "/subdir");

        Assert.Equal(Path.Combine("/root", "subdir"), result);
    }

    [Fact]
    public void GetFullPath_WithEmptyRelative_ReturnsRoot()
    {
        var result = _sut.GetFullPath("/root", "");

        Assert.Equal("/root", result);
    }

    // --- PathExists ---

    [Fact]
    public void PathExists_ForExistingFile_ReturnsTrueAndIsDirFalse()
    {
        var tmpFile = Path.GetTempFileName();
        try
        {
            var exists = _sut.PathExists(tmpFile, out bool isDirectory);

            Assert.True(exists);
            Assert.False(isDirectory);
        }
        finally
        {
            File.Delete(tmpFile);
        }
    }

    [Fact]
    public void PathExists_ForExistingDirectory_ReturnsTrueAndIsDirTrue()
    {
        var tmpDir = Path.GetTempPath();

        var exists = _sut.PathExists(tmpDir, out bool isDirectory);

        Assert.True(exists);
        Assert.True(isDirectory);
    }

    [Fact]
    public void PathExists_ForNonExistentPath_ReturnsFalse()
    {
        var ghost = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString(), "nope.txt");

        var exists = _sut.PathExists(ghost, out bool isDirectory);

        Assert.False(exists);
        Assert.False(isDirectory);
    }

    // --- BuildTree ---

    [Fact]
    public void BuildTree_ReturnsRootNodeWithCorrectName()
    {
        var tmpDir = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString());
        Directory.CreateDirectory(tmpDir);
        try
        {
            var node = _sut.BuildTree(tmpDir, "", "MyRoot", "/");

            Assert.Equal("MyRoot", node.Name);
            Assert.Equal("/", node.Path);
            Assert.True(node.IsDirectory);
        }
        finally
        {
            Directory.Delete(tmpDir, recursive: true);
        }
    }

    [Fact]
    public void BuildTree_ListsChildFilesAndDirectories()
    {
        var tmpDir = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString());
        Directory.CreateDirectory(tmpDir);
        var subDir = Path.Combine(tmpDir, "subdir");
        Directory.CreateDirectory(subDir);
        var file = Path.Combine(tmpDir, "file.txt");
        File.WriteAllText(file, "hello");
        try
        {
            var node = _sut.BuildTree(tmpDir, "", "root", "/");

            Assert.NotNull(node.Children);
            Assert.Contains(node.Children!, c => c.Name == "subdir" && c.IsDirectory);
            Assert.Contains(node.Children!, c => c.Name == "file.txt" && !c.IsDirectory);
        }
        finally
        {
            Directory.Delete(tmpDir, recursive: true);
        }
    }

    [Fact]
    public void BuildTree_ChildFilePathUsesApiPrefix()
    {
        var tmpDir = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString());
        Directory.CreateDirectory(tmpDir);
        File.WriteAllText(Path.Combine(tmpDir, "hello.txt"), "data");
        try
        {
            var node = _sut.BuildTree(tmpDir, "", "root", "/myshare");

            var fileNode = node.Children!.First(c => c.Name == "hello.txt");
            Assert.Equal("/myshare/hello.txt", fileNode.Path);
        }
        finally
        {
            Directory.Delete(tmpDir, recursive: true);
        }
    }

    [Fact]
    public void BuildTree_ChildrenAreOrderedAlphabetically()
    {
        var tmpDir = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString());
        Directory.CreateDirectory(tmpDir);
        Directory.CreateDirectory(Path.Combine(tmpDir, "z_dir"));
        Directory.CreateDirectory(Path.Combine(tmpDir, "a_dir"));
        File.WriteAllText(Path.Combine(tmpDir, "z_file.txt"), "");
        File.WriteAllText(Path.Combine(tmpDir, "a_file.txt"), "");
        try
        {
            var node = _sut.BuildTree(tmpDir, "", "root", "/");

            var dirs = node.Children!.Where(c => c.IsDirectory).ToList();
            var files = node.Children!.Where(c => !c.IsDirectory).ToList();

            Assert.Equal("a_dir", dirs[0].Name);
            Assert.Equal("z_dir", dirs[1].Name);
            Assert.Equal("a_file.txt", files[0].Name);
            Assert.Equal("z_file.txt", files[1].Name);
        }
        finally
        {
            Directory.Delete(tmpDir, recursive: true);
        }
    }

    [Fact]
    public void BuildTree_EmptyDirectory_HasNoChildren()
    {
        var tmpDir = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString());
        Directory.CreateDirectory(tmpDir);
        try
        {
            var node = _sut.BuildTree(tmpDir, "", "root", "/");

            Assert.NotNull(node.Children);
            Assert.Empty(node.Children!);
        }
        finally
        {
            Directory.Delete(tmpDir, recursive: true);
        }
    }

    // --- SaveFileAsync ---

    [Fact]
    public async Task SaveFileAsync_CreatesFileInTargetDirectory()
    {
        var tmpDir = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString());
        try
        {
            var content = "hello world"u8.ToArray();
            var fileMock = new Mock<IFormFile>();
            fileMock.Setup(f => f.FileName).Returns("upload.txt");
            fileMock.Setup(f => f.CopyToAsync(It.IsAny<Stream>(), default))
                .Callback<Stream, CancellationToken>((s, _) => s.Write(content))
                .Returns(Task.CompletedTask);

            var savedPath = await _sut.SaveFileAsync(tmpDir, fileMock.Object);

            Assert.True(File.Exists(savedPath));
            Assert.Equal("upload.txt", Path.GetFileName(savedPath));
        }
        finally
        {
            if (Directory.Exists(tmpDir)) Directory.Delete(tmpDir, recursive: true);
        }
    }

    [Fact]
    public async Task SaveFileAsync_CreatesTargetDirectoryIfMissing()
    {
        var tmpDir = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString(), "nested");
        try
        {
            var fileMock = new Mock<IFormFile>();
            fileMock.Setup(f => f.FileName).Returns("test.txt");
            fileMock.Setup(f => f.CopyToAsync(It.IsAny<Stream>(), default)).Returns(Task.CompletedTask);

            await _sut.SaveFileAsync(tmpDir, fileMock.Object);

            Assert.True(Directory.Exists(tmpDir));
        }
        finally
        {
            var parent = Path.GetDirectoryName(tmpDir)!;
            if (Directory.Exists(parent)) Directory.Delete(parent, recursive: true);
        }
    }

    [Fact]
    public async Task SaveFileAsync_ReturnsFullFilePath()
    {
        var tmpDir = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString());
        try
        {
            var fileMock = new Mock<IFormFile>();
            fileMock.Setup(f => f.FileName).Returns("result.txt");
            fileMock.Setup(f => f.CopyToAsync(It.IsAny<Stream>(), default)).Returns(Task.CompletedTask);

            var savedPath = await _sut.SaveFileAsync(tmpDir, fileMock.Object);

            Assert.Equal(Path.Combine(tmpDir, "result.txt"), savedPath);
        }
        finally
        {
            if (Directory.Exists(tmpDir)) Directory.Delete(tmpDir, recursive: true);
        }
    }
}
