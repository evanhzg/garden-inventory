using CounterStrikeSharp.API;
using CounterStrikeSharp.API.Core;
using CounterStrikeSharp.API.Modules.Memory;

namespace InventorySimulator;

public static class CEconItemViewExtensions
{
    public static readonly ulong MinimumCustomItemID = 65155030971;
    private static ulong NextItemId = MinimumCustomItemID;

    /// <summary>Bits 1..64: what the item IS. Safe on a detached view, not on a live weapon.</summary>
    public const int IdentityFields = 0x7F;

    /// <summary>Bits 128, 256: what the item LOOKS LIKE. Safe on a live weapon, not on a detached view.</summary>
    public const int AppearanceFields = 0x180;

    /// <summary>
    /// <paramref name="fieldsOverride"/> lets a caller apply half of this to one
    /// object and half to another. That is not tidiness — see invsim_skin_method
    /// 3. Identity crashes or breaks a weapon that already exists, and
    /// appearance crashes on a view that does not, so neither object can take
    /// both and the split has to be expressible.
    /// </summary>
    public static void ApplyAttributes(
        this CEconItemView self,
        InventoryItem item,
        loadout_slot_t? slot,
        ulong? steamId,
        int team = 0,
        int? fieldsOverride = null
    )
    {
        // Every write below is individually switchable, because with all the
        // natives disabled these writes alone still crashed the server. See
        // invsim_attr_fields for what each bit is and why the default leaves
        // the identity fields alone.
        var fields = fieldsOverride ?? ConVars.AttributeFields.Value;
        bool On(int bit) => (fields & bit) != 0;

        var isMelee = slot == loadout_slot_t.LOADOUT_SLOT_MELEE;

        if (On(1))
            self.Initialized = true;

        // Bit 2. The most suspect of the lot on a weapon that already exists:
        // this is the field that says which item definition the view describes,
        // and an entity built around a different one will not agree with it.
        if (On(2) && item.Def != null)
            self.ItemDefinitionIndex = item.Def.Value;

        if (On(4))
        {
            var itemId = NextItemId++;
            self.ItemID = itemId;
            self.ItemIDLow = (uint)(itemId & 0xFFFFFFFF);
            self.ItemIDHigh = (uint)(itemId >> 32);
        }

        if (On(8) && steamId != null)
            self.AccountID = new CSteamID(steamId.Value).GetAccountID().m_AccountID;

        if (On(16))
            self.EntityQuality = isMelee ? 3 : (item.Stattrak >= 0 ? 9 : 4);

        if (On(32) && team > 0)
        {
            Schema.SetSchemaValue(self.Handle, "CEconItemView", "m_iInventory", (uint)team);
            Schema.SetSchemaValue(self.Handle, "CEconItemView", "m_iTeamNumber", (uint)team);
        }

        if (On(64) && item.Nametag != null)
            self.CustomName = item.Nametag;

        if (!On(256))
            return;

        var customAttrs = item.GetAttributes();
        var attrs = self.NetworkedDynamicAttributes;

        // Bit 128. Upstream clears before setting; SetOrAddAttributeValueByName
        // overwrites by name on its own, so this is tidiness rather than a
        // requirement, and tidiness is not worth a crash.
        if (On(128))
            attrs.Attributes.RemoveAll();

        var trace = ConVars.IsAttributeTraceEnabled.Value;
        foreach (var (attributeName, value) in customAttrs)
        {
            // Printed before the call, not after: if this one is the one that
            // does it, there is no after.
            if (trace)
                Server.PrintToConsole($"[InventorySimulator] attr: \"{attributeName}\" = {value}");

            attrs.SetOrAddAttributeValueByName(attributeName, value);
        }

        if (trace)
            Server.PrintToConsole($"[InventorySimulator] attr: done ({customAttrs.Count} set)");
    }
}
