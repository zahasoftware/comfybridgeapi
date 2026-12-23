using ComfyBridge.Application.Contracts;
using ComfyBridge.Domain.Exceptions;
using ComfyBridge.Domain.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace ComfyBridge.Api.Pages.Endpoints;

public sealed class EditModel(
    IEndpointService endpointService,
    ITemplateService templateService) : PageModel
{
    [BindProperty]
    public Guid? Id { get; set; }

    [BindProperty]
    public string Name { get; set; } = string.Empty;

    [BindProperty]
    public string Path { get; set; } = string.Empty;

    [BindProperty]
    public string? Description { get; set; }

    [BindProperty]
    public bool Enabled { get; set; } = true;

    [BindProperty]
    public List<string> SelectedTemplateKeys { get; set; } = [];

    public IReadOnlyCollection<WorkflowTemplate> AllTemplates { get; private set; } = [];

    public string BaseUrl { get; private set; } = string.Empty;

    public string? ErrorMessage { get; private set; }

    public bool IsNew => Id is null;

    public async Task<IActionResult> OnGetAsync(Guid? id, CancellationToken cancellationToken)
    {
        await LoadTemplatesAsync(cancellationToken);

        if (id is null)
        {
            return Page();
        }

        try
        {
            var endpoint = await endpointService.GetByIdAsync(id.Value, cancellationToken);
            Id = endpoint.Id;
            Name = endpoint.Name;
            Path = endpoint.Path;
            Description = endpoint.Description;
            Enabled = endpoint.Enabled;
            SelectedTemplateKeys = [.. endpoint.TemplateKeys];
        }
        catch (EndpointNotFoundException)
        {
            return NotFound("Endpoint not found.");
        }

        return Page();
    }

    public async Task<IActionResult> OnPostAsync(CancellationToken cancellationToken)
    {
        await LoadTemplatesAsync(cancellationToken);

        try
        {
            if (Id is null)
            {
                await endpointService.CreateAsync(Name, Path, Description, Enabled, SelectedTemplateKeys, cancellationToken);
            }
            else
            {
                await endpointService.UpdateAsync(Id.Value, Name, Path, Description, Enabled, SelectedTemplateKeys, cancellationToken);
            }
        }
        catch (InputValidationException ex)
        {
            ErrorMessage = ex.Message;
            return Page();
        }
        catch (EndpointNotFoundException)
        {
            return NotFound("Endpoint not found.");
        }

        TempData["StatusMessage"] = $"Endpoint '{Name.Trim()}' saved.";
        return RedirectToPage("/Endpoints/Index");
    }

    public bool IsSelected(WorkflowTemplate template) =>
        SelectedTemplateKeys.Contains(template.TemplateKey, StringComparer.OrdinalIgnoreCase);

    private async Task LoadTemplatesAsync(CancellationToken cancellationToken)
    {
        AllTemplates = await templateService.GetAllTemplatesAsync(cancellationToken);
        BaseUrl = $"{Request.Scheme}://{Request.Host}";
    }
}
