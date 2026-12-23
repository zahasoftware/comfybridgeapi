using ComfyBridge.Domain.Models;

namespace ComfyBridge.Application.Contracts;

public interface ITemplateService
{
    /// <summary>Lists enabled templates only (public API surface).</summary>
    Task<IReadOnlyCollection<WorkflowTemplate>> GetTemplatesAsync(CancellationToken cancellationToken);

    /// <summary>Lists every template, including disabled ones (management UI).</summary>
    Task<IReadOnlyCollection<WorkflowTemplate>> GetAllTemplatesAsync(CancellationToken cancellationToken);

    Task<WorkflowTemplate> GetTemplateAsync(string name, string? version, CancellationToken cancellationToken, bool includeDisabled = false);

    Task<WorkflowTemplate> SaveTemplateAsync(WorkflowTemplate template, CancellationToken cancellationToken);

    Task DeleteTemplateAsync(string name, string version, CancellationToken cancellationToken);

    Task<WorkflowTemplate> RenameTemplateAsync(string name, string version, string newName, string newVersion, CancellationToken cancellationToken);
}