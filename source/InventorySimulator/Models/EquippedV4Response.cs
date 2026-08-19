/*---------------------------------------------------------------------------------------------
 *  Copyright (c) Ian Lucas. All rights reserved.
 *  Licensed under the MIT License. See License.txt in the project root for license information.
 *--------------------------------------------------------------------------------------------*/

using System.Text.Json.Serialization;

namespace InventorySimulator;

public class EquippedV4Response
{
    [JsonPropertyName("agents")]
    public Dictionary<byte, InventoryItem> Agents { get; set; } = [];

    [JsonPropertyName("collectible")]
    public InventoryItem? Collectible { get; set; }

    [JsonPropertyName("ctWeapons")]
    public Dictionary<ushort, InventoryItem> CTWeapons { get; set; } = [];

    [JsonPropertyName("gloves")]
    public Dictionary<byte, InventoryItem> Gloves { get; set; } = [];

    [JsonPropertyName("graffiti")]
    public InventoryItem? Graffiti { get; set; }

    [JsonPropertyName("knives")]
    public Dictionary<byte, InventoryItem> Knives { get; set; } = [];

    [JsonPropertyName("musicKit")]
    public InventoryItem? MusicKit { get; set; }

    [JsonPropertyName("tWeapons")]
    public Dictionary<ushort, InventoryItem> TWeapons { get; set; } = [];

    /// <summary>The running season's name, or null between seasons.</summary>
    [JsonPropertyName("season")]
    public string? Season { get; set; }

    /// <summary>
    /// The player's kills this season with anything at all.
    ///
    /// Here as well as on the loadouts response because this is the payload
    /// that is fetched on connect and on every !ws — so the number is current
    /// without the player having to open a menu to refresh it.
    /// </summary>
    [JsonPropertyName("seasonKills")]
    public int SeasonKills { get; set; }
}
