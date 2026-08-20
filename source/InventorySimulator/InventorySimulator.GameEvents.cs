using CounterStrikeSharp.API;
using CounterStrikeSharp.API.Core;
using Microsoft.Extensions.Logging;

namespace InventorySimulator;

public partial class InventorySimulator
{
    public HookResult OnPlayerConnect(EventPlayerConnect @event, GameEventInfo _)
    {
        var player = @event.Userid;
        if (player != null && !player.IsBot)
            player.HandleConnect();
        return HookResult.Continue;
    }

    public HookResult OnPlayerConnectFull(EventPlayerConnectFull @event, GameEventInfo _)
    {
        var player = @event.Userid;
        if (player != null && !player.IsBot)
            player.HandleConnect();
        return HookResult.Continue;
    }

    public HookResult OnPlayerSpawn(EventPlayerSpawn @event, GameEventInfo _)
    {
        var player = @event.Userid;
        if (player != null && !player.IsBot && player.IsValid)
        {
            // Method 2: paint what the player is carrying, once they are
            // carrying it. A few ticks after spawn rather than during it —
            // painting a weapon mid-creation is what method 1 tried, and the
            // server did not survive it.
            if (ConVars.SkinMethod.Value == 2 && ConVars.SkinStage.Value >= 5)
            {
                CSS.RunOnTick(Server.TickCount + 8, () =>
                {
                    try
                    {
                        if (player.IsValid && player.PawnIsAlive)
                            player.ApplySkinsToCarriedWeapons();
                    }
                    catch (Exception error)
                    {
                        CSS.Plugin.Logger.LogError("Applying skins on spawn failed: {Message}", error.ToString());
                    }
                });
            }

            var inventory = player.GetState().Inventory;
            if (inventory != null && inventory.MusicKit != null && inventory.MusicKit.Def.HasValue)
            {
                if (player.InventoryServices != null)
                {
                    player.InventoryServices.MusicID = (ushort)inventory.MusicKit.Def.Value;
                }
            }
        }
        return HookResult.Continue;
    }

    public HookResult OnPlayerDeathPre(EventPlayerDeath @event, GameEventInfo _)
    {
        var attacker = @event.Attacker;
        var victim = @event.Userid;
        if (attacker != null && victim != null)
        {
            var isAttackerValid = !attacker.IsBot && attacker.IsValid;
            var isVictimValid =
                (!ConVars.IsStatTrakIgnoreBots.Value || !victim.IsBot) && victim.IsValid;
            if (isAttackerValid && isVictimValid)
                attacker.IncrementWeaponStatTrak(@event.Weapon, @event.WeaponItemid);
        }
        return HookResult.Continue;
    }

    public HookResult OnRoundMvpPre(EventRoundMvp @event, GameEventInfo _)
    {
        var player = @event.Userid;
        if (player != null && !player.IsBot && player.IsValid)
            player.IncrementMusicKitStatTrak(@event);
        return HookResult.Continue;
    }

    public HookResult OnPlayerDisconnect(EventPlayerDisconnect @event, GameEventInfo _)
    {
        var player = @event.Userid;
        if (player != null && !player.IsBot)
            player.HandleDisconnect();
        return HookResult.Continue;
    }
}
