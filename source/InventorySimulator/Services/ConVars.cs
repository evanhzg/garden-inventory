/*---------------------------------------------------------------------------------------------
 *  Copyright (c) Ian Lucas. All rights reserved.
 *  Licensed under the MIT License. See License.txt in the project root for license information.
 *--------------------------------------------------------------------------------------------*/

using CounterStrikeSharp.API.Core;
using CounterStrikeSharp.API.Modules.Cvars;

namespace InventorySimulator;

public static class ConVars
{
    public static readonly FakeConVar<string> Url = new(
        "invsim_url",
        "API URL for the Inventory Simulator service.",
        "https://inventory.cstrike.app"
    );

    public static readonly FakeConVar<string> ApiKey = new(
        "invsim_apikey",
        "API key for the Inventory Simulator service.",
        ""
    );

    public static readonly FakeConVar<string> File = new(
        "invsim_file",
        "Inventory data file to load when the plugin starts.",
        "inventories.json"
    );

    public static readonly FakeConVar<bool> IsWsEnabled = new(
        "invsim_ws_enabled",
        "Allow players to refresh their inventory using the !ws command.",
        false
    );

    public static readonly FakeConVar<bool> IsWsImmediately = new(
        "invsim_ws_immediately",
        "Apply skin changes immediately without requiring a respawn.",
        false
    );

    public static readonly FakeConVar<int> WsCooldown = new(
        "invsim_ws_cooldown",
        "Cooldown duration in seconds between inventory refreshes per player.",
        30
    );

    public static readonly FakeConVar<string> ChatPrefix = new(
        "invsim_chat_prefix",
        "Prefix displayed before chat messages.",
        ""
    );

    public static readonly FakeConVar<string> WsUrlPrintFormat = new(
        "invsim_ws_url_print_format",
        "URL format string displayed when using the !ws command.",
        "{Host}"
    );

    public static readonly FakeConVar<bool> IsWsLogin = new(
        "invsim_wslogin",
        "Allow players to authenticate with Inventory Simulator and display their login URL (not recommended).",
        false
    );

    public static readonly FakeConVar<bool> IsPersistInventory = new(
        "invsim_persist_inventory",
        "Keep a player's cached inventory after they disconnect.",
        false
    );

    public static readonly FakeConVar<bool> IsRequireInventory = new(
        "invsim_require_inventory",
        "Require the player's inventory to be fetched before allowing them to join the game.",
        false
    );

    public static readonly FakeConVar<bool> IsSprayEnabled = new(
        "invsim_spray_enabled",
        "Enable spraying via the !spray command and/or use key.",
        true
    );

    public static readonly FakeConVar<bool> IsSprayOnUse = new(
        "invsim_spray_on_use",
        "Apply spray when the player presses the use key.",
        false
    );

    public static readonly FakeConVar<int> SprayCooldown = new(
        "invsim_spray_cooldown",
        "Cooldown duration in seconds between sprays per player.",
        30
    );

    public static readonly FakeConVar<bool> IsSprayChangerEnabled = new(
        "invsim_spraychanger_enabled",
        "Replace the player's vanilla spray with their equipped graffiti.",
        false
    );

    public static readonly FakeConVar<bool> IsStatTrakIgnoreBots = new(
        "invsim_stattrak_ignore_bots",
        "Ignore StatTrak kill count increments for bot kills.",
        true
    );

    public static readonly FakeConVar<bool> IsFallbackTeam = new(
        "invsim_fallback_team",
        "Allow using skins from any team (prioritizes current team first).",
        false
    );

    public static readonly FakeConVar<int> MinModels = new(
        "invsim_minmodels",
        "Enable player agents (0 = enabled, 1 = use map models per team, 2 = SAS & Phoenix).",
        0
    );

    /// <summary>
    /// Whether to hook CCSPlayerInventory::GetItemInLoadout.
    ///
    /// <b>Off by default, because it was crashing the server.</b> On 19 and 20
    /// August the game segfaulted the moment a player picked a team — a
    /// spectator with no weapons, so nothing to do with giving items — and
    /// removing every hook in this plugin was what stopped it. This is the hook
    /// that fires on precisely that event: the game reads a player's loadout,
    /// and the post-hook walks three hardcoded offsets into raw memory
    /// (m_pSOCache, then m_Owner, then a PtrToStructure) before it has done
    /// anything else. If one of those is wrong for the current build, that is a
    /// segfault with no managed exception, which is exactly the signature.
    ///
    /// The offsets and the signature both match upstream, so upstream is stale
    /// too and there is nothing to copy. Until somebody dumps the real ones,
    /// this is the switch that keeps the server up.
    ///
    /// What it costs: weapon paints still work, because those go on through the
    /// GiveNamedItem hook. Knives, gloves and agents come from the loadout read
    /// and will not.
    /// </summary>
    public static readonly FakeConVar<bool> IsGetItemInLoadoutHooked = new(
        "invsim_hook_getiteminloadout",
        "Hook CCSPlayerInventory::GetItemInLoadout (knives/gloves/agents). Suspected crash source — see the plugin notes.",
        false
    );

