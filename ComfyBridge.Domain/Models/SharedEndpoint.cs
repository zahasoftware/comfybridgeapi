namespace ComfyBridge.Domain.Models;

/// <summary>
/// A user-defined public path that exposes a chosen subset of workflow templates.
/// Templates are referenced by <see cref="WorkflowTemplate.TemplateKey"/> ("Name:Version").
/// </summary>
public sealed class SharedEndpoint
{
    /// <summary>Reserved path that always exposes every enabled template.</summary>
    public const string DefaultPath = "default";

    public Guid Id { get; init; } = Guid.NewGuid();

    public required string Name { get; init; }

    /// <summary>URL slug used in /api/v1/endpoints/{path}/...; unique, lowercase.</summary>
    public required string Path { get; init; }

    public string Description { get; init; } = string.Empty;

    public bool Enabled { get; init; } = true;

    public List<string> TemplateKeys { get; init; } = [];

    public DateTimeOffset CreatedAt { get; init; } = DateTimeOffset.UtcNow;

    public DateTimeOffset UpdatedAt { get; init; } = DateTimeOffset.UtcNow;
}
