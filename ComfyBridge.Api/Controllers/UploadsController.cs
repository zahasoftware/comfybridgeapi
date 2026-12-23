using ComfyBridge.Api.Contracts;
using ComfyBridge.Application.Contracts;
using ComfyBridge.Domain.Models;
using ComfyBridge.Infrastructure.Options;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;

namespace ComfyBridge.Api.Controllers;

[ApiController]
[Route("api/v1/uploads")]
public sealed class UploadsController(
    IComfyClient comfyClient,
    IOptions<ComfyUiOptions> comfyOptions) : ControllerBase
{
    private const long MaxImageRequestBytes = 104_857_600;
    private const long MaxVideoRequestBytes = 524_288_000;

    [HttpPost("image")]
    [RequestSizeLimit(MaxImageRequestBytes)]
    [RequestFormLimits(MultipartBodyLengthLimit = MaxImageRequestBytes)]
    [ProducesResponseType(typeof(ImageUploadResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public Task<ActionResult<ImageUploadResponse>> UploadImage(
        [FromForm] IFormFile file,
        [FromForm] string? type,
        [FromForm] string? subfolder,
        [FromForm] bool overwrite = true,
        CancellationToken cancellationToken = default)
    {
        var options = comfyOptions.Value;
        return UploadAsync("Image", file, type, subfolder, overwrite,
            options.UploadMaxFileSizeBytes, options.AllowedUploadExtensions, cancellationToken);
    }

    [HttpPost("video")]
    [RequestSizeLimit(MaxVideoRequestBytes)]
    [RequestFormLimits(MultipartBodyLengthLimit = MaxVideoRequestBytes)]
    [ProducesResponseType(typeof(ImageUploadResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public Task<ActionResult<ImageUploadResponse>> UploadVideo(
        [FromForm] IFormFile file,
        [FromForm] string? type,
        [FromForm] string? subfolder,
        [FromForm] bool overwrite = true,
        CancellationToken cancellationToken = default)
    {
        var options = comfyOptions.Value;
        return UploadAsync("Video", file, type, subfolder, overwrite,
            options.UploadMaxVideoFileSizeBytes, options.AllowedVideoUploadExtensions, cancellationToken);
    }

    private async Task<ActionResult<ImageUploadResponse>> UploadAsync(
        string kind,
        IFormFile? file,
        string? type,
        string? subfolder,
        bool overwrite,
        long maxFileSizeBytes,
        string[]? allowedExtensions,
        CancellationToken cancellationToken)
    {
        if (file is null || file.Length == 0)
        {
            return BadRequest($"{kind} file is required.");
        }

        if (file.Length > maxFileSizeBytes)
        {
            return BadRequest($"{kind} file size exceeds max allowed ({maxFileSizeBytes} bytes).");
        }

        var extension = Path.GetExtension(file.FileName);
        allowedExtensions ??= [];
        if (allowedExtensions.Length > 0 &&
            !allowedExtensions.Any(ext => string.Equals(ext, extension, StringComparison.OrdinalIgnoreCase)))
        {
            return BadRequest($"File extension '{extension}' is not allowed. Allowed: {string.Join(", ", allowedExtensions)}.");
        }

        await using var stream = file.OpenReadStream();
        var result = await comfyClient.UploadImageAsync(stream, new ComfyImageUploadRequest
        {
            FileName = BuildUniqueFileName(file.FileName),
            ContentType = string.IsNullOrWhiteSpace(file.ContentType) ? "application/octet-stream" : file.ContentType,
            Type = string.IsNullOrWhiteSpace(type) ? "input" : type,
            Subfolder = subfolder,
            Overwrite = overwrite
        }, cancellationToken);

        return Ok(new ImageUploadResponse
        {
            ComfyFileName = result.ComfyFileName,
            Subfolder = result.Subfolder,
            Type = result.Type,
            ViewUrl = result.ViewUrl
        });
    }

    // Two uploads sharing a name (e.g. both "image.png") would overwrite each other in ComfyUI's input folder.
    private static string BuildUniqueFileName(string fileName)
    {
        var name = Path.GetFileNameWithoutExtension(fileName);
        var extension = Path.GetExtension(fileName);
        return $"{name}_{Guid.NewGuid().ToString("N")[..8]}{extension}";
    }
}
