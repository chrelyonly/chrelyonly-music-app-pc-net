namespace chrelyonly_music_app_pc_net.Models;

/// <summary>Private reusable credential payload; never bind or serialize this as a public profile.</summary>
public sealed class AuthSession
{
    public UserProfile Profile { get; set; } = new();
    public string AccessToken { get; set; } = string.Empty;
    public string RefreshToken { get; set; } = string.Empty;
}
