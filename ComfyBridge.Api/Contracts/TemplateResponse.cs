namespace ComfyBridge.Api.Contracts;

public sealed class TemplateResponse
{
    public required string Name { get; init; }

    public required string Version { get; init; }

    public string Category { get; init; } = string.Empty;

    public string Description { get; init; } = string.Empty;

    public required IReadOnlyDictionary<string, string> Inputs { get; init; }

    public static TemplateResponse From(ComfyBridge.Domain.Models.WorkflowTemplate template) => new()
    {
        Name = template.Name,
        Version = template.Version,
        Category = template.Category,
        Description = template.Description,
        Inputs = template.Inputs
    };
}