/*---------------------------------------------------------------------------------------------
 *  Copyright (c) Ian Lucas. All rights reserved.
 *  Licensed under the MIT License. See License.txt in the project root for license information.
 *--------------------------------------------------------------------------------------------*/

using CounterStrikeSharp.API;
using CounterStrikeSharp.API.Core;
using CounterStrikeSharp.API.Modules.Memory;

namespace InventorySimulator;

public partial class InventorySimulator : BasePlugin
{
    public override string ModuleAuthor => "Ian Lucas";
    public override string ModuleDescription => "Inventory Simulator (inventory.cstrike.app)";
    public override string ModuleName => "InventorySimulator";
    public override string ModuleVersion => "1.0.0";

    public override void Load(bool hotReload)
    {
        CSS.Initialize(this);
        ConVars.Initialize(this);
        RegisterListener<Listeners.OnEntityCreated>(OnEntityCreated);
        RegisterListener<Listeners.OnEntityDeleted>(OnEntityDeleted);
        RegisterEventHandler<EventPlayerConnect>(OnPlayerConnect, HookMode.Post);
        RegisterEventHandler<EventPlayerConnectFull>(OnPlayerConnectFull, HookMode.Post);
        RegisterEventHandler<EventPlayerSpawn>(OnPlayerSpawn);
        RegisterEventHandler<EventPlayerDeath>(OnPlayerDeathPre);
        RegisterEventHandler<EventRoundMvp>(OnRoundMvpPre);
        RegisterEventHandler<EventPlayerDisconnect>(OnPlayerDisconnect, HookMode.Post);
        // The two hooks below that use our own byte signatures are switchable,
        // because one of them segfaults this server on team selection and which
        // one has not been proven yet. GiveNamedItemFunc is not: it comes from
        // CounterStrikeSharp's gamedata rather than ours, and it is what puts
        // paint on a weapon, so losing it means losing skins entirely.
        SetProcessUsercmdsHook(ConVars.IsProcessUsercmdsHooked.Value);

        VirtualFunctions.GiveNamedItemFunc.Hook(OnGiveNamedItemPre, HookMode.Pre);
        // Method 1 paints the weapon after the game has made it; the pre-hook
        // only works out which skin. Both are always installed — which one does
        // the work is invsim_skin_method, and it is live.
        VirtualFunctions.GiveNamedItemFunc.Hook(OnGiveNamedItemPost, HookMode.Post);

        SetGetItemInLoadoutHook(ConVars.IsGetItemInLoadoutHooked.Value);

        // Both switches follow the convar afterwards, not just at load.
        //
        // Reading them once here was a bug with a specific and unhelpful shape:
        // cfg/garden-inventory.cfg is exec'd at map start, which is *after* the
        // plugin loads, so setting invsim_hook_getiteminloadout in it could
        // never take effect and the log said OFF while the convar said True.
        // Following the value is also what makes these usable as bisect knobs
        // without a restart, which is the reason they exist.
        ConVars.IsProcessUsercmdsHooked.ValueChanged += (_, v) => SetProcessUsercmdsHook(v);
        ConVars.IsGetItemInLoadoutHooked.ValueChanged += (_, v) => SetGetItemInLoadoutHook(v);

        Server.PrintToConsole(
            "[InventorySimulator] hooks: GiveNamedItem=on" +
            $" ProcessUsercmds={(_processUsercmdsHooked ? "on" : "OFF")}" +
            $" GetItemInLoadout={(_getItemInLoadoutHooked ? "on" : "OFF")}" +
            $" | invsim_skin_method={ConVars.SkinMethod.Value}" +
            $" invsim_skin_stage={ConVars.SkinStage.Value}" +
            $" invsim_loadout_stage={ConVars.LoadoutStage.Value}" +
            " (0 = hook installed but inert; see the convar help)");
        // A view built for one method is not valid for another — 3 builds them
        // from nothing, 4 from a copy — and they share a cache keyed on player,
        // team and slot. Switching method live without this compares two builds
        // using each other's objects.
        ConVars.SkinMethod.ValueChanged += (_, _) =>
        {
            CCSPlayerControllerState.ClearAllEconItemView();
            SchemaHelper.ForgetTemplate();
            Server.PrintToConsole("[InventorySimulator] skin method changed — cached item views cleared.");
        };

        ConVars.File.ValueChanged += OnFileChanged;
        ConVars.IsRequireInventory.ValueChanged += OnIsRequireInventoryChanged;
        OnFileChanged(null, ConVars.File.Value);
        OnIsRequireInventoryChanged(null, ConVars.IsRequireInventory.Value);
    }

    public void OnFileChanged(object? _, string value)
    {
        if (Inventories.Load(value))
            foreach (var player in Utilities.GetPlayers().Where(p => !p.IsBot))
                if (Inventories.TryGet(player.SteamID, out var inventory))
                    player.GetState().Inventory = inventory;
    }

