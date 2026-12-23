using System.Text.Json.Nodes;
using ComfyBridge.Application.Contracts;
using ComfyBridge.Application.Services;
using ComfyBridge.Domain.Exceptions;
using ComfyBridge.Domain.Models;

namespace ComfyBridge.Tests;

public sealed class EndpointServiceTests
{
    private readonly FakeTemplateRepository _templates = new(
        Template("txt2img", "1.0"),
        Template("txt2img", "2.0"),
        Template("img2vid", "1.0"),
        Template("hidden", "1.0", enabled: false));

    private readonly FakeEndpointRepository _endpoints = new();
    private readonly EndpointService _service;

    public EndpointServiceTests()
    {
        _service = new EndpointService(_endpoints, _templates);
    }

    [Theory]
    [InlineData("partner-a", null)]
    [InlineData("a1", null)]
    [InlineData("a", "between")]
    [InlineData("-bad", "start")]
    [InlineData("has space", "lowercase")]
    [InlineData("a/b", "lowercase")]
    [InlineData("default", "reserved")]
    [InlineData("endpoints", "reserved")]
    public void PathRules_Validate(string path, string? expectedErrorFragment)
    {
        var error = EndpointPathRules.Validate(EndpointPathRules.Normalize(path));

        if (expectedErrorFragment is null)
        {
            Assert.Null(error);
        }
        else
        {
            Assert.Contains(expectedErrorFragment, error, StringComparison.OrdinalIgnoreCase);
        }
    }

    [Fact]
    public async Task Create_NormalizesPathAndRejectsDuplicates()
    {
        var created = await _service.CreateAsync("Partner A", "  Partner-A ", null, true, ["txt2img:1.0"], default);
        Assert.Equal("partner-a", created.Path);

        await Assert.ThrowsAsync<InputValidationException>(() =>
            _service.CreateAsync("Other", "PARTNER-A", null, true, [], default));
    }

    [Fact]
    public async Task Create_RejectsUnknownTemplate()
    {
        await Assert.ThrowsAsync<InputValidationException>(() =>
            _service.CreateAsync("X", "x-path", null, true, ["missing:1.0"], default));
    }

    [Fact]
    public async Task Resolve_DefaultReturnsAllEnabledTemplates()
    {
        var templates = await _service.ResolveTemplatesAsync("default", default);

        Assert.Equal(3, templates.Count);
        Assert.DoesNotContain(templates, t => t.Name == "hidden");
    }

    [Fact]
    public async Task Resolve_CustomEndpointReturnsOnlyItsEnabledTemplates()
    {
        await _service.CreateAsync("A", "only-img", null, true, ["img2vid:1.0", "hidden:1.0"], default);

        var templates = await _service.ResolveTemplatesAsync("only-img", default);

        Assert.Equal(["img2vid:1.0"], templates.Select(t => t.TemplateKey));
    }

    [Fact]
    public async Task Resolve_UnknownOrDisabledEndpointThrows()
    {
        await _service.CreateAsync("Off", "off-path", null, false, ["img2vid:1.0"], default);

        await Assert.ThrowsAsync<EndpointNotFoundException>(() => _service.ResolveTemplatesAsync("nope", default));
        await Assert.ThrowsAsync<EndpointNotFoundException>(() => _service.ResolveTemplatesAsync("off-path", default));
    }

    [Fact]
    public async Task ResolveTemplate_PicksLatestVersionInsideEndpointOnly()
    {
        await _service.CreateAsync("A", "ep-a", null, true, ["txt2img:1.0"], default);
        await _service.CreateAsync("B", "ep-b", null, true, ["txt2img:1.0", "txt2img:2.0"], default);

        Assert.Equal("1.0", (await _service.ResolveTemplateAsync("ep-a", "txt2img", default)).Version);
        Assert.Equal("2.0", (await _service.ResolveTemplateAsync("ep-b", "TXT2IMG", default)).Version);
        await Assert.ThrowsAsync<TemplateNotFoundException>(() => _service.ResolveTemplateAsync("ep-a", "img2vid", default));
    }

