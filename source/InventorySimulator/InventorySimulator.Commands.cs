/*---------------------------------------------------------------------------------------------
 *  Copyright (c) Ian Lucas. All rights reserved.
 *  Licensed under the MIT License. See License.txt in the project root for license information.
 *--------------------------------------------------------------------------------------------*/

using CounterStrikeSharp.API;
using CounterStrikeSharp.API.Core;
using CounterStrikeSharp.API.Core.Attributes.Registration;
using CounterStrikeSharp.API.Modules.Commands;

namespace InventorySimulator;

public partial class InventorySimulator
{
    [ConsoleCommand(
        "css_ws",
        "Refreshes player inventory from the Inventory Simulator service and displays the configured URL."
    )]
    public void OnWSCommand(CCSPlayerController? player, CommandInfo _)
    {
        var prefix = InventorySimulatorCtx.GetChatPrefix();
        var url = UrlHelper.FormatUrl(ConVars.WsUrlPrintFormat.Value, ConVars.Url.Value);
        player?.PrintToChat(Localizer["invsim.announce", prefix, url]);
        if (!ConVars.IsWsEnabled.Value || player == null)
            return;
        var controllerState = player.GetState();
        var cooldown = ConVars.WsCooldown.Value;
        var diff = DateTimeOffset.UtcNow.ToUnixTimeSeconds() - controllerState.WsUpdatedAt;
        if (diff < cooldown)
        {
            player.PrintToChat(Localizer["invsim.ws_cooldown", prefix, cooldown - diff]);
            return;
        }
        if (controllerState.IsFetching)
        {
            player.PrintToChat(Localizer["invsim.ws_in_progress", prefix]);
            return;
        }
        player.RefreshInventory(force: true);
        player.PrintToChat(Localizer["invsim.ws_new", prefix]);
    }

    [ConsoleCommand(
        "css_spray",
        "Applies the player's equipped graffiti spray at their current location."
    )]
    public void OnSprayCommand(CCSPlayerController? player, CommandInfo _)
    {
        if (player != null && ConVars.IsSprayEnabled.Value)
        {
            var controllerState = player.GetState();
            var cooldown = ConVars.SprayCooldown.Value;
            var diff = DateTimeOffset.UtcNow.ToUnixTimeSeconds() - controllerState.SprayUsedAt;
            if (diff < cooldown)
            {
                player.PrintToChat(
                    Localizer[
                        "invsim.spray_cooldown",
                        InventorySimulatorCtx.GetChatPrefix(),
                        cooldown - diff
                    ]
                );
                return;
            }
            player.SprayGraffiti();
        }
    }

    [ConsoleCommand(
        "css_loadout",
        "Garden fork: !loadout <name> | random | (no args = center menu)."
    )]
    public void OnLoadoutCommand(CCSPlayerController? player, CommandInfo info)
    {
        if (player == null)
            return;
        var prefix = InventorySimulatorCtx.GetChatPrefix();
        if (!Api.HasApiKey())
        {
            player.PrintToChat(Localizer["invsim.loadout_disabled", prefix]);
            return;
        }

        var name = info.ArgCount > 1 ? info.ArgString.Trim() : "";

        // R9: no argument opens the center menu; "random" picks any other loadout.
        if (string.IsNullOrWhiteSpace(name))
        {
            OpenLoadoutMenu(player);
            return;
        }

        if (name.Equals("random", StringComparison.OrdinalIgnoreCase))
        {
            SelectRandomLoadout(player);
            return;
        }

        // Name matching is case-insensitive on the website (findLoadout).
        SelectLoadoutByName(player, name);
    }

    [ConsoleCommand(
        "css_borrow",
        "Garden fork: !borrow <key> — import a shared loadout by its short key."
    )]
    public void OnBorrowCommand(CCSPlayerController? player, CommandInfo info)
    {
        if (player == null)
            return;
        var prefix = InventorySimulatorCtx.GetChatPrefix();
        if (!Api.HasApiKey())
        {
            player.PrintToChat(Localizer["invsim.loadout_disabled", prefix]);
            return;
        }

        var key = info.ArgCount > 1 ? info.ArgString.Trim() : "";
        if (string.IsNullOrWhiteSpace(key))
        {
            player.PrintToChat($"{prefix} Usage: !borrow <key> (get a key from the website's Share button)");
            return;
        }

        BorrowLoadout(player, key);
    }

    [ConsoleCommand(
        "css_loadouts",
        "Garden fork (R9): lists all your website loadouts."
    )]
    public void OnLoadoutsCommand(CCSPlayerController? player, CommandInfo _)
    {
        if (player == null)
            return;
        var prefix = InventorySimulatorCtx.GetChatPrefix();
        if (!Api.HasApiKey())
        {
            player.PrintToChat(Localizer["invsim.loadout_disabled", prefix]);
            return;
        }

        ListLoadouts(player);
    }

    [ConsoleCommand(
        "css_wslogin",
        "Authenticates the player with Inventory Simulator and displays their login URL."
    )]
    public void OnWsloginCommand(CCSPlayerController? player, CommandInfo _)
    {
        if (ConVars.IsWsLogin.Value && Api.HasApiKey() && player != null)
        {
            var controllerState = player.GetState();
            player.PrintToChat(
                Localizer["invsim.login_in_progress", InventorySimulatorCtx.GetChatPrefix()]
            );
            if (controllerState.IsAuthenticating)
                return;
            player.SignIn();
        }
    }

    [ConsoleCommand(
        "css_invsim_refresh",
        "Garden fork: RCON command to instantly refresh a player's inventory (Usage: css_invsim_refresh <steamid>)"
    )]
    public void OnInvsimRefreshCommand(CCSPlayerController? player, CommandInfo info)
    {
        // Require RCON / Admin
        if (player != null) return;
        
        var steamIdStr = info.ArgCount > 1 ? info.ArgByIndex(1) : "";
        if (ulong.TryParse(steamIdStr, out var steamId))
        {
            var target = Utilities.GetPlayers().FirstOrDefault(p => p.SteamID == steamId);
            if (target != null && target.IsValid)
            {
                var prefix = InventorySimulatorCtx.GetChatPrefix();
                target.PrintToChat($"{prefix} Your loadout was instantly updated from the website!");
                target.RefreshInventory(force: true);
                Server.PrintToConsole($"[InventorySimulator] Refreshed inventory for {steamId}");
            }
        }
    }
}
