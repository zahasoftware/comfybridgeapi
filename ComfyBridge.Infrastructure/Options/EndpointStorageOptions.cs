namespace ComfyBridge.Infrastructure.Options;

public sealed class EndpointStorageOptions
{
    public const string SectionName = "EndpointStorage";

    /// <summary>JSON file holding the shared endpoints. Relative paths resolve against the app base directory.</summary>
    public string FilePath { get; init; } = "Endpoints/endpoints.json";
}
