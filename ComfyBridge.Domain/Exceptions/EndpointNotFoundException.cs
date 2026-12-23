namespace ComfyBridge.Domain.Exceptions;

public sealed class EndpointNotFoundException(string path)
    : Exception($"Endpoint '{path}' was not found.")
{
}
