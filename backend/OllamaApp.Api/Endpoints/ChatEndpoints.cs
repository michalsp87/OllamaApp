using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using OllamaApp.Api.Auth;
using OllamaApp.Api.Models;
using OllamaApp.Api.Options;
using OllamaApp.Api.Services;

namespace OllamaApp.Api.Endpoints;

public static class ChatEndpoints
{
    public static IEndpointRouteBuilder MapChatApi(this IEndpointRouteBuilder app)
    {
        // Public endpoints: status + what the frontend needs to show the Google login button.
        var open = app.MapGroup("/api").WithTags("Public").AllowAnonymous();

        open.MapGet("/auth/config", (IOptions<AuthOptions> auth) =>
            Results.Ok(new AuthConfigResponse(auth.Value.Enabled, auth.Value.GoogleClientId)));

        // Everything else requires a signed-in Google account from Auth:AllowedEmails.
        var api = app.MapGroup("/api").WithTags("Chat").RequireAuthorization(GoogleAuth.AllowedUserPolicy);

        api.MapGet("/me", (ClaimsPrincipal user) => Results.Ok(new MeResponse(
            GoogleAuth.OwnerOf(user),
            user.FindFirst("name")?.Value,
            user.FindFirst("picture")?.Value)));

        // ---------- Status & models ----------

        open.MapGet("/health", async (IOllamaClient ollama, IOptions<OllamaOptions> options, CancellationToken ct) =>
        {
            var reachable = await ollama.IsReachableAsync(ct);
            var o = options.Value;
            return Results.Ok(new HealthResponse(
                reachable ? "ok" : "degraded", reachable, o.BaseUrl, o.Model));
        });

        api.MapGet("/models", async (IOllamaClient ollama, CancellationToken ct) =>
            Results.Ok(await ollama.ListModelsAsync(ct)));

        // ---------- Conversations ----------

        api.MapGet("/conversations", (ClaimsPrincipal user, ConversationStore store) =>
            Results.Ok(store.List(GoogleAuth.OwnerOf(user))));

        api.MapPost("/conversations", (
            CreateConversationRequest? body,
            ClaimsPrincipal user,
            ConversationStore store,
            IOptions<OllamaOptions> options) =>
        {
            var o = options.Value;
            var model = string.IsNullOrWhiteSpace(body?.Model) ? o.Model : body!.Model!.Trim();
            var systemPrompt = body?.SystemPrompt ?? o.SystemPrompt;

            var conversation = store.Create(GoogleAuth.OwnerOf(user), model, body?.Title, systemPrompt);
            return Results.Created($"/api/conversations/{conversation.Id}", conversation);
        });

        api.MapGet("/conversations/{id:guid}", (Guid id, ClaimsPrincipal user, ConversationStore store) =>
            store.Find(GoogleAuth.OwnerOf(user), id) is { } conversation ? Results.Ok(conversation) : Results.NotFound());

        api.MapPatch("/conversations/{id:guid}", (Guid id, RenameConversationRequest body, ClaimsPrincipal user, ConversationStore store) =>
        {
            if (string.IsNullOrWhiteSpace(body.Title))
                return Results.BadRequest(new ProblemDetails { Title = "Title is required." });

            return store.Rename(GoogleAuth.OwnerOf(user), id, body.Title) ? Results.NoContent() : Results.NotFound();
        });

        api.MapDelete("/conversations/{id:guid}", (Guid id, ClaimsPrincipal user, ConversationStore store) =>
            store.Delete(GoogleAuth.OwnerOf(user), id) ? Results.NoContent() : Results.NotFound());

        // ---------- Messages ----------

        // Non-streaming: waits for the full answer, returns both messages.
        api.MapPost("/conversations/{id:guid}/messages", async Task<IResult> (
            Guid id,
            SendMessageRequest body,
            ClaimsPrincipal principal,
            ConversationStore store,
            IOllamaClient ollama,
            CancellationToken ct) =>
        {
            var content = body.Content?.Trim();
            if (string.IsNullOrEmpty(content))
                return Results.BadRequest(new ProblemDetails { Title = "Content is required." });

            var owner = GoogleAuth.OwnerOf(principal);
            var conversation = store.Find(owner, id);
            if (conversation is null) return Results.NotFound();

            var user = NewMessage("user", content);
            var reply = await ollama.ChatAsync(conversation.Model, BuildContext(conversation, user), ct);
            var assistant = NewMessage("assistant", reply);

            store.AppendExchange(owner, id, user, assistant);
            return Results.Ok(new SendMessageResponse(user, assistant));
        });

        // Streaming: writes the answer as plain-text chunks while Ollama generates it.
        api.MapPost("/conversations/{id:guid}/messages/stream", async Task<IResult> (
            Guid id,
            SendMessageRequest body,
            ClaimsPrincipal principal,
            HttpContext http,
            ConversationStore store,
            IOllamaClient ollama,
            CancellationToken ct) =>
        {
            var content = body.Content?.Trim();
            if (string.IsNullOrEmpty(content))
                return Results.BadRequest(new ProblemDetails { Title = "Content is required." });

            var owner = GoogleAuth.OwnerOf(principal);
            var conversation = store.Find(owner, id);
            if (conversation is null) return Results.NotFound();

            var user = NewMessage("user", content);
            var context = BuildContext(conversation, user);

            await using var chunks = ollama.ChatStreamAsync(conversation.Model, context, ct).GetAsyncEnumerator(ct);

            // Fetch the first chunk BEFORE committing to a 200 response, so upstream errors still become 502.
            var hasChunk = await chunks.MoveNextAsync();

            http.Response.ContentType = "text/plain; charset=utf-8";
            http.Response.Headers.CacheControl = "no-cache";
            http.Response.Headers["X-Accel-Buffering"] = "no";

            var fullReply = new System.Text.StringBuilder();
            while (hasChunk)
            {
                var text = chunks.Current;
                fullReply.Append(text);
                await http.Response.WriteAsync(text, ct);
                await http.Response.Body.FlushAsync(ct);
                hasChunk = await chunks.MoveNextAsync();
            }

            store.AppendExchange(owner, id, user, NewMessage("assistant", fullReply.ToString()));
            return Results.Empty;
        });

        return app;
    }

    private static ChatMessage NewMessage(string role, string content) =>
        new(Guid.NewGuid(), role, content, DateTimeOffset.UtcNow);

    /// <summary>System prompt + stored history + the pending user message.</summary>
    private static List<ChatMessage> BuildContext(ConversationDto conversation, ChatMessage pending)
    {
        var context = new List<ChatMessage>();

        if (!string.IsNullOrWhiteSpace(conversation.SystemPrompt))
            context.Add(NewMessage("system", conversation.SystemPrompt));

        context.AddRange(conversation.Messages);
        context.Add(pending);
        return context;
    }
}
