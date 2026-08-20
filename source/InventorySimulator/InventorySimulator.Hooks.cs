/*---------------------------------------------------------------------------------------------
 *  Copyright (c) Ian Lucas. All rights reserved.
 *  Licensed under the MIT License. See License.txt in the project root for license information.
 *--------------------------------------------------------------------------------------------*/

using CounterStrikeSharp.API;
using CounterStrikeSharp.API.Core;
using CounterStrikeSharp.API.Modules.Memory.DynamicFunctions;
using Microsoft.Extensions.Logging;

namespace InventorySimulator;

public partial class InventorySimulator
{
    public HookResult OnActivatePlayerPre(DynamicHook hook)
    {
        var thisPtr = hook.GetParam<nint>(0);
        var userid = new CServerSideClientBase(thisPtr).UserID;
        var player = Utilities.GetPlayerFromUserid(userid);
        if (player != null && !player.IsBot)
        {
            player.Revalidate();
            var controllerState = player.GetState();
            if (controllerState.Inventory == null)
            {
                controllerState.PostFetchCallback = () =>
                    CSS.NextWorldUpdate(() =>
                    {
                        if (player.IsValid)
                            Natives.CServerSideClientBase_ActivatePlayer.Invoke(thisPtr);
                    });
                if (!controllerState.IsFetching)
                    player.RefreshInventory();
                return HookResult.Stop;
            }
        }
        return HookResult.Continue;
    }

    public HookResult OnProcessUsercmds(DynamicHook hook)
    {
        if (!ConVars.IsSprayOnUse.Value)
            return HookResult.Continue;
        var player = hook.GetParam<CCSPlayerController>(0);
        player.HandleProcessUsercmds();
        return HookResult.Continue;
    }

