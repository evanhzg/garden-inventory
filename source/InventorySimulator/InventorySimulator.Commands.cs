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
        "css_invsim_attrtest",
        "Garden fork: set one econ attribute on the weapon you are holding, to test the native against a game-owned object."
    )]
    public void OnAttrTestCommand(CCSPlayerController? player, CommandInfo info)
    {
        // The whole point is to call CAttributeList::SetOrAddAttributeValueByName
        // on an item view the GAME made, rather than one we allocated and ran a
        // byte-patterned constructor over. Two suspects are left for the crash
        // and this separates them: if the native is fine here, the native is
        // fine, and the constructor is what is producing a broken object.
        //
        // Run it with invsim_skin_stage 0, which is the configuration where the
        // server stays up long enough to be holding a weapon.
        if (player == null || !player.IsValid)
        {
            info.ReplyToCommand("attrtest: run this in game, holding a weapon.");
            return;
        }

        var weapon = player.PlayerPawn.Value?.WeaponServices?.ActiveWeapon.Value;
        if (weapon == null || !weapon.IsValid)
        {
            info.ReplyToCommand("attrtest: no active weapon.");
            return;
        }

        Server.PrintToConsole(
            "[InventorySimulator] attrtest: setting \"set item texture prefab\" on a game-owned CEconItemView...");

        weapon.AttributeManager.Item.NetworkedDynamicAttributes
            .SetOrAddAttributeValueByName("set item texture prefab", 1105f);
        // CEconEntity, not CBasePlayerWeapon: that is the class that declares
        // m_AttributeManager. Naming the derived class made CounterStrikeSharp
        // warn "is not networked" and mark nothing, so every attribute written
        // to a live weapon was invisible to every client.
        Utilities.SetStateChanged(weapon, "CEconEntity", "m_AttributeManager");

        // If this line appears, the native did not kill the server, and the
        // paint on the weapon in hand should have changed.
        Server.PrintToConsole("[InventorySimulator] attrtest: SURVIVED — the native is fine on a game object.");
        info.ReplyToCommand("attrtest: survived. Look at your gun.");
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
