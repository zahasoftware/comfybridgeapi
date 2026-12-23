using ComfyBridge.Domain.Models;

namespace ComfyBridge.Application.Contracts;

public interface IEndpointRepository
{
    Task<IReadOnlyList<SharedEndpoint>> GetAllAsync(CancellationToken cancellationToken);

    /// <summary>Replaces the whole endpoint collection atomically.</summary>
    Task SaveAllAsync(IReadOnlyCollection<SharedEndpoint> endpoints, CancellationToken cancellationToken);
}
