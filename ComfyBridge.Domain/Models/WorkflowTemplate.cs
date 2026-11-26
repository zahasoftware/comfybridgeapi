using System.Text.Json.Nodes;

namespace ComfyBridge.Domain.Models;

public sealed class WorkflowTemplate
{
    public required string Name { get; init; }

    public required string Version { get; init; }

    /// <summary>
    /// Workflow category used as the first segment of the dynamic run endpoint,
    /// e.g. "text2image", "text2video", "image2image".  Defaults to empty string.
    /// </summary>
    public string Category { get; init; } = string.Empty;

    /// <summary>
    /// Human and agent-readable description explaining what this workflow template is used for.
    /// </summary>
    public string Description { get; init; } = string.Empty;

    /// <summary>
    /// When false the template is hidden from the public API and cannot be run.
    /// </summary>
    public bool Enabled { get; init; } = true;

    public required Dictionary<string, string> Inputs { get; init; }

    public required Dictionary<string, WorkflowInputMapping> Mapping { get; init; }

    public required JsonNode Workflow { get; init; }

    public JsonObject? ExampleRequest { get; set; }

    public string TemplateKey => $"{Name}:{Version}";
}