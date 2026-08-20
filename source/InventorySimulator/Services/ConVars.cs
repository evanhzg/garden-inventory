/*---------------------------------------------------------------------------------------------
 *  Copyright (c) Ian Lucas. All rights reserved.
 *  Licensed under the MIT License. See License.txt in the project root for license information.
 *--------------------------------------------------------------------------------------------*/

using CounterStrikeSharp.API.Core;
using CounterStrikeSharp.API.Modules.Cvars;

namespace InventorySimulator;

public static class ConVars
{
    public static readonly FakeConVar<string> Url = new(
        "invsim_url",
        "API URL for the Inventory Simulator service.",
        "https://inventory.cstrike.app"
    );

    public static readonly FakeConVar<string> ApiKey = new(
        "invsim_apikey",
        "API key for the Inventory Simulator service.",
        ""
    );

    public static readonly FakeConVar<string> File = new(
        "invsim_file",
        "Inventory data file to load when the plugin starts.",
        "inventories.json"
    );

    public static readonly FakeConVar<bool> IsWsEnabled = new(
        "invsim_ws_enabled",
        "Allow players to refresh their inventory using the !ws command.",
        false
    );

    public static readonly FakeConVar<bool> IsWsImmediately = new(
        "invsim_ws_immediately",
        "Apply skin changes immediately without requiring a respawn.",
        false
    );

    public static readonly FakeConVar<int> WsCooldown = new(
        "invsim_ws_cooldown",
        "Cooldown duration in seconds between inventory refreshes per player.",
        30
    );

    public static readonly FakeConVar<string> ChatPrefix = new(
        "invsim_chat_prefix",
        "Prefix displayed before chat messages.",
        ""
    );

    public static readonly FakeConVar<string> WsUrlPrintFormat = new(
        "invsim_ws_url_print_format",
        "URL format string displayed when using the !ws command.",
        "{Host}"
    );

    public static readonly FakeConVar<bool> IsWsLogin = new(
        "invsim_wslogin",
        "Allow players to authenticate with Inventory Simulator and display their login URL (not recommended).",
        false
    );

    public static readonly FakeConVar<bool> IsPersistInventory = new(
        "invsim_persist_inventory",
        "Keep a player's cached inventory after they disconnect.",
        false
    );

    public static readonly FakeConVar<bool> IsRequireInventory = new(
        "invsim_require_inventory",
        "Require the player's inventory to be fetched before allowing them to join the game.",
        false
    );

    public static readonly FakeConVar<bool> IsSprayEnabled = new(
        "invsim_spray_enabled",
        "Enable spraying via the !spray command and/or use key.",
        true
    );

    public static readonly FakeConVar<bool> IsSprayOnUse = new(
        "invsim_spray_on_use",
        "Apply spray when the player presses the use key.",
        false
    );

    public static readonly FakeConVar<int> SprayCooldown = new(
        "invsim_spray_cooldown",
        "Cooldown duration in seconds between sprays per player.",
        30
    );

    public static readonly FakeConVar<bool> IsSprayChangerEnabled = new(
        "invsim_spraychanger_enabled",
        "Replace the player's vanilla spray with their equipped graffiti.",
        false
    );

    public static readonly FakeConVar<bool> IsStatTrakIgnoreBots = new(
        "invsim_stattrak_ignore_bots",
        "Ignore StatTrak kill count increments for bot kills.",
        true
    );

    public static readonly FakeConVar<bool> IsFallbackTeam = new(
        "invsim_fallback_team",
        "Allow using skins from any team (prioritizes current team first).",
        false
    );

    public static readonly FakeConVar<int> MinModels = new(
        "invsim_minmodels",
        "Enable player agents (0 = enabled, 1 = use map models per team, 2 = SAS & Phoenix).",
        0
    );

    /// <summary>
    /// Whether to hook CCSPlayerInventory::GetItemInLoadout.
    ///
    /// <b>Off by default, because it was crashing the server.</b> On 19 and 20
    /// August the game segfaulted the moment a player picked a team — a
    /// spectator with no weapons, so nothing to do with giving items — and
    /// removing every hook in this plugin was what stopped it. This is the hook
    /// that fires on precisely that event: the game reads a player's loadout,
    /// and the post-hook walks three hardcoded offsets into raw memory
    /// (m_pSOCache, then m_Owner, then a PtrToStructure) before it has done
    /// anything else. If one of those is wrong for the current build, that is a
    /// segfault with no managed exception, which is exactly the signature.
    ///
    /// The offsets and the signature both match upstream, so upstream is stale
    /// too and there is nothing to copy. Until somebody dumps the real ones,
    /// this is the switch that keeps the server up.
    ///
    /// What it costs: weapon paints still work, because those go on through the
    /// GiveNamedItem hook. Knives, gloves and agents come from the loadout read
    /// and will not.
    /// </summary>
    public static readonly FakeConVar<bool> IsGetItemInLoadoutHooked = new(
        "invsim_hook_getiteminloadout",
        "Hook CCSPlayerInventory::GetItemInLoadout (knives/gloves/agents). Suspected crash source — see the plugin notes.",
        false
    );

    /// <summary>
    /// Whether to hook CCSPlayerController::ProcessUsercmds.
    ///
    /// The other signature of ours that gets a detour, and the second suspect if
    /// turning the one above off is not enough. Its body returns immediately
    /// unless invsim_spray_on_use is set — but a detour installed on the wrong
    /// address is dangerous whether or not the body does anything, and this one
    /// is called for every player every tick.
    /// </summary>
    public static readonly FakeConVar<bool> IsProcessUsercmdsHooked = new(
        "invsim_hook_processusercmds",
        "Hook CCSPlayerController::ProcessUsercmds (spray-on-use). Turn off to rule it out as a crash source.",
        true
    );

    public static void Initialize(BasePlugin plugin)
    {
        plugin.RegisterFakeConVars(typeof(ConVars));
    }
}
