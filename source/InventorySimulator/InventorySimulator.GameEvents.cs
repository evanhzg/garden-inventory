using CounterStrikeSharp.API;
using CounterStrikeSharp.API.Core;
using Microsoft.Extensions.Logging;

namespace InventorySimulator;

public partial class InventorySimulator
{
    public HookResult OnPlayerConnect(EventPlayerConnect @event, GameEventInfo _)
    {
        var player = @event.Userid;
        if (player != null && player.WantsSkins())
            player.HandleConnect();
        return HookResult.Continue;
    }

    public HookResult OnPlayerConnectFull(EventPlayerConnectFull @event, GameEventInfo _)
    {
        var player = @event.Userid;
        if (player != null && player.WantsSkins())
            player.HandleConnect();
        return HookResult.Continue;
    }

    public HookResult OnPlayerSpawn(EventPlayerSpawn @event, GameEventInfo _)
    {
        var player = @event.Userid;
        if (player != null && player.IsValid && player.WantsSkins())
        {
            // Method 2: paint what the player is carrying, once they are
            // carrying it. A few ticks after spawn rather than during it —
            // painting a weapon mid-creation is what method 1 tried, and the
            // server did not survive it.
            var method = ConVars.SkinMethod.Value;
            if ((method == 2 || method == 3 || method == 4) && ConVars.SkinStage.Value >= 5)
            {
                CSS.RunOnTick(Server.TickCount + 8, () =>
                {
                    try
                    {
                        if (player.IsValid && player.PawnIsAlive)
                        {
                            // What this pass is for depends on the method.
                            //
                            //   2  writes everything the mask allows.
                            //   3  writes appearance only; identity went in
                            //      through GiveNamedItem, before the weapon
                            //      existed.
                            //   4  writes NOTHING. It applied both halves at
                            //      creation, and this pass runs only to harvest
                            //      a template item view. Passing the full mask
                            //      here — which is what it did — wrote identity
                            //      onto live weapons a second time, which is the
                            //      exact thing that makes a weapon unrenderable.
                            player.ApplySkinsToCarriedWeapons(method switch
                            {
                                3 => ConVars.AttributeFields.Value & CEconItemViewExtensions.AppearanceFields,
                                4 => 0,
                                _ => null,
                            });
                        }
                    }
                    catch (Exception error)
                    {
                        CSS.Plugin.Logger.LogError("Applying skins on spawn failed: {Message}", error.ToString());
                    }
                });
            }

            // Fetch on spawn if nothing has been fetched yet.
            //
            // HandleConnect normally does this, off player_connect_full — which
            // bots do not fire, so a bot borrowing an inventory under
            // invsim_bot_steamid never had one. It is worth doing for real
            // players too: somebody whose fetch failed on connect gets another
            // chance instead of playing the map unskinned. FetchInventory is
            // idempotent — it returns early when an inventory is already there
            // or a fetch is already running — so this cannot stampede.
            var state = player.GetState();
            if (state.Inventory == null && !state.IsFetching)
                player.RefreshInventory();

            var inventory = state.Inventory;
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
