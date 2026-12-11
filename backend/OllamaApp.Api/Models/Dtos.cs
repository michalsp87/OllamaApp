namespace OllamaApp.Api.Models;

// ---- Domain / API models (what the React frontend sees) ----

public sealed record ChatMessage(Guid Id, string Role, string Content, DateTimeOffset CreatedAt);

public sealed record ConversationDto(
    Guid Id,
    string Title,
    string Model,
    string SystemPrompt,
    DateTimeOffset CreatedAt,
    IReadOnlyList<ChatMessage> Messages);

public sealed record ConversationSummaryDto(
    Guid Id,
    string Title,
    string Model,
    DateTimeOffset CreatedAt,
    int MessageCount);

// ---- Requests ----

public sealed record CreateConversationRequest(string? Title, string? Model, string? SystemPrompt);

public sealed record RenameConversationRequest(string Title);

public sealed record SendMessageRequest(string? Content);

// ---- Responses ----

public sealed record SendMessageResponse(ChatMessage UserMessage, ChatMessage AssistantMessage);

public sealed record HealthResponse(string Status, bool OllamaReachable, string OllamaUrl, string DefaultModel);

public sealed record AuthConfigResponse(bool Enabled, string GoogleClientId);

public sealed record MeResponse(string Email, string? Name, string? Picture);
