using RailReader.Core.Models;
using RailReader.Core.Services;

namespace RailMark.Services;

/// <summary>
/// Turns the <c>--vlm-*</c> flags of <c>--export</c> into the <see cref="VlmEndpointConfig"/>
/// the export pipeline takes. Core picks the client from <see cref="VlmEndpointConfig.Provider"/>:
/// OpenAI-compatible chat completions (OpenAI, Ollama, vLLM, …) or Anthropic's Messages API.
/// </summary>
internal static class VlmOptions
{
    /// <summary>Environment variables the Anthropic client reads credentials from when no key is given.</summary>
    internal static readonly string[] AnthropicCredentialVariables = ["ANTHROPIC_API_KEY", "ANTHROPIC_AUTH_TOKEN"];

    /// <summary>Parses a <c>--vlm-provider</c> value: <c>openai</c> (or <c>openai-compatible</c>) or <c>anthropic</c> (or <c>claude</c>).</summary>
    public static bool TryParseProvider(string value, out VlmProvider provider)
    {
        switch (value.Trim().ToLowerInvariant())
        {
            case "openai" or "openai-compatible":
                provider = VlmProvider.OpenAICompatible;
                return true;
            case "anthropic" or "claude":
                provider = VlmProvider.Anthropic;
                return true;
            default:
                provider = default;
                return false;
        }
    }

    /// <summary>
    /// Builds the VLM config, or returns an error naming what is missing. With no VLM flag at all
    /// there is no config and no error: the export simply runs without a VLM, as it always has.
    /// <paramref name="getEnv"/> defaults to <see cref="Environment.GetEnvironmentVariable(string)"/>.
    /// </summary>
    public static (VlmEndpointConfig? Config, string? Error) Build(
        VlmProvider? provider, string? endpoint, string? model, string? apiKey,
        Func<string, string?>? getEnv = null)
    {
        if (provider is null && endpoint is null && model is null && apiKey is null)
            return (null, null);

        getEnv ??= Environment.GetEnvironmentVariable;
        var config = new VlmEndpointConfig(Blank(endpoint), Blank(model), Blank(apiKey))
        {
            Provider = provider ?? VlmProvider.OpenAICompatible,
        };

        if (string.IsNullOrWhiteSpace(config.Model))
            return (null, "--vlm-model is required for VLM transcription (e.g. --vlm-model claude-sonnet-5-5)");

        if (config.Provider == VlmProvider.OpenAICompatible && config.Endpoint is null)
            return (null, "--vlm-endpoint is required with the openai provider (use --vlm-provider anthropic for Claude)");

        if (config.Provider == VlmProvider.Anthropic && config.ApiKey is null
            && AnthropicCredentialVariables.All(v => string.IsNullOrWhiteSpace(getEnv(v))))
            return (null, "the anthropic provider needs an API key: set ANTHROPIC_API_KEY (or ANTHROPIC_AUTH_TOKEN), or pass --vlm-api-key");

        return (config, null);
    }

    private static string? Blank(string? s) => string.IsNullOrWhiteSpace(s) ? null : s;
}
