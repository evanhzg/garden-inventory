using System.Collections.Concurrent;
using System.Runtime.InteropServices;
using CounterStrikeSharp.API.Core;
using Timer = CounterStrikeSharp.API.Modules.Timers.Timer;

namespace InventorySimulator;

public class CCSPlayerControllerState(ulong steamId)
{
    public ulong SteamID = steamId;
    public bool IsFetching = false;
    public bool IsAuthenticating = false;
    public bool IsLoadedFromFile = false;
    public long WsUpdatedAt = 0;
    public long SprayUsedAt = 0;
    public PlayerInventory? Inventory = Inventories.Get(steamId);
    public Timer? UseCmdTimer;
    public bool IsUseCmdBlocked = false;
    public Action? PostFetchCallback;

    private static readonly ConcurrentDictionary<
        (ulong SteamID, int Team, int Slot),
        nint
    > _econItemViewManager = [];

    public void TriggerPostFetch()
    {
        if (PostFetchCallback != null)
        {
            PostFetchCallback();
            PostFetchCallback = null;
        }
    }

    public void DisposeUseCmdTimer()
    {
        UseCmdTimer?.Kill();
        UseCmdTimer = null;
    }

    /// <summary>
    /// The player's econ item view for one slot, built on first use and reused after.
    ///
    /// <paramref name="applyAttributes"/> exists to bisect a crash: constructing
    /// the view and filling it in reach different natives — the CEconItemView
    /// constructor for the first, CAttributeList::SetOrAddAttributeValueByName
    /// for the second — and the caller needs to be able to stop between them.
    /// It defaults to true, which is the real behaviour.
    /// </summary>
    public nint GetEconItemView(int team, int slot, InventoryItem item, nint copyFrom = 0,
        bool applyAttributes = true, int? fieldsOverride = null)
    {
        var key = (SteamID, team, slot);
        if (_econItemViewManager.TryGetValue(key, out var ptr))
        {
            if (applyAttributes)
            {
                var existingItemView = new CEconItemView(ptr);
                existingItemView.ApplyAttributes(item, (loadout_slot_t)slot, SteamID, team, fieldsOverride);
            }
            return ptr;
        }
        var itemView = SchemaHelper.CreateCEconItemView(copyFrom);
        if (applyAttributes)
            itemView.ApplyAttributes(item, (loadout_slot_t)slot, SteamID, team, fieldsOverride);
        _econItemViewManager[key] = itemView.Handle;
        return itemView.Handle;
    }

    public void ClearEconItemView()
    {
        foreach (var key in _econItemViewManager.Keys)
            if (key.SteamID == SteamID)
                if (_econItemViewManager.TryRemove(key, out var ptr))
                    Marshal.FreeHGlobal(ptr);
    }

    public static void ClearAllEconItemView()
    {
        foreach (var ptr in _econItemViewManager.Values)
            Marshal.FreeHGlobal(ptr);
    }
}