    /// <summary>
    /// Put the player's skin on the weapon they are being given.
    ///
    /// Written in stages against invsim_skin_stage, which is a bisect knob for
    /// the crash that takes this server down when somebody picks a team — see
    /// the convar for what each stage adds. Stage 5 is the real behaviour; the
    /// stages below it exist because this body reaches five byte-pattern
    /// natives and any one of them going stale is a segfault with nothing in
    /// any log, so the only way to find it is to stop before each one in turn.
    ///
    /// Read it top to bottom and ignore the guards to see the original.
    /// </summary>
    public HookResult OnGiveNamedItemPre(DynamicHook hook)
    {
        var stage = ConVars.SkinStage.Value;
        if (stage < 1)
            return HookResult.Continue;

        var itemServices = hook.GetParam<CCSPlayer_ItemServices>(0);
        var designerName = hook.GetParam<string>(1);
        var controller = itemServices.GetController();
        if (controller is null || !controller.WantsSkins() || controller.InventoryServices == null)
            return HookResult.Continue;

        if (stage < 2)
            return HookResult.Continue;

        // Native: GetItemSchema.
        var schema = SchemaHelper.GetItemSchema();
        if (schema == null || stage < 3)
            return HookResult.Continue;

        // Native: CEconItemSchema::GetItemDefinitionByName.
        var itemDef = schema.GetItemDefinitionByName(designerName);
        if (itemDef == null || stage < 4)
            return HookResult.Continue;

        var controllerState = controller.GetState();
        var item = controllerState.Inventory?.GetItemForSlot(
            controller.TeamNum,
            itemDef.DefaultLoadoutSlot,
            itemDef.DefIndex,
            ConVars.IsFallbackTeam.Value
        );
        if (item == null || stage < 5)
            return HookResult.Continue;

        // A knife is the only item whose definition index has to change here,
        // and a view that disagrees with the entity GiveNamedItem is building
        // takes the server down on this build. GetItemInLoadout is where knives
        // belong — see the convar.
        if (itemDef.DefaultLoadoutSlot == loadout_slot_t.LOADOUT_SLOT_MELEE
            && !ConVars.IsMeleeSkinnedViaGive.Value)
        {
            return HookResult.Continue;
        }

        // One line naming what is about to be applied to what, because "my skins
        // look wrong" is not a report anybody can act on and this turns it into
        // one. Level 2 adds the per-attribute lines underneath.
        if (ConVars.AttributeTrace.Value >= 1)
        {
            var how = ConVars.SkinMethod.Value == 4
                ? (SchemaHelper.TemplateItemView != nint.Zero ? "m4" : "m4->m3 (no template yet)")
                : "m" + ConVars.SkinMethod.Value;
            Server.PrintToConsole(
                $"[InventorySimulator] give {designerName} def={itemDef.DefIndex} slot={itemDef.DefaultLoadoutSlot} " +
                $"paint={item.Paint} seed={item.Seed} wear={item.WearOverride ?? item.Wear} " +
                $"st={item.Stattrak} stickers={item.Stickers?.Count ?? 0} charms={item.Keychains?.Count ?? 0} via={how}");
        }

        if (ConVars.SkinMethod.Value == 4 && SchemaHelper.TemplateItemView != nint.Zero)
        {
            // Everything, on a view copied from one the game made, handed to
            // GiveNamedItem so the weapon is created from it.
            //
            // Both halves can go here because the copy fixes the thing that made
            // a constructed view unusable, and both halves MUST go here: CSS
            // reports m_AttributeManager as not networked, so an attribute set
            // after the entity exists reaches nobody. Creation time is the only
            // time appearance can be applied at all.
            hook.SetParam(3, controllerState.GetEconItemView(
                controller.TeamNum,
                (int)itemDef.DefaultLoadoutSlot,
                item,
                copyFrom: SchemaHelper.TemplateItemView,
                applyAttributes: true,
                fieldsOverride: ConVars.AttributeFields.Value));
            return HookResult.Continue;
        }

        if (ConVars.SkinMethod.Value == 3 || ConVars.SkinMethod.Value == 4)
        {
            // Identity only, on a view the game has not built anything around
            // yet, handed to GiveNamedItem so the weapon is created from it.
            // The appearance is put on afterwards, on the live weapon, by
            // OnPlayerSpawn — see invsim_skin_method for why neither object can
            // take both halves.
            hook.SetParam(3, controllerState.GetEconItemView(
                controller.TeamNum,
                (int)itemDef.DefaultLoadoutSlot,
                item,
                copyFrom: 0,
                applyAttributes: true,
                fieldsOverride: ConVars.AttributeFields.Value & CEconItemViewExtensions.IdentityFields));
            return HookResult.Continue;
        }

        if (ConVars.SkinMethod.Value == 1)
        {
            // Hand the work to the post-hook, which will write into the
            // CEconItemView the game is about to make rather than into one of
            // ours. Stashed rather than recomputed because the two hooks run
            // back to back on the same thread for the same call, and redoing
            // the schema lookups would double the native calls per weapon.
            _pendingSkin = (item, itemDef.DefaultLoadoutSlot, controllerState.SteamID, controller.TeamNum);
            return HookResult.Continue;
        }

        // Method 0, the donor's way. Stage 5 allocates the view and runs its
        // constructor; 6 fills it in; 7 hands it to the game. Three different
        // natives, so three stages — this was one stage until it turned out to
        // be the only one that crashes.
        var view = controllerState.GetEconItemView(
            controller.TeamNum,
            (int)itemDef.DefaultLoadoutSlot,
            item,
            copyFrom: 0,
            applyAttributes: stage >= 6
        );

        if (stage < 7)
            return HookResult.Continue;

        hook.SetParam(3, view);
        return HookResult.Continue;
    }

    /// <summary>What the pre-hook resolved, for the post-hook to apply.</summary>
    private (InventoryItem item, loadout_slot_t slot, ulong steamId, int team)? _pendingSkin;