    [Fact]
    public async Task SetEndpointsForTemplate_SupportsManyToManyFromTemplateSide()
    {
        var a = await _service.CreateAsync("A", "ep-a", null, true, [], default);
        var b = await _service.CreateAsync("B", "ep-b", null, true, ["txt2img:1.0"], default);

        await _service.SetEndpointsForTemplateAsync("txt2img:1.0", [a.Id], default);

        Assert.Equal([a.Id], (await _service.GetEndpointsForTemplateAsync("txt2img:1.0", default)).Select(e => e.Id));
        Assert.Empty((await _service.GetByIdAsync(b.Id, default)).TemplateKeys);

        await _service.SetEndpointsForTemplateAsync("txt2img:1.0", [a.Id, b.Id], default);
        Assert.Equal(2, (await _service.GetEndpointsForTemplateAsync("txt2img:1.0", default)).Count);
    }

    [Fact]
    public async Task RenameAndRemoveTemplateKey_KeepEndpointsConsistent()
    {
        var a = await _service.CreateAsync("A", "ep-a", null, true, ["txt2img:1.0", "img2vid:1.0"], default);

        await _service.RenameTemplateKeyAsync("txt2img:1.0", "renamed:1.0", default);
        Assert.Contains("renamed:1.0", (await _service.GetByIdAsync(a.Id, default)).TemplateKeys);
        Assert.DoesNotContain("txt2img:1.0", (await _service.GetByIdAsync(a.Id, default)).TemplateKeys);

        await _service.RemoveTemplateKeyAsync("IMG2VID:1.0", default);
        Assert.Equal(["renamed:1.0"], (await _service.GetByIdAsync(a.Id, default)).TemplateKeys);
    }

    [Fact]
    public async Task Update_AllowsKeepingOwnPathAndPersistsChanges()
    {
        var a = await _service.CreateAsync("A", "ep-a", null, true, [], default);

        var updated = await _service.UpdateAsync(a.Id, "A2", "ep-a", "desc", true, ["img2vid:1.0"], default);

        Assert.Equal("A2", updated.Name);
        Assert.Equal(a.CreatedAt, updated.CreatedAt);
        Assert.Equal(["img2vid:1.0"], (await _service.GetByIdAsync(a.Id, default)).TemplateKeys);
    }

    [Fact]
    public async Task Delete_RemovesEndpoint()
    {
        var a = await _service.CreateAsync("A", "ep-a", null, true, [], default);

        await _service.DeleteAsync(a.Id, default);

        Assert.Empty(await _service.GetAllAsync(default));
        await Assert.ThrowsAsync<EndpointNotFoundException>(() => _service.DeleteAsync(a.Id, default));
    }

    private static WorkflowTemplate Template(string name, string version, bool enabled = true) => new()
    {
        Name = name,
        Version = version,
        Enabled = enabled,
        Inputs = [],
        Mapping = [],
        Workflow = new JsonObject()
    };

    private sealed class FakeTemplateRepository(params WorkflowTemplate[] templates) : ITemplateRepository
    {
        public Task<IReadOnlyCollection<WorkflowTemplate>> GetAllTemplatesAsync(CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyCollection<WorkflowTemplate>>(templates);

        public Task<WorkflowTemplate?> GetTemplateAsync(string name, string? version, CancellationToken cancellationToken, bool includeDisabled = false) =>
            throw new NotSupportedException();

        public Task SaveTemplateAsync(WorkflowTemplate template, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task DeleteTemplateAsync(string name, string version, CancellationToken cancellationToken) =>
            throw new NotSupportedException();
    }
}

internal sealed class FakeEndpointRepository : IEndpointRepository
{
    private List<SharedEndpoint> _items = [];

    public Task<IReadOnlyList<SharedEndpoint>> GetAllAsync(CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<SharedEndpoint>>(_items.ToList());

    public Task SaveAllAsync(IReadOnlyCollection<SharedEndpoint> endpoints, CancellationToken cancellationToken)
    {
        _items = endpoints.ToList();
        return Task.CompletedTask;
    }
}
