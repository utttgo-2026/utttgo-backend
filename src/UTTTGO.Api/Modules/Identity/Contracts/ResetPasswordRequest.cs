using System.Text.Json;
using System.Text.Json.Serialization;

namespace UTTTGO.Api.Modules.Identity.Contracts;

public sealed class ResetPasswordRequest
{
    public string? AccessToken { get; init; }
    public string? NewPassword { get; init; }

    [JsonExtensionData]
    public Dictionary<string, JsonElement>? UnknownFields { get; init; }
}