    /// <summary>Whether the ActivatePlayer hook is on, which the convar decides.</summary>
    private bool _activateHooked;

    /// <summary>Which of the switchable hooks actually went in, so Unload matches.</summary>
    private bool _processUsercmdsHooked;

    private bool _getItemInLoadoutHooked;

    /// <summary>
    /// Install or remove a hook to match what the convar now says.
    ///
    /// Guarded on the current state: hooking twice for one unhook leaves a
    /// detour installed pointing at an assembly that is on its way out, which
    /// is a segfault the next time the plugin is replaced.
    /// </summary>
    private void SetProcessUsercmdsHook(bool wanted)
    {
        if (wanted == _processUsercmdsHooked) return;
        if (wanted) Natives.CCSPlayerController_ProcessUsercmds.Hook(OnProcessUsercmds, HookMode.Post);
        else Natives.CCSPlayerController_ProcessUsercmds.Unhook(OnProcessUsercmds, HookMode.Post);
        _processUsercmdsHooked = wanted;
        Server.PrintToConsole($"[InventorySimulator] ProcessUsercmds hook {(wanted ? "on" : "off")}.");
    }

    private void SetGetItemInLoadoutHook(bool wanted)
    {
        if (wanted == _getItemInLoadoutHooked) return;
        if (wanted) Natives.CCSPlayerInventory_GetItemInLoadout.Hook(GetItemInLoadout, HookMode.Post);
        else Natives.CCSPlayerInventory_GetItemInLoadout.Unhook(GetItemInLoadout, HookMode.Post);
        _getItemInLoadoutHooked = wanted;
        Server.PrintToConsole($"[InventorySimulator] GetItemInLoadout hook {(wanted ? "on" : "off")}.");
    }

    /// <summary>
    /// Guarded on the current state rather than acting on every raise: a convar
    /// set twice to the same value used to hook twice, and the second unhook
    /// then had nothing to remove — a detour left installed pointing at this
    /// assembly, and a segfault the moment the plugin is replaced.
    /// </summary>
    public void OnIsRequireInventoryChanged(object? _, bool value)
    {
        if (value == _activateHooked)
            return;

        if (value)
            Natives.CServerSideClientBase_ActivatePlayer.Hook(OnActivatePlayerPre, HookMode.Pre);
        else
            Natives.CServerSideClientBase_ActivatePlayer.Unhook(OnActivatePlayerPre, HookMode.Pre);

        _activateHooked = value;
    }

    /// <summary>
    /// Take every hook back out, in the order they went in.
    ///
    /// <b>This is not tidiness.</b> A CounterStrikeSharp plugin is unloaded by
    /// dropping its AssemblyLoadContext, but a native detour installed with
    /// MemoryFunction.Hook is a pointer the game keeps — nobody removes it on
    /// the plugin's behalf. Leave one behind and the trampoline is still in
    /// CCSPlayerController::ProcessUsercmds, which the engine calls for every
    /// player every tick, jumping into a managed stub that no longer exists.
    /// The server does not throw; it segfaults seconds after the reload, with
    /// nothing in any log to connect the two. That is what "the server dies
    /// whenever I redeploy skins" was.
    ///
    /// The convar subscriptions matter for the same reason: ValueChanged holds
    /// a delegate into this assembly, and cfg/garden-inventory.cfg is exec'd on
    /// every map start.
    ///
    /// The loadout menu used to be taken down here too. It lives in R5e-games
    /// now — it never needed a signature, only an HTTP request and a centre
    /// panel, and keeping it out here meant it could not share that panel with
    /// the gun and practice menus. This plugin is the skins half.
    /// </summary>
    public override void Unload(bool hotReload)
    {
        ConVars.File.ValueChanged -= OnFileChanged;
        ConVars.IsRequireInventory.ValueChanged -= OnIsRequireInventoryChanged;

        if (_activateHooked)
        {
            Natives.CServerSideClientBase_ActivatePlayer.Unhook(OnActivatePlayerPre, HookMode.Pre);
            _activateHooked = false;
        }

        SetGetItemInLoadoutHook(false);

        VirtualFunctions.GiveNamedItemFunc.Unhook(OnGiveNamedItemPost, HookMode.Post);
        VirtualFunctions.GiveNamedItemFunc.Unhook(OnGiveNamedItemPre, HookMode.Pre);

        SetProcessUsercmdsHook(false);

        RemoveListener<Listeners.OnEntityCreated>(OnEntityCreated);
        RemoveListener<Listeners.OnEntityDeleted>(OnEntityDeleted);

        CCSPlayerControllerState.ClearAllEconItemView();
    }
}
