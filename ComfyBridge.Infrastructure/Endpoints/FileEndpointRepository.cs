using System.Text.Json;
using ComfyBridge.Application.Contracts;
using ComfyBridge.Domain.Models;
using ComfyBridge.Infrastructure.Options;
using Microsoft.Extensions.Options;

namespace ComfyBridge.Infrastructure.Endpoints;

public sealed class FileEndpointRepository(IOptions<EndpointStorageOptions> options) : IEndpointRepository
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        WriteIndented = true
    };

    public async Task<IReadOnlyList<SharedEndpoint>> GetAllAsync(CancellationToken cancellationToken)
    {
        var path = ResolveFilePath();
        if (!File.Exists(path))
        {
            return [];
        }

        await using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
        var endpoints = await JsonSerializer.DeserializeAsync<List<SharedEndpoint>>(stream, JsonOptions, cancellationToken);
        return endpoints ?? [];
    }

    public async Task SaveAllAsync(IReadOnlyCollection<SharedEndpoint> endpoints, CancellationToken cancellationToken)
    {
        var path = ResolveFilePath();
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);

        // Write to a temp file first so a crash never leaves a truncated endpoints file.
        var tempPath = path + ".tmp";
        await using (var stream = File.Create(tempPath))
        {
            await JsonSerializer.SerializeAsync(stream, endpoints, JsonOptions, cancellationToken);
        }

        File.Move(tempPath, path, overwrite: true);
    }

    private string ResolveFilePath()
    {
        var configured = options.Value.FilePath;
        return Path.IsPathRooted(configured)
            ? configured
            : Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, configured));
    }
}
