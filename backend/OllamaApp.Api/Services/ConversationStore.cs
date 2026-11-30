using OllamaApp.Api.Models;

namespace OllamaApp.Api.Services;

/// <summary>
/// Thread-safe in-memory storage for chat conversations.
/// Records are immutable; every change replaces the stored snapshot.
/// (Swap for a database later without touching the endpoints.)
/// </summary>
public sealed class ConversationStore
{
    public const string DefaultTitle = "Nowy czat";

    private readonly object _sync = new();
    private readonly Dictionary<Guid, ConversationDto> _items = new();

    public ConversationDto Create(string model, string? title, string systemPrompt)
    {
        var conversation = new ConversationDto(
            Id: Guid.NewGuid(),
            Title: string.IsNullOrWhiteSpace(title) ? DefaultTitle : title.Trim(),
            Model: model,
            SystemPrompt: systemPrompt,
            CreatedAt: DateTimeOffset.UtcNow,
            Messages: Array.Empty<ChatMessage>());

        lock (_sync) _items[conversation.Id] = conversation;
        return conversation;
    }

    public IReadOnlyList<ConversationSummaryDto> List()
    {
        lock (_sync)
        {
            return _items.Values
                .OrderByDescending(c => c.CreatedAt)
                .Select(c => new ConversationSummaryDto(c.Id, c.Title, c.Model, c.CreatedAt, c.Messages.Count))
                .ToList();
        }
    }

    public ConversationDto? Find(Guid id)
    {
        lock (_sync) return _items.GetValueOrDefault(id);
    }

    public bool Rename(Guid id, string title)
    {
        lock (_sync)
        {
            if (!_items.TryGetValue(id, out var conversation)) return false;
            _items[id] = conversation with { Title = title.Trim() };
            return true;
        }
    }

    public bool Delete(Guid id)
    {
        lock (_sync) return _items.Remove(id);
    }

    /// <summary>Stores a completed user/assistant exchange and auto-titles new conversations.</summary>
    public bool AppendExchange(Guid id, ChatMessage user, ChatMessage assistant)
    {
        lock (_sync)
        {
            if (!_items.TryGetValue(id, out var conversation)) return false;

            var title = conversation.Title;
            if (conversation.Messages.Count == 0 && title == DefaultTitle)
            {
                title = user.Content.Length > 40 ? user.Content[..40] + "…" : user.Content;
            }

            var messages = conversation.Messages.Append(user).Append(assistant).ToList();
            _items[id] = conversation with { Title = title, Messages = messages };
            return true;
        }
    }
}