    /// <summary>
    /// Whether to hook CCSPlayerController::ProcessUsercmds.
    ///
    /// The other signature of ours that gets a detour, and the second suspect if
    /// turning the one above off is not enough. Its body returns immediately
    /// unless invsim_spray_on_use is set — but a detour installed on the wrong
    /// address is dangerous whether or not the body does anything, and this one
    /// is called for every player every tick.
    /// </summary>
    public static readonly FakeConVar<bool> IsProcessUsercmdsHooked = new(
        "invsim_hook_processusercmds",
        "Hook CCSPlayerController::ProcessUsercmds (spray-on-use). Turn off to rule it out as a crash source.",
        true
    );

    /// <summary>
    /// How far into the GiveNamedItem hook body to go. 0 = not at all.
    ///
    /// <b>This is a bisect knob, and it is live.</b> The plugin segfaults the
    /// server when a player picks a team, and the hook body reaches five
    /// separate byte-pattern natives before it is done — any one of which, if
    /// its signature has gone stale, is a crash with no managed exception. A
    /// convar changes at runtime, so walking these stages costs a team change
    /// each rather than a server restart each:
    ///
    ///   0  return immediately (is the detour itself safe?)
    ///   1  + GetController and the InventoryServices check (schema only)
    ///   2  + GetItemSchema()                       [native: GetItemSchema]
    ///   3  + GetItemDefinitionByName()             [native: CEconItemSchema::…]
    ///   4  + read the item def and match the loadout slot (managed only)
    ///   5  + allocate the CEconItemView and run its constructor
    ///                                              [native: CEconItemView ctor,
    ///                                               sized by Schema.GetClassSize]
    ///   6  + fill the view in                      [native: CAttributeList::
    ///                                               SetOrAddAttributeValueByName]
    ///   7  + hand it to the game                   [hook.SetParam(3, …)]
    ///
    /// 7 is the plugin's real behaviour. Anything less means weapons come out
    /// unskinned, which is the point: find the stage that kills it, and the
    /// answer is the native that stage added. 5, 6 and 7 were a single stage
    /// until it turned out to be the only one that crashes, so it was split
    /// along the three natives inside it.
    /// </summary>
    public static readonly FakeConVar<int> SkinStage = new(
        "invsim_skin_stage",
        "How far into the GiveNamedItem hook to run (0-7). 7 is full skin application; lower stages bisect the crash.",
        0
    );

    /// <summary>
    /// The same, for the GetItemInLoadout hook — knives, gloves and agents.
    ///
    ///   0  return immediately
    ///   1  + CCSPlayerInventory.IsValid          [reads m_pSOCache at +104]
    ///   2  + SOCache.Owner.SteamID and the player lookup
    ///                                            [reads m_Owner at +40, PtrToStructure]
    ///   3  + read the item definition index and match the loadout slot
    ///   4  + build the CEconItemView and return it
    ///
    /// Only reached at all when invsim_hook_getiteminloadout is on.
    /// </summary>
    public static readonly FakeConVar<int> LoadoutStage = new(
        "invsim_loadout_stage",
        "How far into the GetItemInLoadout hook to run (0-4). 4 is full behaviour; lower stages bisect the crash.",
        0
    );

    /// <summary>
    /// Log every attribute name before it is handed to the game.
    ///
    /// invsim_skin_stage narrowed the crash to ApplyAttributes; this is what
    /// turns that into a name. The attribute names are built from inventory
    /// data — "sticker slot 3 wear", "keychain slot 0 seed" — so a slot number
    /// the schema does not have produces a name that does not resolve, and
    /// SetOrAddAttributeValueByName is a native being asked to look it up. The
    /// website already hit the harmless version of this once: charms were filed
    /// under keychain slot 5 to share a UI picker, "keychain slot 5 id" is not
    /// an attribute, and charms silently never appeared.
    ///
    /// Printed immediately before the call, so the last line in the console is
    /// the one that killed the server.
    /// </summary>
    /// <summary>
    /// 0 off, 1 one line per weapon, 2 also one line per attribute.
    ///
    /// 1 is the useful level: what skin, seed, wear and placement went onto
    /// which weapon, and by which method. 2 was what found the crash and is
    /// three lines per weapon per spawn, so it is not somewhere to leave things.
    /// </summary>
    public static readonly FakeConVar<int> AttributeTrace = new(
        "invsim_attr_trace",
        "Console logging: 0 off, 1 a line per weapon, 2 a line per attribute.",
        0
    );


