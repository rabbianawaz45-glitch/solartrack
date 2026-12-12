using Microsoft.Extensions.Options;

namespace SolarTrack.Api.Infrastructure;

/// <summary>
/// Photos and signatures live on disk, outside the web root, and are served only through authorised endpoints.
/// The database keeps the relative path and a SHA-256 hash.
/// </summary>
public interface IFileStore
{
    Task SaveAsync(string relativePath, byte[] content);
    Task<byte[]?> ReadAsync(string relativePath);
    void DeleteQuietly(string relativePath);
}

public class FileStore : IFileStore
{
    private readonly string _root;

    public FileStore(IOptions<AppOptions> options, IWebHostEnvironment environment)
    {
        _root = Path.GetFullPath(Path.Combine(environment.ContentRootPath, options.Value.StoragePath));
        Directory.CreateDirectory(_root);
    }

    /// <summary>Turns a stored relative path into a full path and refuses anything that leaves the storage folder.</summary>
    private string Resolve(string relativePath)
    {
        var full = Path.GetFullPath(Path.Combine(_root, relativePath));
        if (!full.StartsWith(_root + Path.DirectorySeparatorChar, StringComparison.Ordinal))
        {
            throw new InvalidOperationException("Invalid storage path.");
        }
        return full;
    }

    public async Task SaveAsync(string relativePath, byte[] content)
    {
        var full = Resolve(relativePath);
        Directory.CreateDirectory(Path.GetDirectoryName(full)!);
        await File.WriteAllBytesAsync(full, content);
    }

    public async Task<byte[]?> ReadAsync(string relativePath)
    {
        var full = Resolve(relativePath);
        return File.Exists(full) ? await File.ReadAllBytesAsync(full) : null;
    }

    public void DeleteQuietly(string relativePath)
    {
        try
        {
            var full = Resolve(relativePath);
            if (File.Exists(full)) File.Delete(full);
        }
        catch
        {
            // Cleanup after a failed save must never hide the real error.
        }
    }
}
