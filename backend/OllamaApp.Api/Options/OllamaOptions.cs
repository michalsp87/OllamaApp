namespace OllamaApp.Api.Options;

public sealed class OllamaOptions
{
    public const string SectionName = "Ollama";

    /// <summary>Base URL of the Ollama server (docker: http://ollama:11434).</summary>
    public string BaseUrl { get; set; } = "http://localhost:11434";

    /// <summary>Default model used when a conversation does not specify one.</summary>
    public string Model { get; set; } = "qwen2.5:0.5b";

    /// <summary>System prompt prepended to every new conversation.</summary>
    public string SystemPrompt { get; set; } = "You are a helpful assistant.";
}
