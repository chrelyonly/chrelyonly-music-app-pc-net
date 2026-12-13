using System.Text.Json.Serialization;

namespace chrelyonly_music_app_pc_net.Models;

public sealed class UserProfile
{
    public string Id { get; set; } = string.Empty;
    public string UserId { get; set; } = string.Empty;
    public string Nickname { get; set; } = string.Empty;
    public string Sign { get; set; } = string.Empty;
    public string StrawberryId { get; set; } = string.Empty;
    public string UserAccount { get; set; } = string.Empty;
    public string Avatar { get; set; } = string.Empty;
    public DateTimeOffset? TokenExpiresAt { get; set; }
    [JsonIgnore] public string AccessToken { get; set; } = string.Empty;
    [JsonIgnore] public string RefreshToken { get; set; } = string.Empty;
    public string TokenExpiresAtText => TokenExpiresAt is { } expiry
        ? expiry <= DateTimeOffset.Now
            ? $"访问令牌已于 {expiry.LocalDateTime:yyyy-MM-dd HH:mm:ss} 过期"
            : $"访问令牌有效至：{expiry.LocalDateTime:yyyy-MM-dd HH:mm:ss}"
        : "访问令牌有效期：未知";
}
