namespace OllamaApp.Api.Options;

public sealed class AuthOptions
{
    public const string SectionName = "Auth";

    public string GoogleClientId { get; set; } = "";

    public string GoogleClientSecret { get; set; } = "";

    /// <summary>
    /// Google accounts allowed to use the chat. An empty list means nobody is allowed
    /// (being logged in with Google only proves someone has a Google account).
    /// </summary>
    public string[] AllowedEmails { get; set; } = [];

    public bool Enabled => !string.IsNullOrWhiteSpace(GoogleClientId);
}
