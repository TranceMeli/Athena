using Athena.Api.Common.Configuration;
using Microsoft.Extensions.Options;

namespace Athena.Api.Features.Media;

/// <summary>Ablage fuer Mediendateien. Entwicklung: lokaler Ordner, spaeter S3-kompatibel (R2) hinter derselben Schnittstelle.</summary>
public interface IMediaStorage
{
    Task SaveAsync(string key, byte[] content, CancellationToken cancellationToken);

    /// <summary>Speichert einen Datenstrom (grosse Dateien wie Audio), ohne ihn komplett in den Speicher zu laden.</summary>
    Task SaveAsync(string key, Stream content, CancellationToken cancellationToken);

    /// <summary>Oeffnet die Datei zum Lesen oder gibt null zurueck, wenn es sie nicht gibt.</summary>
    Task<Stream?> OpenReadAsync(string key, CancellationToken cancellationToken);

    Task DeleteAsync(string key, CancellationToken cancellationToken);
}

public sealed class LocalDiskMediaStorage : IMediaStorage
{
    private readonly string _root;

    public LocalDiskMediaStorage(IHostEnvironment environment, IOptions<AthenaOptions> options)
    {
        var configured = options.Value.Storage.LocalPath;
        _root = Path.GetFullPath(Path.IsPathRooted(configured)
            ? configured
            : Path.Combine(environment.ContentRootPath, configured));
        Directory.CreateDirectory(_root);
    }

    public async Task SaveAsync(string key, byte[] content, CancellationToken cancellationToken)
    {
        var path = ResolvePath(key);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);

        // Erst in eine Temp-Datei schreiben, dann umbenennen: nie halb geschriebene Dateien ausliefern.
        var temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        await File.WriteAllBytesAsync(temp, content, cancellationToken);
        File.Move(temp, path, overwrite: true);
    }

    public async Task SaveAsync(string key, Stream content, CancellationToken cancellationToken)
    {
        var path = ResolvePath(key);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);

        var temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        await using (var file = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None, 81920, useAsync: true))
        {
            await content.CopyToAsync(file, cancellationToken);
        }

        File.Move(temp, path, overwrite: true);
    }

    public Task<Stream?> OpenReadAsync(string key, CancellationToken cancellationToken)
    {
        var path = ResolvePath(key);
        Stream? stream = File.Exists(path)
            ? new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 4096, useAsync: true)
            : null;
        return Task.FromResult(stream);
    }

    public Task DeleteAsync(string key, CancellationToken cancellationToken)
    {
        var path = ResolvePath(key);
        if (File.Exists(path))
        {
            File.Delete(path);
            RemoveEmptyDirectories(Path.GetDirectoryName(path)!);
        }

        return Task.CompletedTask;
    }

    /// <summary>Loest den Schluessel zu einem Pfad auf und stellt sicher, dass er im Medienordner bleibt (kein Path Traversal).</summary>
    private string ResolvePath(string key)
    {
        var full = Path.GetFullPath(Path.Combine(_root, key));
        if (!full.StartsWith(_root + Path.DirectorySeparatorChar, StringComparison.Ordinal))
        {
            throw new InvalidOperationException("Invalid media key.");
        }

        return full;
    }

    private void RemoveEmptyDirectories(string directory)
    {
        while (directory.Length > _root.Length
            && directory.StartsWith(_root, StringComparison.Ordinal)
            && Directory.Exists(directory)
            && !Directory.EnumerateFileSystemEntries(directory).Any())
        {
            Directory.Delete(directory);
            directory = Path.GetDirectoryName(directory)!;
        }
    }
}
