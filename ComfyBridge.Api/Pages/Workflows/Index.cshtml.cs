using ComfyBridge.Domain.Exceptions;
using ComfyBridge.Domain.Models;
using ComfyBridge.Application.Contracts;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace ComfyBridge.Api.Pages.Workflows;

public sealed class IndexModel(ITemplateService templateService) : PageModel
{
    public IReadOnlyCollection<WorkflowTemplate> Templates { get; private set; } = [];

    [TempData]
    public string? StatusMessage { get; set; }

    public async Task OnGetAsync(CancellationToken cancellationToken)
    {
        Templates = await templateService.GetAllTemplatesAsync(cancellationToken);
    }

    public async Task<IActionResult> OnPostDeleteAsync(string name, string version, CancellationToken cancellationToken)
    {
        await templateService.DeleteTemplateAsync(name, version, cancellationToken);
        StatusMessage = $"Template '{name}:{version}' deleted.";
        return RedirectToPage("/Workflows/Index");
    }

    public async Task<IActionResult> OnPostRenameAsync(
        string name,
        string version,
        string newName,
        string newVersion,
        CancellationToken cancellationToken)
    {
        try
        {
            var renamed = await templateService.RenameTemplateAsync(name, version, newName, newVersion, cancellationToken);
            return new JsonResult(new { name = renamed.Name, version = renamed.Version });
        }
        catch (InputValidationException ex)
        {
            return new JsonResult(new { error = ex.Message }) { StatusCode = StatusCodes.Status400BadRequest };
        }
        catch (TemplateNotFoundException ex)
        {
            return new JsonResult(new { error = ex.Message }) { StatusCode = StatusCodes.Status404NotFound };
        }
    }
}