    /// <summary>
    /// Extra bytes to allocate for a CEconItemView beyond what the schema says.
    ///
    /// The buffer is sized by CounterStrikeSharp's Schema.GetClassSize and then
    /// written by a constructor we reach through a byte pattern of our own. Those
    /// two can disagree — a class that grew in a CS2 update, a stale pattern
    /// landing on a constructor for something bigger — and if the constructor
    /// writes past the end, the corruption does not show up until something uses
    /// the object. Which is exactly the shape of this crash: the constructor
    /// returns cleanly, and the first attribute set afterwards kills the server.
    ///
    /// Live, so over-allocating can be tried without a restart. If a generous
    /// value makes the crash go away, the size was the problem.
    /// </summary>
    public static readonly FakeConVar<int> EconAllocExtra = new(
        "invsim_econ_alloc_extra",
        "Extra bytes to allocate per CEconItemView beyond the schema size (crash diagnostic).",
        0
    );

    /// <summary>
    /// How to get a player's skin onto a weapon.
    ///
    ///   0  the donor's way: allocate a CEconItemView, run the game's
    ///      constructor over it, fill it in, and hand it to GiveNamedItem as
    ///      the item to use.
    ///   1  fill in the CEconItemView the game made, from inside the
    ///      GiveNamedItem post-hook, using the weapon that call returned.
    ///   2  the same, but after the player has finished spawning, walking
    ///      WeaponServices.MyWeapons the way RegiveWeapons does.
    ///   3  identity through GiveNamedItem on a detached view, appearance on the
    ///      live weapon afterwards.
    ///   4  both, on a view copied from one the game made, through GiveNamedItem.
    ///
    /// 0 segfaults this server, and the bisect says why: the attribute native
    /// is fine — css_invsim_attrtest calls it on a game-owned item view and
    /// the server lives — but the same call on the view we construct kills it.
    /// So the object is the problem, not the function, and the way out is to
    /// stop constructing one. The game makes a perfectly good CEconItemView for
    /// every weapon it creates; 1 waits for that and writes into it.
    ///
    /// 1 crashed too, which narrowed it further rather than wasting the trip.
    /// css_invsim_attrtest writes to a weapon the player is already holding and
    /// survives; 1 writes to the weapon GiveNamedItem just returned, from inside
    /// that call, and does not. Either the value it takes as a weapon is not one,
    /// or the weapon is not finished being made yet. 2 avoids both questions: it
    /// waits until the player has spawned and then walks MyWeapons, which is the
    /// traversal RegiveWeapons has always used here, on weapons that are done.
    ///
    /// <b>Why 3 exists.</b> Every result so far splits along one line: identity
    /// and appearance want different objects, and no single object takes both.
    ///
    ///   SetOrAddAttributeValueByName on a detached view  crashes  (0)
    ///   the same native on a live weapon                 fine     (2 at 256, attrtest)
    ///   ItemDefinitionIndex on a live weapon             crashes  (2 at attr_stage 0)
    ///   the rest of identity on a live weapon            unrenderable (2 at 381)
    ///
    /// The first two say appearance belongs on a live weapon. The second two say
    /// identity does not — it belongs on a view the game has not built anything
    /// around yet, which is exactly what GiveNamedItem's fourth parameter is
    /// for. So 3 sends each half where it works: the detached view carries what
    /// the item IS, the weapon the game then creates carries what it LOOKS LIKE.
    ///
    /// <b>Why 3 was not the end.</b> It stopped the crashing and got identity
    /// working — the right knife appears, names and StatTrak prefixes show — and
    /// no paint rendered for anyone, including locally. CounterStrikeSharp says
    /// why: it warns that CBasePlayerWeapon:m_AttributeManager is not a
    /// networked field, so SetStateChanged on it is a no-op and an attribute set
    /// after the entity exists is never sent to a single client. Appearance can
    /// only be applied at creation, which is what upstream's fourth parameter is
    /// for and why upstream applies everything before the give.
    ///
    /// Which puts appearance back on a detached view, the thing that crashes. 4
    /// is the way out: copy a view the game made, using CEconItemView::operator=,
    /// and the copy inherits whatever filled-in state made the game's own views
    /// safe to write attributes into. SchemaHelper takes that template from the
    /// first live weapon it sees and keeps it for the map.
    ///
    /// 4 falls back to 3 until a template has been taken, so the first spawn of
    /// a map gets identity without paint rather than nothing.
    ///
    /// 0 is kept because it is what upstream does and what worked here until
    /// this week, and a build where it works again should be able to go back.
    /// </summary>
    public static readonly FakeConVar<int> SkinMethod = new(
        "invsim_skin_method",
        "0 = upstream (crashes); 1 = give post-hook (crashes); 2 = after spawn (no identity); 3 = identity detached + appearance live (no paint renders); 4 = both, on a view copied from a real one.",
        4
    );

