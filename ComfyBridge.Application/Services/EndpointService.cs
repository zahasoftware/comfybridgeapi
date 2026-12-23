using ComfyBridge.Application.Contracts;
using ComfyBridge.Domain.Exceptions;
using ComfyBridge.Domain.Models;

namespace ComfyBridge.Application.Services;

public sealed class EndpointService(
    IEndpointRepository endpointRepository,
    ITemplateRepository templateRepository) : IEndpointService
{
    // Serializes read-modify-write cycles over the single endpoints file.
    private readonly SemaphoreSlim _gate = new(1, 1);

    public async Task<IReadOnlyList<SharedEndpoint>> GetAllAsync(CancellationToken cancellationToken)
    {
        var all = await endpointRepository.GetAllAsync(cancellationToken);
        return all.OrderBy(e => e.Name, StringComparer.OrdinalIgnoreCase).ToList();
    }

    public async Task<SharedEndpoint> GetByIdAsync(Guid id, CancellationToken cancellationToken)
    {
        var all = await endpointRepository.GetAllAsync(cancellationToken);
        return all.FirstOrDefault(e => e.Id == id) ?? throw new EndpointNotFoundException(id.ToString());
    }

    public async Task<SharedEndpoint> CreateAsync(
        string name,
        string path,
        string? description,
        bool enabled,
        IEnumerable<string> templateKeys,
        CancellationToken cancellationToken)
    {
        var (cleanName, cleanPath) = ValidateIdentity(name, path);
        var keys = await CanonicalizeKeysAsync(templateKeys, cancellationToken);

        await _gate.WaitAsync(cancellationToken);
        try
        {
            var all = (await endpointRepository.GetAllAsync(cancellationToken)).ToList();
            EnsurePathAvailable(all, cleanPath, ignoreId: null);

            var endpoint = new SharedEndpoint
            {
                Name = cleanName,
                Path = cleanPath,
                Description = description?.Trim() ?? string.Empty,
                Enabled = enabled,
                TemplateKeys = keys
            };

            all.Add(endpoint);
            await endpointRepository.SaveAllAsync(all, cancellationToken);
            return endpoint;
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task<SharedEndpoint> UpdateAsync(
        Guid id,
        string name,
        string path,
        string? description,
        bool enabled,
        IEnumerable<string> templateKeys,
        CancellationToken cancellationToken)
    {
        var (cleanName, cleanPath) = ValidateIdentity(name, path);
        var keys = await CanonicalizeKeysAsync(templateKeys, cancellationToken);

        await _gate.WaitAsync(cancellationToken);
        try
        {
            var all = (await endpointRepository.GetAllAsync(cancellationToken)).ToList();
            var index = all.FindIndex(e => e.Id == id);
            if (index < 0)
            {
                throw new EndpointNotFoundException(id.ToString());
            }

            EnsurePathAvailable(all, cleanPath, ignoreId: id);

            var existing = all[index];
            var updated = new SharedEndpoint
            {
                Id = existing.Id,
                Name = cleanName,
                Path = cleanPath,
                Description = description?.Trim() ?? string.Empty,
                Enabled = enabled,
                TemplateKeys = keys,
                CreatedAt = existing.CreatedAt,
                UpdatedAt = DateTimeOffset.UtcNow
            };

            all[index] = updated;
            await endpointRepository.SaveAllAsync(all, cancellationToken);
            return updated;
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task DeleteAsync(Guid id, CancellationToken cancellationToken)
    {
        await _gate.WaitAsync(cancellationToken);
        try
        {
            var all = (await endpointRepository.GetAllAsync(cancellationToken)).ToList();
            if (all.RemoveAll(e => e.Id == id) == 0)
            {
                throw new EndpointNotFoundException(id.ToString());
            }

            await endpointRepository.SaveAllAsync(all, cancellationToken);
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task<IReadOnlyList<SharedEndpoint>> GetEndpointsForTemplateAsync(string templateKey, CancellationToken cancellationToken)
    {
        var all = await GetAllAsync(cancellationToken);
        return all.Where(e => ContainsKey(e.TemplateKeys, templateKey)).ToList();
    }

    public Task SetEndpointsForTemplateAsync(string templateKey, IEnumerable<Guid> endpointIds, CancellationToken cancellationToken)
    {
        var selected = endpointIds.ToHashSet();

        return MutateTemplateKeysAsync(endpoint =>
        {
            var has = ContainsKey(endpoint.TemplateKeys, templateKey);
            var shouldHave = selected.Contains(endpoint.Id);
            if (has == shouldHave)
            {
                return null;
            }

            var keys = endpoint.TemplateKeys.ToList();
            if (shouldHave)
            {
                keys.Add(templateKey);
            }
            else
            {
                keys.RemoveAll(k => KeyEquals(k, templateKey));
            }

            return keys;
        }, cancellationToken);
    }

    public Task RenameTemplateKeyAsync(string oldKey, string newKey, CancellationToken cancellationToken) =>
        MutateTemplateKeysAsync(endpoint =>
        {
            if (!ContainsKey(endpoint.TemplateKeys, oldKey))
            {
                return null;
            }

            var keys = endpoint.TemplateKeys.Where(k => !KeyEquals(k, oldKey) && !KeyEquals(k, newKey)).ToList();
            keys.Add(newKey);
            return keys;
        }, cancellationToken);

    public Task RemoveTemplateKeyAsync(string templateKey, CancellationToken cancellationToken) =>
        MutateTemplateKeysAsync(endpoint =>
            ContainsKey(endpoint.TemplateKeys, templateKey)
                ? endpoint.TemplateKeys.Where(k => !KeyEquals(k, templateKey)).ToList()
                : null,
            cancellationToken);

    public async Task<IReadOnlyCollection<WorkflowTemplate>> ResolveTemplatesAsync(string path, CancellationToken cancellationToken)
    {
        var normalized = EndpointPathRules.Normalize(path);
        var templates = await templateRepository.GetAllTemplatesAsync(cancellationToken);
        var enabled = templates.Where(t => t.Enabled);

        if (normalized == SharedEndpoint.DefaultPath)
        {
            return enabled.ToList();
        }

        var endpoint = (await endpointRepository.GetAllAsync(cancellationToken))
            .FirstOrDefault(e => e.Enabled && string.Equals(e.Path, normalized, StringComparison.OrdinalIgnoreCase))
            ?? throw new EndpointNotFoundException(normalized);

        // Keys pointing at deleted or disabled templates simply drop out.
        return enabled.Where(t => ContainsKey(endpoint.TemplateKeys, t.TemplateKey)).ToList();
    }

    public async Task<WorkflowTemplate> ResolveTemplateAsync(string path, string templateName, CancellationToken cancellationToken)
    {
        var templates = await ResolveTemplatesAsync(path, cancellationToken);

        return templates
            .Where(t => string.Equals(t.Name, templateName, StringComparison.OrdinalIgnoreCase))
            .OrderByDescending(t => ParseVersion(t.Version))
            .ThenByDescending(t => t.Version, StringComparer.OrdinalIgnoreCase)
            .FirstOrDefault()
            ?? throw new TemplateNotFoundException(templateName);
    }

    private async Task MutateTemplateKeysAsync(
        Func<SharedEndpoint, List<string>?> mutate,
        CancellationToken cancellationToken)
    {
        await _gate.WaitAsync(cancellationToken);
        try
        {
            var all = (await endpointRepository.GetAllAsync(cancellationToken)).ToList();
            var changed = false;

            for (var i = 0; i < all.Count; i++)
            {
                var newKeys = mutate(all[i]);
                if (newKeys is null)
                {
                    continue;
                }

                var current = all[i];
                all[i] = new SharedEndpoint
                {
                    Id = current.Id,
                    Name = current.Name,
                    Path = current.Path,
                    Description = current.Description,
                    Enabled = current.Enabled,
                    TemplateKeys = newKeys,
                    CreatedAt = current.CreatedAt,
                    UpdatedAt = DateTimeOffset.UtcNow
                };
                changed = true;
            }

            if (changed)
            {
                await endpointRepository.SaveAllAsync(all, cancellationToken);
            }
        }
        finally
        {
            _gate.Release();
        }
    }

    private async Task<List<string>> CanonicalizeKeysAsync(IEnumerable<string> templateKeys, CancellationToken cancellationToken)
    {
        var requested = templateKeys
            .Select(k => k?.Trim() ?? string.Empty)
            .Where(k => k.Length > 0)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        if (requested.Count == 0)
        {
            return [];
        }

        var existing = (await templateRepository.GetAllTemplatesAsync(cancellationToken))
            .ToDictionary(t => t.TemplateKey, t => t.TemplateKey, StringComparer.OrdinalIgnoreCase);

        var unknown = requested.Where(k => !existing.ContainsKey(k)).ToList();
        if (unknown.Count > 0)
        {
            throw new InputValidationException($"Unknown template(s): {string.Join(", ", unknown)}.");
        }

        return requested.Select(k => existing[k]).ToList();
    }

    private static (string Name, string Path) ValidateIdentity(string name, string path)
    {
        var cleanName = name?.Trim() ?? string.Empty;
        if (cleanName.Length == 0)
        {
            throw new InputValidationException("Endpoint name is required.");
        }

        var cleanPath = EndpointPathRules.Normalize(path);
        var error = EndpointPathRules.Validate(cleanPath);
        if (error is not null)
        {
            throw new InputValidationException(error);
        }

        return (cleanName, cleanPath);
    }

    private static void EnsurePathAvailable(IEnumerable<SharedEndpoint> all, string path, Guid? ignoreId)
    {
        if (all.Any(e => e.Id != ignoreId && string.Equals(e.Path, path, StringComparison.OrdinalIgnoreCase)))
        {
            throw new InputValidationException($"Path '{path}' is already used by another endpoint.");
        }
    }

    private static bool ContainsKey(IEnumerable<string> keys, string key) => keys.Any(k => KeyEquals(k, key));

    private static bool KeyEquals(string a, string b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);

    private static Version ParseVersion(string value) =>
        Version.TryParse(value, out var version) ? version : new Version(0, 0);
}
