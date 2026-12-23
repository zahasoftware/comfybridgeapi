using ComfyBridge.Application.Contracts;
using ComfyBridge.Domain.Exceptions;
using ComfyBridge.Domain.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace ComfyBridge.Api.Pages.Endpoints;

public sealed class IndexModel(
    IEndpointService endpointService,
    ITemplateService templateService) : PageModel
{
    public IReadOnlyList<SharedEndpoint> Endpoints { get; private set; } = [];

    public int DefaultTemplateCount { get; private set; }

    public string BaseUrl { get; private set; } = string.Empty;

    private HashSet<string> _enabledKeys = new(StringComparer.OrdinalIgnoreCase);

    [TempData]
    public string? StatusMessage { get; set; }

    public async Task OnGetAsync(CancellationToken cancellationToken)
    {
        Endpoints = await endpointService.GetAllAsync(cancellationToken);

        var enabled = await templateService.GetTemplatesAsync(cancellationToken);
        DefaultTemplateCount = enabled.Count;
        _enabledKeys = enabled.Select(t => t.TemplateKey).ToHashSet(StringComparer.OrdinalIgnoreCase);

        BaseUrl = $"{Request.Scheme}://{Request.Host}";
    }

    /// <summary>Number of templates the endpoint actually exposes (existing and enabled).</summary>
    public int ActiveTemplateCount(SharedEndpoint endpoint) =>
        endpoint.TemplateKeys.Count(_enabledKeys.Contains);

    public async Task<IActionResult> OnPostDeleteAsync(Guid id, CancellationToken cancellationToken)
    {
        try
        {
            await endpointService.DeleteAsync(id, cancellationToken);
            StatusMessage = "Endpoint deleted.";
        }
        catch (EndpointNotFoundException)
        {
            StatusMessage = "Endpoint was already removed.";
        }

        return RedirectToPage("/Endpoints/Index");
    }
}
