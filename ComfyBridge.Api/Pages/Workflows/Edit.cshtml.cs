using System.Text.Json;
using System.Text.Json.Nodes;
using ComfyBridge.Application.Contracts;
using ComfyBridge.Application.Services;
using ComfyBridge.Domain.Exceptions;
using ComfyBridge.Domain.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace ComfyBridge.Api.Pages.Workflows;

public sealed class EditModel(
    ITemplateService templateService,
    IEndpointService endpointService,
    IWorkflowAnalyzer analyzer) : PageModel
{
    private static readonly JsonSerializerOptions PrettyJsonOptions = new() { WriteIndented = true };
    private static readonly string[] AllowedInputTypes =
    [
        "string",
        "image",
        "video",
        "file",
        "int",
        "integer",
        "float",
        "double",
        "number",
        "bool",
        "boolean"
    ];
    private static readonly HashSet<string> AllowedInputTypeSet = new(AllowedInputTypes, StringComparer.OrdinalIgnoreCase);

    [BindProperty]
    public string Name { get; set; } = string.Empty;

    [BindProperty]
    public string Version { get; set; } = "1.0";

    [BindProperty]
    public string? Category { get; set; } = string.Empty;

    [BindProperty]
    public string? Description { get; set; } = string.Empty;

    [BindProperty]
    public bool Enabled { get; set; } = true;

    [BindProperty]
    public string WorkflowJson { get; set; } = string.Empty;

    [BindProperty]
    public string OriginalKey { get; set; } = string.Empty;

    [BindProperty]
    public List<EditableInput> Inputs { get; set; } = [];

    [BindProperty]
    public List<Guid> SelectedEndpointIds { get; set; } = [];

    public IReadOnlyList<SharedEndpoint> AvailableEndpoints { get; private set; } = [];

    public override async Task OnPageHandlerExecutionAsync(PageHandlerExecutingContext context, PageHandlerExecutionDelegate next)
    {
        AvailableEndpoints = await endpointService.GetAllAsync(HttpContext.RequestAborted);
        await next();
    }

    public IReadOnlyCollection<string> AllowedInputTypesForUi => AllowedInputTypes;

    public IReadOnlyCollection<string> DetectedNodeTypes { get; private set; } = [];

    public string MappingJson { get; private set; } = "{\n  \"inputs\": {},\n  \"mapping\": {}\n}";

    public string? ErrorMessage { get; private set; }

    [TempData]
    public string? StatusMessage { get; set; }

    public async Task<IActionResult> OnGetAsync(string id, CancellationToken cancellationToken)
    {
        var key = Uri.UnescapeDataString(id);
        var split = key.Split(':', 2);
        if (split.Length != 2)
        {
            return NotFound("Template identifier is invalid.");
        }

        WorkflowTemplate template;
        try
        {
            template = await templateService.GetTemplateAsync(split[0], split[1], cancellationToken, includeDisabled: true);
        }
        catch (Exception)
        {
            return NotFound("Template not found.");
        }

        OriginalKey = id;
        Name = template.Name;
        Version = template.Version;
        Category = template.Category;
        Enabled = template.Enabled;
        WorkflowJson = template.Workflow.ToJsonString(new JsonSerializerOptions { WriteIndented = true });
        Description = !string.IsNullOrWhiteSpace(template.Description)
            ? template.Description
            : BuildDescriptionFromJson(WorkflowJson, template.Inputs);
        DetectedNodeTypes = ExtractNodeTypes(template.Workflow);
        SelectedEndpointIds = (await endpointService.GetEndpointsForTemplateAsync(template.TemplateKey, cancellationToken))
            .Select(e => e.Id)
            .ToList();
        Inputs = template.Mapping
            .Select(pair => new EditableInput
            {
                InputName = pair.Key,
                InputType = template.Inputs.TryGetValue(pair.Key, out var type) ? type : "string",
                NodeId = pair.Value.NodeId,
                NodeClass = pair.Value.NodeClass,
                NodeTitle = pair.Value.NodeTitle,
                NodeIndex = pair.Value.NodeIndex,
                Field = pair.Value.Field
            })
            .ToList();
        RefreshMappingJson();

        return Page();
    }

    public async Task<IActionResult> OnPostRegenerateAsync(CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(WorkflowJson))
        {
            ErrorMessage = "Workflow JSON is required to regenerate mapping.";
            return Page();
        }

        try
        {
            var result = await analyzer.AnalyzeAsync(WorkflowJson, cancellationToken, Name);

            var workflowNode = JsonNode.Parse(WorkflowJson)!;
            DetectedNodeTypes = ExtractNodeTypes(workflowNode);
            if (string.IsNullOrWhiteSpace(Category))
            {
                Category = result.Template.Category;
            }
            Description = result.Template.Description;

            Inputs = result.Template.Mapping
                .Select(pair => new EditableInput
                {
                    InputName = pair.Key,
                    InputType = result.Template.Inputs.TryGetValue(pair.Key, out var type) ? type : "string",
                    NodeId = pair.Value.NodeId,
                    NodeClass = pair.Value.NodeClass,
                    NodeTitle = pair.Value.NodeTitle,
                    NodeIndex = pair.Value.NodeIndex,
                    Field = pair.Value.Field
                })
                .ToList();
            RefreshMappingJson();
        }
        catch (Exception ex)
        {
            ErrorMessage = $"Failed to regenerate mapping: {ex.Message}";
            RehydrateDerivedState();
        }

        return Page();
    }

    public async Task<IActionResult> OnPostRegenerateAndSaveAsync(CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(Name))
        {
            ErrorMessage = "Template name is required.";
            RehydrateDerivedState();
            return Page();
        }

        try
        {
            var result = await analyzer.AnalyzeAsync(WorkflowJson, cancellationToken, Name);
            if (string.IsNullOrWhiteSpace(Category))
            {
                Category = result.Template.Category;
            }
            Description = result.Template.Description;
            Inputs = [.. result.Template.Mapping
                .Select(pair => new EditableInput
                {
                    InputName = pair.Key,
                    InputType = result.Template.Inputs.TryGetValue(pair.Key, out var type) ? type : "string",
                    NodeId = pair.Value.NodeId,
                    NodeClass = pair.Value.NodeClass,
                    NodeTitle = pair.Value.NodeTitle,
                    NodeIndex = pair.Value.NodeIndex,
                    Field = pair.Value.Field
                })];

            var template = BuildTemplateFromForm();
            await SaveEditedTemplateAsync(template, cancellationToken);

            DetectedNodeTypes = ExtractNodeTypes(template.Workflow);
            RefreshMappingJson();
            StatusMessage = "Mapping regenerated and saved.";
            return Page();
        }
        catch (Exception ex) when (ex is JsonException or InputValidationException)
        {
            ErrorMessage = $"Failed to regenerate and save mapping: {ex.Message}";
            RehydrateDerivedState();
            return Page();
        }
    }

    public async Task<IActionResult> OnPostSaveAsync(CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(Name))
        {
            ErrorMessage = "Template name is required.";
            RehydrateDerivedState();
            return Page();
        }

        try
        {
            var template = BuildTemplateFromForm();
            await SaveEditedTemplateAsync(template, cancellationToken);
            StatusMessage = "Template saved.";
        }
        catch (Exception ex) when (ex is JsonException or InputValidationException)
        {
            ErrorMessage = ex.Message;
            RehydrateDerivedState();
            return Page();
        }

        return Redirect("/workflows");
    }

    public sealed class EditableInput
    {
        public string InputName { get; init; } = string.Empty;

        public string InputType { get; init; } = "string";

        public string? NodeId { get; init; }

        public string? NodeClass { get; init; }

        public string? NodeTitle { get; init; }

        public int NodeIndex { get; init; }

        public string? Field { get; init; }
    }

    private WorkflowTemplate BuildTemplateFromForm()
    {
        var workflowNode = JsonNode.Parse(WorkflowJson) ?? throw new InputValidationException("Workflow JSON is required.");
        using var doc = JsonDocument.Parse(WorkflowJson);
        if (doc.RootElement.ValueKind != JsonValueKind.Object)
        {
            throw new InputValidationException("Workflow JSON must be an object.");
        }

        var inputs = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var mapping = new Dictionary<string, WorkflowInputMapping>(StringComparer.OrdinalIgnoreCase);

        foreach (var item in Inputs)
        {
            if (string.IsNullOrWhiteSpace(item.InputName))
            {
                continue;
            }

            var normalizedInputType = NormalizeAndValidateInputType(item.InputName, item.InputType);
            inputs[item.InputName] = normalizedInputType;
            mapping[item.InputName] = new WorkflowInputMapping
            {
                NodeId = item.NodeId,
                NodeClass = item.NodeClass,
                NodeTitle = item.NodeTitle,
                NodeIndex = item.NodeIndex,
                Field = item.Field
            };
        }

        var resolvedDescription = string.IsNullOrWhiteSpace(Description)
            ? WorkflowAnalyzerService.BuildDescription(doc.RootElement, inputs)
            : Description.Trim();

        return new WorkflowTemplate
        {
            Name = Name,
            Version = Version,
            Category = Category ?? string.Empty,
            Description = resolvedDescription,
            Enabled = Enabled,
            Workflow = workflowNode,
            Inputs = inputs,
            Mapping = mapping
        };
    }

    private async Task SaveEditedTemplateAsync(WorkflowTemplate template, CancellationToken cancellationToken)
    {
        var hadOriginal = TryParseTemplateKey(OriginalKey, out var originalName, out var originalVersion);
        var isRename = hadOriginal &&
            (!string.Equals(originalName, template.Name, StringComparison.OrdinalIgnoreCase)
            || !string.Equals(originalVersion, template.Version, StringComparison.OrdinalIgnoreCase));

        if (isRename)
        {
            try
            {
                _ = await templateService.GetTemplateAsync(template.Name, template.Version, cancellationToken, includeDisabled: true);
                throw new InputValidationException($"Template '{template.Name}:{template.Version}' already exists.");
            }
            catch (TemplateNotFoundException)
            {
                // Expected path: target key does not exist yet.
            }
        }

        await templateService.SaveTemplateAsync(template, cancellationToken);

        if (isRename)
        {
            await templateService.DeleteTemplateAsync(originalName!, originalVersion!, cancellationToken);
            OriginalKey = Uri.EscapeDataString(template.TemplateKey);
        }

        // After the rename-delete so the old key's references are gone and only the selection is kept.
        await endpointService.SetEndpointsForTemplateAsync(template.TemplateKey, SelectedEndpointIds, cancellationToken);
    }

    private static bool TryParseTemplateKey(string key, out string? name, out string? version)
    {
        name = null;
        version = null;

        if (string.IsNullOrWhiteSpace(key))
        {
            return false;
        }

        var decoded = Uri.UnescapeDataString(key);
        var parts = decoded.Split(':', 2);
        if (parts.Length != 2 || string.IsNullOrWhiteSpace(parts[0]) || string.IsNullOrWhiteSpace(parts[1]))
        {
            return false;
        }

        name = parts[0];
        version = parts[1];
        return true;
    }

    private void RehydrateDerivedState()
    {
        RefreshMappingJson();

        if (!string.IsNullOrWhiteSpace(WorkflowJson))
        {
            try
            {
                var node = JsonNode.Parse(WorkflowJson);
                if (node is not null)
                {
                    DetectedNodeTypes = ExtractNodeTypes(node);
                }
            }
            catch { /* ignore */ }
        }
    }

    private void RefreshMappingJson()
    {
        var inputs = new JsonObject();
        var mapping = new JsonObject();

        foreach (var item in Inputs.Where(item => !string.IsNullOrWhiteSpace(item.InputName)))
        {
            var normalizedInputType = string.IsNullOrWhiteSpace(item.InputType)
                ? "string"
                : item.InputType.Trim().ToLowerInvariant();
            inputs[item.InputName] = normalizedInputType;
            mapping[item.InputName] = new JsonObject
            {
                ["nodeId"] = item.NodeId,
                ["nodeClass"] = item.NodeClass,
                ["nodeTitle"] = item.NodeTitle,
                ["nodeIndex"] = item.NodeIndex,
                ["field"] = item.Field
            };
        }

        MappingJson = new JsonObject
        {
            ["description"] = Description ?? string.Empty,
            ["inputs"] = inputs,
            ["mapping"] = mapping
        }.ToJsonString(PrettyJsonOptions);
    }

    private static IReadOnlyCollection<string> ExtractNodeTypes(JsonNode workflow)
    {
        if (workflow is not JsonObject obj)
        {
            return [];
        }

        var rootNodes = obj
            .Select(pair => pair.Value)
            .OfType<JsonObject>();

        var nestedNodes = (obj["nodes"] as JsonArray)?
            .OfType<JsonObject>()
            ?? [];

        var values = rootNodes
            .Concat(nestedNodes)
            .Select(node => node["class_type"]?.GetValue<string>())
            .Where(value => !string.IsNullOrWhiteSpace(value))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(value => value, StringComparer.OrdinalIgnoreCase)
            .ToArray();

        return values!;
    }

    private static string NormalizeAndValidateInputType(string inputName, string? inputType)
    {
        var normalizedInputType = string.IsNullOrWhiteSpace(inputType)
            ? "string"
            : inputType.Trim().ToLowerInvariant();

        if (!AllowedInputTypeSet.Contains(normalizedInputType))
        {
            var allowed = string.Join(", ", AllowedInputTypes);
            throw new InputValidationException($"Input '{inputName}' has invalid type '{inputType}'. Allowed types: {allowed}.");
        }

        return normalizedInputType;
    }

    private static string BuildDescriptionFromJson(string workflowJson, IReadOnlyDictionary<string, string> inputs)
    {
        try
        {
            using var doc = JsonDocument.Parse(workflowJson);
            return WorkflowAnalyzerService.BuildDescription(doc.RootElement, inputs);
        }
        catch
        {
            return string.Empty;
        }
    }
}
