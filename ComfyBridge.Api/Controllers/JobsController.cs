using ComfyBridge.Api.Contracts;
using ComfyBridge.Application.Contracts;
using ComfyBridge.Domain.Exceptions;
using Microsoft.AspNetCore.Mvc;

namespace ComfyBridge.Api.Controllers;

[ApiController]
[Route("api/v1/jobs")]
public sealed class JobsController(IJobService jobService, IComfyClient comfyClient) : ControllerBase
{
    private static readonly Dictionary<string, string> MediaTypesByExtension = new(StringComparer.OrdinalIgnoreCase)
    {
        [".mp4"] = "video/mp4",
        [".webm"] = "video/webm",
        [".mov"] = "video/quicktime",
        [".mkv"] = "video/x-matroska",
        [".gif"] = "image/gif",
        [".mp3"] = "audio/mpeg",
        [".wav"] = "audio/wav",
        [".ogg"] = "audio/ogg",
        [".m4a"] = "audio/mp4",
        [".flac"] = "audio/flac",
        [".opus"] = "audio/ogg"
    };

    [HttpGet("{jobId}")]
    [ProducesResponseType(typeof(JobResponse), StatusCodes.Status200OK)]
    public async Task<ActionResult<JobResponse>> GetJob([FromRoute] string jobId, CancellationToken cancellationToken)
    {
        var job = await jobService.GetJobAsync(jobId, cancellationToken);
        return Ok(new JobResponse
        {
            JobId = job.JobId,
            Template = job.TemplateName,
            Version = job.TemplateVersion,
            Status = job.Status.ToString(),
            ExternalExecutionId = job.ExternalExecutionId,
            ErrorMessage = job.ErrorMessage,
            Result = job.Result?.RawResult,
            AssetUrls = job.Result?.AssetUrls,
            CreatedAtUtc = job.CreatedAtUtc,
            UpdatedAtUtc = job.UpdatedAtUtc
        });
    }

    [HttpGet("{jobId}/outputs/{assetIndex:int}")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> DownloadOutput([FromRoute] string jobId, [FromRoute] int assetIndex, CancellationToken cancellationToken)
    {
        if (assetIndex < 0)
        {
            throw new InputValidationException("assetIndex must be zero or greater.");
        }

        var job = await jobService.GetJobAsync(jobId, cancellationToken);
        var assetUrls = job.Result?.AssetUrls;

        if (assetUrls is null || assetUrls.Count == 0)
        {
            throw new InputValidationException("This job has no downloadable outputs yet.");
        }

        if (assetIndex >= assetUrls.Count)
        {
            throw new InputValidationException($"assetIndex '{assetIndex}' is out of range. Available outputs: 0 to {assetUrls.Count - 1}.");
        }

        var downloadedAsset = await comfyClient.DownloadAssetAsync(assetUrls[assetIndex], cancellationToken);

        var inferredContentType = InferContentType(downloadedAsset.FileName, downloadedAsset.ContentType);
        var isMediaStream = inferredContentType.StartsWith("video/", StringComparison.OrdinalIgnoreCase)
            || inferredContentType.StartsWith("audio/", StringComparison.OrdinalIgnoreCase);

        if (isMediaStream)
        {
            // Browser media playback relies on byte-range requests for proper seek/audio behavior.
            Response.Headers["X-Debug-Output-ContentType"] = inferredContentType;
            Response.Headers["X-Debug-Output-FileName"] = downloadedAsset.FileName ?? string.Empty;
            Response.Headers["Accept-Ranges"] = "bytes";

            var mediaStream = new MemoryStream(downloadedAsset.Content, writable: false);
            return File(mediaStream, inferredContentType, enableRangeProcessing: true);
        }

        return File(downloadedAsset.Content, inferredContentType, downloadedAsset.FileName);
    }

    private static string InferContentType(string? fileName, string? upstreamContentType)
    {
        if (!string.IsNullOrWhiteSpace(fileName))
        {
            var ext = Path.GetExtension(fileName);
            if (!string.IsNullOrWhiteSpace(ext) && MediaTypesByExtension.TryGetValue(ext, out var mapped))
            {
                return mapped;
            }
        }

        return string.IsNullOrWhiteSpace(upstreamContentType)
            ? "application/octet-stream"
            : upstreamContentType;
    }
}