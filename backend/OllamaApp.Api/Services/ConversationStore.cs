using OllamaApp.Api.Models;

namespace OllamaApp.Api.Services;

/// <summary>
/// Thread-safe in-memory storage for chat conversations, separated per owner (signed-in user's e-mail).
/// Records are immutable; every change replaces the stored snapshot.
/// (Swap for a database later without touching the endpoints.)
/// </summary>
public sealed class ConversationStore
{
    public const string DefaultTitle = "Nowy czat";

    private readonly object _sync = new();
    private readonly Dictionary<Guid, (string Owner, ConversationDto Conversation)> _items = new();

    public ConversationDto Create(string owner, string model, string? title, string systemPrompt)
    {
        var conversation = new ConversationDto(
            Id: Guid.NewGuid(),
            Title: string.IsNullOrWhiteSpace(title) ? DefaultTitle : title.Trim(),
            Model: model,
            SystemPrompt: systemPrompt,
            CreatedAt: DateTimeOffset.UtcNow,
            Messages: Array.Empty<ChatMessage>());

        lock (_sync) _items[conversation.Id] = (owner, conversation);
        return conversation;
    }

    public IReadOnlyList<ConversationSummaryDto> List(string owner)
    {
        lock (_sync)
        {
            return _items.Values
                .Where(i => i.Owner == owner)
                .Select(i => i.Conversation)
                .OrderByDescending(c => c.CreatedAt)
                .Select(c => new ConversationSummaryDto(c.Id, c.Title, c.Model, c.CreatedAt, c.Messages.Count))
                .ToList();
        }
    }

    public ConversationDto? Find(string owner, Guid id)
    {
        lock (_sync) return TryGet(owner, id, out var conversation) ? conversation : null;
    }

    public bool Rename(string owner, Guid id, string title)
    {
        lock (_sync)
        {
            if (!TryGet(owner, id, out var conversation)) return false;
            _items[id] = (owner, conversation with { Title = title.Trim() });
            return true;
        }
    }

    public bool Delete(string owner, Guid id)
    {
        lock (_sync) return TryGet(owner, id, out _) && _items.Remove(id);
    }

    /// <summary>Stores a completed user/assistant exchange and auto-titles new conversations.</summary>
    public bool AppendExchange(string owner, Guid id, ChatMessage user, ChatMessage assistant)
    {
        lock (_sync)
        {
            if (!TryGet(owner, id, out var conversation)) return false;

            var title = conversation.Title;
            if (conversation.Messages.Count == 0 && title == DefaultTitle)
            {
                title = user.Content.Length > 40 ? user.Content[..40] + "…" : user.Content;
            }

            var messages = conversation.Messages.Append(user).Append(assistant).ToList();
            _items[id] = (owner, conversation with { Title = title, Messages = messages });
            return true;
        }
    }

    /// <summary>Finds a conversation only if it belongs to <paramref name="owner"/>. Call inside the lock.</summary>
    private bool TryGet(string owner, Guid id, out ConversationDto conversation)
    {
        if (_items.TryGetValue(id, out var item) && item.Owner == owner)
        {
            conversation = item.Conversation;
            return true;
        }

        conversation = null!;
        return false;
    }
}
