namespace OllamaApp.Api.Options;

/// <summary>
/// Google sign-in settings (section "Auth").
/// When <see cref="GoogleClientId"/> is empty, login is switched OFF (handy for local development).
/// </summary>
public sealed class AuthOptions
{
    public const string SectionName = "Auth";

    /// <summary>OAuth 2.0 Web Client ID from Google Cloud Console (…apps.googleusercontent.com).</summary>
    public string GoogleClientId { get; set; } = "";

    /// <summary>
    /// Google accounts allowed to use the chat. An empty list means nobody is allowed
    /// (being logged in with Google only proves someone has a Google account).
    /// </summary>
    public string[] AllowedEmails { get; set; } = [];

    public bool Enabled => !string.IsNullOrWhiteSpace(GoogleClientId);
}