    /// <summary>
    /// Method 1: paint the weapon the game just made.
    ///
    /// The crash this exists to avoid is specific and was measured, not guessed.
    /// Setting an attribute on a CEconItemView we allocated and constructed
    /// ourselves segfaults the server; setting the same attribute on one the
    /// game made does not — css_invsim_attrtest does exactly that and survives.
    /// So this waits for the game to build the item view, and writes into that.
    ///
    /// ApplyAttributes does more than the paint: it also sets Initialized, the
    /// item id, the account id and the quality, which is what makes a client
    /// render a custom finish rather than ignore it. attrtest set only the paint
    /// and nothing changed on screen, which is the same lesson from the other
    /// end.
    /// </summary>
    public HookResult OnGiveNamedItemPost(DynamicHook hook)
    {
        var pending = _pendingSkin;
        _pendingSkin = null;

        // Second source for the template, for a server running with the loadout
        // hook off. Reading the item view's handle is not writing to it — this
        // is the hook that crashed when it wrote.
        try
        {
            var made = hook.GetReturn<CBasePlayerWeapon>();
            if (made is { IsValid: true })
                SchemaHelper.EnsureTemplate(made.AttributeManager.Item.Handle);
        }
        catch
        {
            // A template is an optimisation for the first weapon of a map, not
            // a requirement. Never worth an exception here.
        }

        if (pending is null || ConVars.SkinMethod.Value != 1 || ConVars.SkinStage.Value < 5)
            return HookResult.Continue;

        try
        {
            var weapon = hook.GetReturn<CBasePlayerWeapon>();
            if (weapon is null || !weapon.IsValid)
                return HookResult.Continue;

            var (item, slot, steamId, team) = pending.Value;
            weapon.AttributeManager.Item.ApplyAttributes(item, slot, steamId, team);
            // CEconEntity, not CBasePlayerWeapon: that is the class that declares
        // m_AttributeManager. Naming the derived class made CounterStrikeSharp
        // warn "is not networked" and mark nothing, so every attribute written
        // to a live weapon was invisible to every client.
        Utilities.SetStateChanged(weapon, "CEconEntity", "m_AttributeManager");
        }
        catch (Exception error)
        {
            // A weapon that could not be painted is a weapon without a skin.
            // Nothing here is worth a round for.
            CSS.Plugin.Logger.LogError("Applying a skin failed: {Message}", error.ToString());
        }

        return HookResult.Continue;
    }

    /// <summary>
    /// Swap in the player's knife, gloves or agent as the game reads its loadout.
    ///
    /// Staged against invsim_loadout_stage for the same reason as
    /// <see cref="OnGiveNamedItemPre"/>: the first two lines alone walk two
    /// hardcoded offsets into raw memory, and this hook fires on precisely the
    /// event — a loadout read — that picking a team triggers.
    /// </summary>
    public HookResult GetItemInLoadout(DynamicHook hook)
    {
        // Take a template before anything else, and before the stage gate.
        //
        // This is the earliest game-made CEconItemView available: the game reads
        // a player's loadout when they pick a team, well before it gives them a
        // weapon. Method 4 needs a template to copy, and without one here it
        // falls back to identity-without-paint for the first weapons of a
        // spawn — which is "the weapon has the skin's name but the default
        // finish". Reading the return value costs nothing and cannot fail.
        var returned = hook.GetReturn<nint>();
        if (returned != nint.Zero)
            SchemaHelper.EnsureTemplate(returned);

        var stage = ConVars.LoadoutStage.Value;
        if (stage < 1)
            return HookResult.Continue;

        // Reads m_pSOCache at a hardcoded offset.
        var inventory = new CCSPlayerInventory(hook.GetParam<nint>(0));
        if (!inventory.IsValid)
            return HookResult.Continue;
        var ret = hook.GetReturn<nint>();
        if (ret == nint.Zero)
            return HookResult.Continue;

        if (stage < 2)
            return HookResult.Continue;

        var itemView = new CEconItemView(ret);
        // Reads m_Owner at a hardcoded offset, then PtrToStructure over it.
        var player = Utilities.GetPlayerFromSteamId(inventory.SOCache.Owner.SteamID);
        if (player == null || stage < 3)
            return HookResult.Continue;
        var team = hook.GetParam<int>(1);
        var slot = hook.GetParam<int>(2);
        var controllerState = player.GetState();
        var item = controllerState.Inventory?.GetItemForSlot(
            (byte)team,
            (loadout_slot_t)slot,
            itemView.ItemDefinitionIndex,
            ConVars.IsFallbackTeam.Value,
            ConVars.MinModels.Value
        );
        if (item != null && stage >= 4)
        {
            hook.SetReturn(controllerState.GetEconItemView(team, slot, item, itemView.Handle));
            return HookResult.Changed;
        }
        return HookResult.Continue;
    }
}
