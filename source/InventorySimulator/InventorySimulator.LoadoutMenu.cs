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
    private sealed class LoadoutMenuState
    {
        public List<LoadoutInfo> Loadouts = [];
        public int Index;
        public bool ButtonHeld;

        /// <summary>The running season's name, or null between seasons.</summary>
        public string? Season;

        /// <summary>
        /// The player's kills this season, with anything.
        ///
        /// The StatTrak number on a gun counts that gun. This counts the person
        /// holding it — the figure that says how their season is going, and the
        /// one no weapon can show, because a kill with a plain gun leaves no
        /// counter behind anywhere.
        /// </summary>
        public int SeasonKills;
    }

    private readonly Dictionary<ulong, LoadoutMenuState> _loadoutMenus = new();
    private bool _loadoutMenuTickRegistered;

    private const long TabButton = 8589934592;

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
                    // The website says why — "no inventory", "unauthorized" —
                    // and a player who is told that can act on it, where
                    // "could not switch" only sends them to ask an admin.
                    player.PrintToChat(Localizer["invsim.loadout_error", prefix, response.Error]);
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
                    player.PrintToChat(Localizer["invsim.loadout_error", prefix, response.Error]);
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
                if (response?.Season is not null)
                {
                    player.PrintToChat(Localizer[
                        "invsim.season_kills", prefix, response.Season, response.SeasonKills]);
                }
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

                EnsureLoadoutMenuTick();
                _loadoutMenus[steamId] = new LoadoutMenuState
                {
                    Loadouts = loadouts,
                    Index = Math.Max(0, loadouts.FindIndex(l => l.Active)),
                    Season = response?.Season,
                    SeasonKills = response?.SeasonKills ?? 0,
                };
                FreezeForMenu(player);
            });
        });
    }

    private void EnsureLoadoutMenuTick()
    {
        if (_loadoutMenuTickRegistered)
            return;

        _loadoutMenuTickRegistered = true;
        RegisterListener<Listeners.OnTick>(OnLoadoutMenuTick);
    }

    private void CloseLoadoutMenu(ulong steamId, CCSPlayerController player)
    {
        _loadoutMenus.Remove(steamId);
        UnfreezeFromMenu(player);

        player.PrintToCenterHtml(" ");
    }

    /// <summary>
    /// Take the tick listener back out and unfreeze anyone still in the menu.
    ///
    /// The listener is the part that matters: it is a delegate the plugin host
    /// keeps, so a module that unloads without removing it leaves the host
    /// calling into an assembly that is on its way out.
    /// </summary>
    public void UnloadLoadoutMenu()
    {
        if (_loadoutMenuTickRegistered)
        {
            RemoveListener<Listeners.OnTick>(OnLoadoutMenuTick);
            _loadoutMenuTickRegistered = false;
        }

        foreach (var player in Utilities.GetPlayers())
        {
            if (player is { IsValid: true } && _loadoutMenus.ContainsKey(player.SteamID))
            {
                UnfreezeFromMenu(player);
            }
        }

        _loadoutMenus.Clear();
    }

    private void OnLoadoutMenuTick()
    {
        if (_loadoutMenus.Count == 0)
            return;

        foreach (var player in Utilities.GetPlayers())
        {
            if (player == null || !player.IsValid || player.IsBot || player.IsHLTV)
                continue;

            var steamId = player.SteamID;
            if (!_loadoutMenus.TryGetValue(steamId, out var state))
                continue;

            if (!player.PawnIsAlive)
            {
                CloseLoadoutMenu(steamId, player);
                continue;
            }

            FreezeForMenu(player);

            // Entries: loadouts + Random at the end.
            var total = state.Loadouts.Count + 1;

            if (player.Buttons == 0)
            {
                state.ButtonHeld = false;
            }
            else if (player.Buttons == PlayerButtons.Back && !state.ButtonHeld)
            {
                state.Index = (state.Index + 1) % total;
                state.ButtonHeld = true;
                player.ExecuteClientCommand("play sounds/ui/csgo_ui_contract_type4.vsnd_c");
            }
            else if (player.Buttons == PlayerButtons.Forward && !state.ButtonHeld)
            {
                state.Index = (state.Index - 1 + total) % total;
                state.ButtonHeld = true;
                player.ExecuteClientCommand("play sounds/ui/csgo_ui_contract_type4.vsnd_c");
            }
            else if (player.Buttons == PlayerButtons.Moveright && !state.ButtonHeld)
            {
                state.ButtonHeld = true;
                player.ExecuteClientCommand("play sounds/ui/item_sticker_select.vsnd_c");
                var isRandom = state.Index >= state.Loadouts.Count;
                var chosenName = isRandom ? null : state.Loadouts[state.Index].Name;
                CloseLoadoutMenu(steamId, player);
                if (isRandom)
                {
                    SelectRandomLoadout(player);
                }
                else
                {
                    SelectLoadoutByName(player, chosenName!);
                }

                continue;
            }
            else if ((player.Buttons == PlayerButtons.Moveleft || (long) player.Buttons == TabButton) &&
                     !state.ButtonHeld)
            {
                CloseLoadoutMenu(steamId, player);
                player.ExecuteClientCommand("play sounds/ui/menu_focus.vsnd_c");
                continue;
            }

            RenderLoadoutMenu(player, state);
        }
    }

    private void RenderLoadoutMenu(CCSPlayerController player, LoadoutMenuState state)
    {
        var builder = new StringBuilder();
        builder.AppendLine($"<font color='#d946ef'>{Localizer["invsim.loadout_menu_title"]}</font><br>");

        // Whose season this is, above the loadouts.
        if (state.Season is not null)
        {
            builder.AppendLine(
                $"<font color='#9A9A9A'>{state.Season} · </font>" +
                $"<font color='#6fcf7f'>{state.SeasonKills}</font>" +
                $"<font color='#9A9A9A'> {Localizer["invsim.season_kills_suffix"]}</font><br><br>");
        }

        for (var i = 0; i < state.Loadouts.Count; i++)
        {
            var loadout = state.Loadouts[i];
            var label = loadout.Active ? $"{loadout.Name} ✔" : loadout.Name;
            builder.AppendLine(i == state.Index
                ? $"<font color='orange'>▶ {label} ◀</font><br>"
                : $"<font color='white'>{label}</font><br>");
        }

        var randomLabel = Localizer["invsim.loadout_menu_random"];
        builder.AppendLine(state.Index >= state.Loadouts.Count
            ? $"<font color='orange'>▶ {randomLabel} ◀</font><br>"
            : $"<font color='#9A9A9A'>{randomLabel}</font><br>");

        builder.AppendLine($"<br><font color='cyan'>[ W/S ]</font> <font color='lime'>[ D ]</font> " +
                           $"<font color='orange'>[ A/TAB ]</font>");

        player.PrintToCenterHtml(builder.ToString());
    }

    // ---------- freeze helpers (same technique as the Garden gun menu) ----------

    private static void FreezeForMenu(CCSPlayerController player)
    {
        var pawn = player.PlayerPawn.Value;
        if (pawn is null || !pawn.IsValid || pawn.MoveType == MoveType_t.MOVETYPE_NONE)
            return;

        pawn.MoveType = MoveType_t.MOVETYPE_NONE;
        Schema.SetSchemaValue(pawn.Handle, "CBaseEntity", "m_nActualMoveType", 0);
        Utilities.SetStateChanged(pawn, "CBaseEntity", "m_MoveType");
    }

    private static void UnfreezeFromMenu(CCSPlayerController player)
    {
        var pawn = player.PlayerPawn.Value;
        if (pawn is null || !pawn.IsValid || pawn.MoveType == MoveType_t.MOVETYPE_WALK)
            return;

        pawn.MoveType = MoveType_t.MOVETYPE_WALK;
        Schema.SetSchemaValue(pawn.Handle, "CBaseEntity", "m_nActualMoveType", 2);
        Utilities.SetStateChanged(pawn, "CBaseEntity", "m_MoveType");
    }
}
