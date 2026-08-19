/*---------------------------------------------------------------------------------------------
 *  Garden fork (R9): center menu to pick a loadout + random loadout + shared
 *  select logic. Controls match the Garden gun menu: W/S navigate, D select,
 *  A or TAB exit. The player is frozen while the menu is open.
 *--------------------------------------------------------------------------------------------*/

using System.Text;
using CounterStrikeSharp.API;
using CounterStrikeSharp.API.Core;
using CounterStrikeSharp.API.Core.Attributes.Registration;
using CounterStrikeSharp.API.Modules.Memory;
using CounterStrikeSharp.API.Modules.Utils;

namespace InventorySimulator;

public partial class InventorySimulator
{


    // ---------- shared select / random ----------

    /// <summary>Core of !loadout: asks the website, then refreshes the inventory.</summary>
    private void SelectLoadoutByName(CCSPlayerController player, string name)
    {
        var prefix = InventorySimulatorCtx.GetChatPrefix();
        var controllerState = player.GetState();
        if (controllerState.IsFetching)
        {
            player.PrintToChat(Localizer["invsim.ws_in_progress", prefix]);
            return;
        }

        var steamId = player.SteamID;
        Task.Run(async () =>
        {
            var response = await Api.SendSelectLoadoutAsync(steamId, name);
            CSS.NextFrame(() =>
            {
                if (player == null || !player.IsValid)
                    return;
                if (response?.Ok == true)
                {
                    player.PrintToChat(
                        Localizer["invsim.loadout_selected", prefix, response.Loadout ?? name]
                    );
                    player.RefreshInventory(force: true);
                }
                else if (response?.Available is { Count: > 0 } available)
                {
                    player.PrintToChat(
                        Localizer["invsim.loadout_not_found", prefix, name, string.Join(", ", available)]
                    );
                }
                else if (!string.IsNullOrEmpty(response?.Error))
                {
                    player.PrintToChat($"{prefix} \x02Error: {response.Error}");
                }
                else
                {
                    player.PrintToChat(Localizer["invsim.loadout_failed", prefix]);
                }
            });
        });
    }

    /// <summary>!borrow &lt;key&gt; — import a shared loadout by its key and make it active.</summary>
    private void BorrowLoadout(CCSPlayerController player, string key)
    {
        var prefix = InventorySimulatorCtx.GetChatPrefix();
        var controllerState = player.GetState();
        if (controllerState.IsFetching)
        {
            player.PrintToChat(Localizer["invsim.ws_in_progress", prefix]);
            return;
        }

        var steamId = player.SteamID;
        Task.Run(async () =>
        {
            var response = await Api.SendBorrowAsync(steamId, key);
            CSS.NextFrame(() =>
            {
                if (player == null || !player.IsValid)
                    return;
                if (response?.Ok == true)
                {
                    player.PrintToChat($"{prefix} Borrowed \"{response.Loadout ?? key}\" — equipping…");
                    player.RefreshInventory(force: true);
                }
                else if (!string.IsNullOrEmpty(response?.Error))
                {
                    player.PrintToChat($"{prefix} \x02Error: {response.Error}");
                }
                else
                {
                    player.PrintToChat($"{prefix} No shared loadout for key '{key}'.");
                }
            });
        });
    }

    /// <summary>!loadout random — any loadout except the currently active one.</summary>
    private void SelectRandomLoadout(CCSPlayerController player)
    {
        var prefix = InventorySimulatorCtx.GetChatPrefix();
        var steamId = player.SteamID;
        Task.Run(async () =>
        {
            var response = await Api.FetchLoadoutsAsync(steamId);
            CSS.NextFrame(() =>
            {
                if (player == null || !player.IsValid)
                    return;

                var pool = response?.Loadouts ?? [];
                if (pool.Count == 0)
                {
                    player.PrintToChat(Localizer["invsim.loadouts_empty", prefix]);
                    return;
                }

                var candidates = pool.Count > 1 ? pool.Where(l => !l.Active).ToList() : pool;
                var chosen = candidates[Random.Shared.Next(candidates.Count)];
                SelectLoadoutByName(player, chosen.Name);
            });
        });
    }

    /// <summary>!loadouts — chat list with the active one marked.</summary>
    private void ListLoadouts(CCSPlayerController player)
    {
        var prefix = InventorySimulatorCtx.GetChatPrefix();
        var steamId = player.SteamID;
        Task.Run(async () =>
        {
            var response = await Api.FetchLoadoutsAsync(steamId);
            CSS.NextFrame(() =>
            {
                if (player == null || !player.IsValid)
                    return;

                var loadouts = response?.Loadouts ?? [];
                if (loadouts.Count == 0)
                {
                    player.PrintToChat(Localizer["invsim.loadouts_empty", prefix]);
                    return;
                }

                player.PrintToChat(Localizer["invsim.loadouts_header", prefix, loadouts.Count]);
                foreach (var loadout in loadouts)
                {
                    player.PrintToChat($" {ChatColors.Grey}-{ChatColors.Default} " +
                                       (loadout.Active
                                           ? $"{ChatColors.Green}{loadout.Name}{ChatColors.Default} (active)"
                                           : loadout.Name));
                }
            });
        });
    }

    /// <summary>
    /// Garden (R10): invsim_random_loadout_each_map — equip a random loadout for
    /// every player when they (re)connect, i.e. on every map change too.
    /// </summary>
    [GameEventHandler]
    public HookResult OnConnectFullRandomLoadout(EventPlayerConnectFull @event, GameEventInfo info)
    {
        var player = @event.Userid;
        if (!ConVars.IsRandomLoadoutEachMap.Value || !Api.HasApiKey() ||
            player == null || !player.IsValid || player.IsBot || player.IsHLTV)
        {
            return HookResult.Continue;
        }

        // Small delay so the initial inventory fetch settles first.
        AddTimer(3.0f, () =>
        {
            if (ConVars.IsRandomLoadoutEachMap.Value && player.IsValid)
            {
                SelectRandomLoadout(player);
            }
        });

        return HookResult.Continue;
    }

    // ---------- center menu ----------

    private void OpenLoadoutMenu(CCSPlayerController player)
    {
        var prefix = InventorySimulatorCtx.GetChatPrefix();
        var steamId = player.SteamID;
        Task.Run(async () =>
        {
            var response = await Api.FetchLoadoutsAsync(steamId);
            CSS.NextFrame(() =>
            {
                if (player == null || !player.IsValid)
                    return;

                var loadouts = response?.Loadouts ?? [];
                if (loadouts.Count == 0)
                {
                    player.PrintToChat(Localizer["invsim.loadouts_empty", prefix]);
                    return;
                }

                var menu = new CounterStrikeSharp.API.Modules.Menu.ChatMenu("Select Loadout");
                foreach (var loadout in loadouts)
                {
                    var label = loadout.Active ? $"{loadout.Name} ✔" : loadout.Name;
                    menu.AddMenuOption(label, (p, option) => 
                    {
                        SelectLoadoutByName(p, loadout.Name);
                    });
                }
                menu.AddMenuOption("Random Loadout", (p, option) => 
                {
                    SelectRandomLoadout(p);
                });
                
                CounterStrikeSharp.API.Modules.Menu.MenuManager.OpenChatMenu(player, menu);
            });
        });
    }

}
