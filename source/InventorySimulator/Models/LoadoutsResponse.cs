/*---------------------------------------------------------------------------------------------
 *  Garden fork (R9): response model for GET /api/loadouts/{steamid}.json.
 *--------------------------------------------------------------------------------------------*/

using System.Text.Json.Serialization;

namespace InventorySimulator;

public class LoadoutsResponse
{
    [JsonPropertyName("loadouts")]
    public List<LoadoutInfo> Loadouts { get; set; } = [];

    /// <summary>
    /// The running season's name, or null between seasons.
    ///
    /// Sent with the loadouts rather than fetched separately: this response is
    /// what the centre menu already asks for to draw itself, and a second round
    /// trip to put a line in its header would be a second round trip every time
    /// somebody opens it.
    /// </summary>
    [JsonPropertyName("season")]
    public string? Season { get; set; }

    /// <summary>
    /// The player's kills this season, with anything — not the StatTrak count
    /// of any one gun. A weapon's counter says how much that skin has been
    /// used; this says how much its owner has played.
    /// </summary>
    [JsonPropertyName("seasonKills")]
    public int SeasonKills { get; set; }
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
