using Microsoft.AspNetCore.Mvc;
using OllamaApp.Api.Auth;
using OllamaApp.Api.Endpoints;
using OllamaApp.Api.Options;
using OllamaApp.Api.Services;

var builder = WebApplication.CreateBuilder(args);

builder.Services.Configure<OllamaOptions>(builder.Configuration.GetSection(OllamaOptions.SectionName));

// Typed HttpClient pointing at the Ollama container (or local Ollama).
builder.Services.AddHttpClient<IOllamaClient, OllamaClient>((sp, http) =>
{
    var options = sp.GetRequiredService<Microsoft.Extensions.Options.IOptions<OllamaOptions>>().Value;
    http.BaseAddress = new Uri(options.BaseUrl);
    http.Timeout = TimeSpan.FromMinutes(10); // CPU generation can be slow
});

builder.Services.AddSingleton<ConversationStore>();

// Google sign-in (ID token as Bearer JWT) + e-mail allow-list. Off when Auth:GoogleClientId is empty.
builder.Services.AddGoogleAuth(builder.Configuration);

builder.Services.AddCors(cors => cors.AddDefaultPolicy(policy => policy
    .WithOrigins(builder.Configuration.GetSection("Cors:Origins").Get<string[]>() ?? new[] { "http://localhost:5173" })
    .AllowAnyHeader()
    .AllowAnyMethod()));

var app = builder.Build();

app.UseCors();

app.UseAuthentication();
app.UseAuthorization();

var authOptions = app.Services.GetRequiredService<Microsoft.Extensions.Options.IOptions<AuthOptions>>().Value;
if (!authOptions.Enabled)
{
    app.Logger.LogWarning("Google login is DISABLED (Auth:GoogleClientId is empty) - the API is open to everyone. Use only locally.");
}
else if (authOptions.AllowedEmails.All(string.IsNullOrWhiteSpace))
{
    app.Logger.LogWarning("Auth:AllowedEmails is empty - every signed-in user will get 403 Forbidden.");
}

// Turn upstream (Ollama) connection failures into a clean 502 instead of a 500.
app.Use(async (context, next) =>
{
    try
    {
        await next(context);
    }
    catch (HttpRequestException ex) when (!context.Response.HasStarted)
    {
        context.Response.StatusCode = StatusCodes.Status502BadGateway;
        await context.Response.WriteAsJsonAsync(new ProblemDetails
        {
            Status = StatusCodes.Status502BadGateway,
            Title = "Ollama is unavailable",
            Detail = ex.Message
        });
    }
});

app.MapChatApi();

app.Run();