    /// <summary>
    /// Which fields ApplyAttributes is allowed to write. A bitmask, and live.
    ///
    /// <b>Why a mask and not a stage.</b> The stage knob split ApplyAttributes
    /// at the point where it starts calling natives, on the assumption that the
    /// natives were the danger. They are not: with every native switched off —
    /// no RemoveAll, no SetOrAddAttributeValueByName — writing only the plain
    /// schema fields still took the server down. So the seam is somewhere in
    /// those writes, and they need to be individually switchable rather than
    /// all-or-nothing.
    ///
    ///     1  Initialized          32  m_iInventory + m_iTeamNumber
    ///     2  ItemDefinitionIndex  64  CustomName
    ///     4  ItemID + low + high 128  clear the attribute list first
    ///     8  AccountID           256  the attributes themselves
    ///    16  EntityQuality
    ///
    /// 511 is everything, which is what the donor does and what crashes here.
    ///
    /// The default is 256: set the attributes, touch no identity field. That is
    /// a hypothesis with evidence behind it. css_invsim_attrtest sets one
    /// attribute on a live weapon and survives; IncrementWeaponStatTrak has set
    /// "kill eater" on live weapons here for months and survives. What neither
    /// does is rewrite what the item *is* after the game has built an entity
    /// around it — and ItemDefinitionIndex in particular tells the game which
    /// item definition this is, so changing it under a weapon that already
    /// exists leaves the entity and its econ item disagreeing about what they
    /// are. Upstream gets away with setting it because upstream sets it on a
    /// detached view *before* the weapon is built from it.
    /// </summary>
    public static readonly FakeConVar<int> AttributeFields = new(
        "invsim_attr_fields",
        "Bitmask of what ApplyAttributes may write (1 init, 2 def, 4 itemid, 8 account, 16 quality, 32 team, 64 name, 128 clear, 256 attributes). 511 = everything.",
        383
    );

    /// <summary>
    /// Whether knives are skinned through the GiveNamedItem hook.
    ///
    /// <b>Off, and this is the one place we deliberately differ from upstream's
    /// call site while keeping its architecture.</b> A knife is the only item
    /// whose definition index genuinely has to change — you are given
    /// weapon_knife_t and the econ item has to say Karambit — and on this build
    /// handing GiveNamedItem a view that disagrees with the entity it is
    /// building segfaults the server. It did so at 21:25 on 20 August, on the
    /// line "give weapon_knife_t def=59 ... paint=413", which is a Karambit
    /// skin on a default knife.
    ///
    /// Guns are unaffected because their definition never changes: an AK skin is
    /// still an AK, so the view and the entity agree.
    ///
    /// Knives, gloves and agents belong to CCSPlayerInventory::GetItemInLoadout
    /// anyway — that is where the game asks what is in a loadout, before it has
    /// built anything, and where upstream substitutes them. It also has a real
    /// item view of the right item to copy from, which is what method 4 needs
    /// and what a single shared template cannot be.
    /// </summary>
    public static readonly FakeConVar<bool> IsMeleeSkinnedViaGive = new(
        "invsim_skin_melee_via_give",
        "Skin knives through the GiveNamedItem hook. Off: they go through GetItemInLoadout instead, which is where they belong.",
        false
    );

    /// <summary>
    /// A SteamID64 that bots borrow an inventory from. Empty = off.
    ///
    /// <b>This is a test harness, and it exists because the alternative was
    /// costing a person their day.</b> Every skin bug in this plugin needs a
    /// player who owns skins to spawn and be handed a weapon, and bots are
    /// skipped everywhere because their SteamID is 0 — so every single
    /// hypothesis had to be relayed through somebody sitting in the server,
    /// crashing it, and reading the console back. With this set, a bot fetches
    /// that player's inventory and goes down the identical code path, so the
    /// whole loop is bot_add, mp_restartgame, read the console.
    ///
    /// Off by default and inert when off: with it empty, every call below
    /// returns exactly what it returned before this existed. It is deliberately
    /// a string rather than a number so that "unset" is unambiguous.
    /// </summary>
    public static readonly FakeConVar<string> BotSteamId = new(
        "invsim_bot_steamid",
        "TEST ONLY: SteamID64 whose inventory bots borrow, so skins can be exercised without a human. Empty = off.",
        ""
    );

    public static void Initialize(BasePlugin plugin)
    {
        plugin.RegisterFakeConVars(typeof(ConVars));
    }
}
