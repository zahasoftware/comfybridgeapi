using ComfyBridge.Domain.Models;

namespace ComfyBridge.Application.Contracts;

public interface IEndpointService
{
    Task<IReadOnlyList<SharedEndpoint>> GetAllAsync(CancellationToken cancellationToken);

    Task<SharedEndpoint> GetByIdAsync(Guid id, CancellationToken cancellationToken);

    Task<SharedEndpoint> CreateAsync(
        string name,
        string path,
        string? description,
        bool enabled,
        IEnumerable<string> templateKeys,
        CancellationToken cancellationToken);

    Task<SharedEndpoint> UpdateAsync(
        Guid id,
        string name,
        string path,
        string? description,
        bool enabled,
        IEnumerable<string> templateKeys,
        CancellationToken cancellationToken);

    Task DeleteAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>Endpoints that currently include the given template key.</summary>
    Task<IReadOnlyList<SharedEndpoint>> GetEndpointsForTemplateAsync(string templateKey, CancellationToken cancellationToken);

    /// <summary>Makes the template a member of exactly the given endpoints (and removes it from all others).</summary>
    Task SetEndpointsForTemplateAsync(string templateKey, IEnumerable<Guid> endpointIds, CancellationToken cancellationToken);

    Task RenameTemplateKeyAsync(string oldKey, string newKey, CancellationToken cancellationToken);

    Task RemoveTemplateKeyAsync(string templateKey, CancellationToken cancellationToken);

    /// <summary>
    /// Enabled templates reachable through a public path. "default" returns every enabled template.
    /// Throws <see cref="Domain.Exceptions.EndpointNotFoundException"/> for unknown or disabled endpoints.
    /// </summary>
    Task<IReadOnlyCollection<WorkflowTemplate>> ResolveTemplatesAsync(string path, CancellationToken cancellationToken);

    /// <summary>Latest version of the named template inside the endpoint; throws when it is not exposed there.</summary>
    Task<WorkflowTemplate> ResolveTemplateAsync(string path, string templateName, CancellationToken cancellationToken);
}
