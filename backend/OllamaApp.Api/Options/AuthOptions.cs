namespace OllamaApp.Api.Options;

public sealed class AuthOptions
{
    public const string SectionName = "Auth";

    public bool Enabled { get; set; } = true;

    public string GoogleClientId { get; set; } = "";

    public string GoogleClientSecret { get; set; } = "";

    /// <summary>
    /// Google accounts allowed to use the chat. An empty list means nobody is allowed
    /// </summary>
    public string[] AllowedEmails { get; set; } = [];
}
