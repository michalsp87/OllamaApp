using System.Net.Http.Json;
using System.Runtime.CompilerServices;
using System.Text.Json;
using OllamaApp.Api.Models;

namespace OllamaApp.Api.Services;

public interface IOllamaClient
{
    Task<bool> IsReachableAsync(CancellationToken ct);
    Task<IReadOnlyList<string>> ListModelsAsync(CancellationToken ct);
    Task<string> ChatAsync(string model, IReadOnlyList<ChatMessage> messages, CancellationToken ct);
    IAsyncEnumerable<string> ChatStreamAsync(string model, IReadOnlyList<ChatMessage> messages, CancellationToken ct);
}

/// <summary>Thin wrapper around the Ollama REST API (https://github.com/ollama/ollama/blob/main/docs/api.md).</summary>
public sealed class OllamaClient(HttpClient http) : IOllamaClient
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public async Task<bool> IsReachableAsync(CancellationToken ct)
    {
        try
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
            timeout.CancelAfter(TimeSpan.FromSeconds(3));
            using var response = await http.GetAsync("/api/version", timeout.Token);
            return response.IsSuccessStatusCode;
        }
        catch (HttpRequestException)
        {
            return false;
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            return false; // timed out
        }
    }

    public async Task<IReadOnlyList<string>> ListModelsAsync(CancellationToken ct)
    {
        var tags = await http.GetFromJsonAsync<OllamaTagsResponse>("/api/tags", JsonOptions, ct);
        return tags?.Models?.Select(m => m.Name).ToList() ?? [];
    }

    public async Task<string> ChatAsync(string model, IReadOnlyList<ChatMessage> messages, CancellationToken ct)
    {
        using var response = await http.PostAsJsonAsync(
            "/api/chat", BuildRequest(model, messages, stream: false), JsonOptions, ct);
        response.EnsureSuccessStatusCode();

        var result = await response.Content.ReadFromJsonAsync<OllamaChatChunk>(JsonOptions, ct);
        return result?.Message?.Content ?? string.Empty;
    }

    public async IAsyncEnumerable<string> ChatStreamAsync(
        string model,
        IReadOnlyList<ChatMessage> messages,
        [EnumeratorCancellation] CancellationToken ct)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/chat")
        {
            Content = JsonContent.Create(BuildRequest(model, messages, stream: true), options: JsonOptions)
        };

        using var response = await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, ct);
        response.EnsureSuccessStatusCode();

        // Ollama streams newline-delimited JSON objects.
        await using var body = await response.Content.ReadAsStreamAsync(ct);
        using var reader = new StreamReader(body);

        while (await reader.ReadLineAsync(ct) is { } line)
        {
            if (string.IsNullOrWhiteSpace(line)) continue;

            var chunk = JsonSerializer.Deserialize<OllamaChatChunk>(line, JsonOptions);
            if (chunk?.Message?.Content is { Length: > 0 } text)
            {
                yield return text;
            }

            if (chunk?.Done == true) yield break;
        }
    }

    private static OllamaChatRequest BuildRequest(string model, IReadOnlyList<ChatMessage> messages, bool stream) =>
        new(model, messages.Select(m => new OllamaMessage(m.Role, m.Content)).ToList(), stream);
}

// ---- Ollama wire format ----

internal sealed record OllamaChatRequest(string Model, IReadOnlyList<OllamaMessage> Messages, bool Stream);

internal sealed record OllamaMessage(string Role, string Content);

internal sealed record OllamaChatChunk(OllamaMessage? Message, bool Done);

internal sealed record OllamaTagsResponse(IReadOnlyList<OllamaModelInfo>? Models);

internal sealed record OllamaModelInfo(string Name);
