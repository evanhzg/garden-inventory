/*---------------------------------------------------------------------------------------------
 *  Garden fork (R9): response model for GET /api/loadouts/{steamid}.json.
 *--------------------------------------------------------------------------------------------*/

using System.Text.Json.Serialization;

namespace InventorySimulator;

public class LoadoutsResponse
{
    [JsonPropertyName("loadouts")]
    public List<LoadoutInfo> Loadouts { get; set; } = [];
}

public class LoadoutInfo
{
    [JsonPropertyName("id")]
    public string Id { get; set; } = "";

    [JsonPropertyName("name")]
    public string Name { get; set; } = "";

    [JsonPropertyName("active")]
    public bool Active { get; set; }
}
