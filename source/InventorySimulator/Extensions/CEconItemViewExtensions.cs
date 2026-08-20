using CounterStrikeSharp.API;
using CounterStrikeSharp.API.Core;
using CounterStrikeSharp.API.Modules.Memory;

namespace InventorySimulator;

public static class CEconItemViewExtensions
{
    public static readonly ulong MinimumCustomItemID = 65155030971;
    private static ulong NextItemId = MinimumCustomItemID;

    public static void ApplyAttributes(
        this CEconItemView self,
        InventoryItem item,
        loadout_slot_t? slot,
        ulong? steamId,
        int team = 0
    )
    {
        var isMelee = slot == loadout_slot_t.LOADOUT_SLOT_MELEE;
        self.Initialized = true;
        if (item.Def != null)
            self.ItemDefinitionIndex = item.Def.Value;
        var itemId = NextItemId++;
        self.ItemID = itemId;
        self.ItemIDLow = (uint)(itemId & 0xFFFFFFFF);
        self.ItemIDHigh = (uint)(itemId >> 32);
        if (steamId != null)
            self.AccountID = new CSteamID(steamId.Value).GetAccountID().m_AccountID;
        if (isMelee)
            self.EntityQuality = 3;
        else
            self.EntityQuality = item.Stattrak >= 0 ? 9 : 4;
            
        if (team > 0)
        {
            Schema.SetSchemaValue(self.Handle, "CEconItemView", "m_iInventory", (uint)team);
            Schema.SetSchemaValue(self.Handle, "CEconItemView", "m_iTeamNumber", (uint)team);
        }

        if (item.Nametag != null)
            self.CustomName = item.Nametag;

        // Everything above is a schema write into our own buffer. Everything
        // below reaches the game, and it is where the server dies — so it is
        // staged, and it says what it is about to do before doing it.
        if (ConVars.AttributeStage.Value < 1)
            return;

        var customAttrs = item.GetAttributes();
        var attrs = self.NetworkedDynamicAttributes;
        attrs.Attributes.RemoveAll();

        if (ConVars.AttributeStage.Value < 2)
            return;

        var trace = ConVars.IsAttributeTraceEnabled.Value;
        foreach (var (attributeName, value) in customAttrs)
        {
            // Printed before the call, not after: if this one is the one that
            // does it, there is no after. The last line in the console names
            // the attribute that killed the server.
            if (trace)
                Server.PrintToConsole($"[InventorySimulator] attr: \"{attributeName}\" = {value}");

            attrs.SetOrAddAttributeValueByName(attributeName, value);
        }

        if (trace)
            Server.PrintToConsole($"[InventorySimulator] attr: done ({customAttrs.Count} set)");
    }
}
