using Athena.Api.Common.Configuration;
using Athena.Api.Features.Media;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace Athena.UnitTests;

public sealed class LocalDiskMediaStorageTests : IDisposable
{
    private sealed class FakeEnvironment(string root) : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = "Development";
        public string ApplicationName { get; set; } = "Test";
        public string ContentRootPath { get; set; } = root;
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }

    private readonly string _root = Path.Combine(Path.GetTempPath(), "athena-media-test-" + Guid.NewGuid().ToString("N"));
    private readonly LocalDiskMediaStorage _storage;

    public LocalDiskMediaStorageTests()
    {
        Directory.CreateDirectory(_root);
        var options = Options.Create(new AthenaOptions { Storage = new StorageOptions { LocalPath = "media" } });
        _storage = new LocalDiskMediaStorage(new FakeEnvironment(_root), options);
    }

    public void Dispose()
    {
        if (Directory.Exists(_root))
        {
            Directory.Delete(_root, recursive: true);
        }
    }

    [Fact]
    public async Task Saved_files_can_be_read_back()
    {
        await _storage.SaveAsync("profiles/a/b/m.webp", [1, 2, 3], CancellationToken.None);

        await using var stream = await _storage.OpenReadAsync("profiles/a/b/m.webp", CancellationToken.None);

        Assert.NotNull(stream);
        using var copy = new MemoryStream();
        await stream.CopyToAsync(copy);
        Assert.Equal([1, 2, 3], copy.ToArray());
    }

    [Fact]
    public async Task Missing_files_return_null()
    {
        Assert.Null(await _storage.OpenReadAsync("profiles/x/y/z.webp", CancellationToken.None));
    }

    [Fact]
    public async Task Deleting_removes_the_file_and_empty_folders()
    {
        await _storage.SaveAsync("profiles/a/b/m.webp", [1], CancellationToken.None);

        await _storage.DeleteAsync("profiles/a/b/m.webp", CancellationToken.None);

        Assert.Null(await _storage.OpenReadAsync("profiles/a/b/m.webp", CancellationToken.None));
        Assert.False(Directory.Exists(Path.Combine(_root, "media", "profiles", "a")));
        Assert.True(Directory.Exists(Path.Combine(_root, "media"))); // the root stays
    }

    [Fact]
    public async Task Saving_overwrites_without_leaving_temp_files()
    {
        await _storage.SaveAsync("profiles/a/b/m.webp", [1], CancellationToken.None);
        await _storage.SaveAsync("profiles/a/b/m.webp", [2, 2], CancellationToken.None);

        var files = Directory.GetFiles(Path.Combine(_root, "media"), "*", SearchOption.AllDirectories);
        Assert.Single(files);
    }

    [Theory]
    [InlineData("../outside.txt")]
    [InlineData("profiles/../../outside.txt")]
    [InlineData("..\\outside.txt")]
    public async Task Keys_cannot_escape_the_media_folder(string key)
    {
        await Assert.ThrowsAsync<InvalidOperationException>(() => _storage.SaveAsync(key, [1], CancellationToken.None));
        await Assert.ThrowsAsync<InvalidOperationException>(() => _storage.OpenReadAsync(key, CancellationToken.None));
        await Assert.ThrowsAsync<InvalidOperationException>(() => _storage.DeleteAsync(key, CancellationToken.None));
    }
}
