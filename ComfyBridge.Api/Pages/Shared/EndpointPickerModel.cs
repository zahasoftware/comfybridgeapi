using ComfyBridge.Domain.Models;

namespace ComfyBridge.Api.Pages.Shared;

public sealed record EndpointPickerModel(
    IReadOnlyCollection<SharedEndpoint> Endpoints,
    IReadOnlyCollection<Guid> Selected);
