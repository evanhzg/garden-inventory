/*---------------------------------------------------------------------------------------------
 *  Garden fork: request/response models for the /loadout command.
 *--------------------------------------------------------------------------------------------*/

using System.Text.Json.Serialization;

namespace InventorySimulator;

public class SelectLoadoutRequest
{
    [JsonPropertyName("apiKey")]
    public required string ApiKey { get; set; }

    [JsonPropertyName("userId")]
    public required string UserId { get; set; }

    [JsonPropertyName("loadoutName")]
    public required string LoadoutName { get; set; }
}

public class BorrowRequest
{
    [JsonPropertyName("apiKey")]
    public required string ApiKey { get; set; }

    [JsonPropertyName("userId")]
    public required string UserId { get; set; }

    [JsonPropertyName("key")]
    public required string Key { get; set; }
}

public class SelectLoadoutResponse
{
    [JsonPropertyName("ok")]
    public bool Ok { get; set; }

    [JsonPropertyName("loadout")]
    public string? Loadout { get; set; }

    [JsonPropertyName("error")]
    public string? Error { get; set; }

    [JsonPropertyName("available")]
    public List<string>? Available { get; set; }
}
