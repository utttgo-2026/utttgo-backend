namespace UTTTGO.Api.Modules.Identity.Contracts;

public sealed class RefreshRequest
{
    public string? RefreshToken { get; set; }
    public Dictionary<string, System.Text.Json.JsonElement>? UnknownFields { get; set; }
}
