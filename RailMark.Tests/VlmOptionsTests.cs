using RailMark.Services;
using RailReader.Core.Models;

namespace RailMark.Tests;

public class VlmOptionsTests
{
    private static string? NoEnv(string _) => null;

    [Theory]
    [InlineData("openai", VlmProvider.OpenAICompatible)]
    [InlineData("OpenAI-Compatible", VlmProvider.OpenAICompatible)]
    [InlineData("anthropic", VlmProvider.Anthropic)]
    [InlineData("Claude", VlmProvider.Anthropic)]
    public void ParsesProviderNames(string value, VlmProvider expected)
    {
        Assert.True(VlmOptions.TryParseProvider(value, out var provider));
        Assert.Equal(expected, provider);
    }

    [Fact]
    public void RejectsUnknownProvider() =>
        Assert.False(VlmOptions.TryParseProvider("gemini", out _));

    [Fact]
    public void NoFlagsMeansNoVlmAndNoError()
    {
        var (config, error) = VlmOptions.Build(null, null, null, null, NoEnv);
        Assert.Null(config);
        Assert.Null(error);
    }

    [Fact]
    public void OpenAiIsTheDefaultProvider()
    {
        var (config, error) = VlmOptions.Build(null, "http://localhost:11434/v1", "qwen2.5vl", null, NoEnv);
        Assert.Null(error);
        Assert.Equal(VlmProvider.OpenAICompatible, config!.Provider);
        Assert.True(config.IsConfigured);
    }

    [Fact]
    public void OpenAiNeedsAnEndpoint()
    {
        var (config, error) = VlmOptions.Build(null, null, "qwen2.5vl", null, NoEnv);
        Assert.Null(config);
        Assert.Contains("--vlm-endpoint", error);
    }

    [Fact]
    public void ModelIsRequired()
    {
        var (config, error) = VlmOptions.Build(VlmProvider.Anthropic, null, "  ", "key", NoEnv);
        Assert.Null(config);
        Assert.Contains("--vlm-model", error);
    }

    [Fact]
    public void AnthropicNeedsNoEndpointWithAKey()
    {
        var (config, error) = VlmOptions.Build(VlmProvider.Anthropic, null, "claude-sonnet-5-5", "sk-ant-x", NoEnv);
        Assert.Null(error);
        Assert.Equal(VlmProvider.Anthropic, config!.Provider);
        Assert.Null(config.Endpoint);
        Assert.Equal("sk-ant-x", config.ApiKey);
        Assert.True(config.IsConfigured);
    }

    [Theory]
    [InlineData("ANTHROPIC_API_KEY")]
    [InlineData("ANTHROPIC_AUTH_TOKEN")]
    public void AnthropicKeyMayComeFromTheEnvironment(string variable)
    {
        var (config, error) = VlmOptions.Build(VlmProvider.Anthropic, null, "claude-sonnet-5-5", null,
            name => name == variable ? "secret" : null);
        Assert.Null(error);
        Assert.Null(config!.ApiKey); // left for the client to read, not copied into the config
    }

    [Fact]
    public void AnthropicWithoutAnyCredentialIsAnError()
    {
        var (config, error) = VlmOptions.Build(VlmProvider.Anthropic, null, "claude-sonnet-5-5", null, NoEnv);
        Assert.Null(config);
        Assert.Contains("ANTHROPIC_API_KEY", error);
    }

    [Fact]
    public void AnthropicKeepsACustomBaseUrl()
    {
        var (config, _) = VlmOptions.Build(VlmProvider.Anthropic, "https://gateway.example/anthropic", "claude-sonnet-5-5", "k", NoEnv);
        Assert.Equal("https://gateway.example/anthropic", config!.Endpoint);
    }
}
