using ComfyBridge.Api.Contracts;
using ComfyBridge.Application.Contracts;
using Microsoft.AspNetCore.Mvc;

namespace ComfyBridge.Api.Controllers;

/// <summary>
/// Lists the templates exposed by a shared endpoint.
///
///   GET /api/v1/endpoints/{path}/templates
///
/// Runs go through POST /api/v1/endpoints/{path}/{category}/{name} (see <see cref="RunController"/>).
/// The reserved path "default" exposes every enabled template.
/// </summary>
[ApiController]
[Route("api/v1/endpoints/{endpointPath}/templates")]
public sealed class EndpointsController(IEndpointService endpointService) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType(typeof(IEnumerable<TemplateResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<IEnumerable<TemplateResponse>>> GetTemplates(
        [FromRoute] string endpointPath,
        CancellationToken cancellationToken)
    {
        var templates = await endpointService.ResolveTemplatesAsync(endpointPath, cancellationToken);
        return Ok(templates.Select(TemplateResponse.From));
    }
}
