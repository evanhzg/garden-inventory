/*---------------------------------------------------------------------------------------------
 *  Copyright (c) Ian Lucas. All rights reserved.
 *  Licensed under the MIT License. See License.txt in the project root for license information.
 *--------------------------------------------------------------------------------------------*/

using System.Numerics;
using System.Runtime.InteropServices;
using CounterStrikeSharp.API;
using CounterStrikeSharp.API.Core;
using CounterStrikeSharp.API.Modules.Memory;
using Vector = CounterStrikeSharp.API.Modules.Utils.Vector;

namespace InventorySimulator;

public static class SchemaHelper
{
    private static bool _loggedAllocation;
    private static bool _loggedConstruction;

    /// <summary>
    /// A persistent CEconItemView copied from one the game made, used as the
    /// template every other constructed view is copied from.
    ///
    /// <b>Why this exists.</b> Setting an attribute on a view we construct from
    /// nothing segfaults the server; setting the same attribute on one the game
    /// made does not. The difference has to be inside the object — an attribute
    /// list whose storage the constructor leaves empty, which the game's own
    /// views have filled in. CEconItemView::operator= copies a whole view, so
    /// copying a real one gives our buffer that same filled-in state, and it
    /// only has to be done once: this copy is kept for the life of the map and
    /// every later view is copied from it rather than from a live weapon whose
    /// entity might go away underneath us.
    /// </summary>
    public static nint TemplateItemView { get; private set; }

    /// <summary>
    /// Take the template from the first game-made item view we are handed.
    /// Cheap and idempotent; callers can hand it every weapon they see.
    /// </summary>
    public static void EnsureTemplate(nint liveItemView)
    {
        if (TemplateItemView != nint.Zero || liveItemView == nint.Zero)
            return;

        try
        {
            TemplateItemView = CreateCEconItemView(liveItemView).Handle;
            Server.PrintToConsole(
                $"[InventorySimulator] template CEconItemView taken from a live weapon (0x{TemplateItemView:x}).");
        }
        catch (Exception error)
        {
            Server.PrintToConsole("[InventorySimulator] could not take a template item view: " + error.Message);
        }
    }

    /// <summary>Forget it, because the weapon it was copied from is gone.</summary>
    public static void ForgetTemplate() => TemplateItemView = nint.Zero;

    /// <summary>
    /// Allocate a CEconItemView and run the game's constructor over it.
    ///
    /// <b>The buffer is zeroed.</b> Marshal.AllocHGlobal hands back whatever was
    /// last in that memory, and this hands it straight to a constructor reached
    /// through a byte pattern of ours. If that constructor does not initialise
    /// every field — because the class grew, or because the pattern is landing
    /// somewhere else — the fields it skips keep the previous occupant's bytes,
    /// and the first thing to read one of them as a pointer dereferences
    /// garbage. Zeroing turns that from a wild pointer into a null one, which
    /// crashes far less often and far more legibly. It costs a memset per item
    /// per slot, once, since the result is cached.
    ///
    /// The size is the other half of the same worry: it comes from
    /// CounterStrikeSharp's schema while the constructor comes from our pattern,
    /// so invsim_econ_alloc_extra can pad it while that is being tested.
    /// </summary>
    public static CEconItemView CreateCEconItemView(nint copyFrom = 0)
    {
        var schemaSize = Schema.GetClassSize("CEconItemView");
        var extra = Math.Max(0, ConVars.EconAllocExtra.Value);
        var size = Math.Max(schemaSize, 0) + extra;

        // A schema that knows nothing about the class would otherwise ask for a
        // zero-byte buffer and hand it to a constructor.
        if (size <= 0)
            size = 1024;

        if (!_loggedAllocation)
        {
            _loggedAllocation = true;
            Server.PrintToConsole(
                $"[InventorySimulator] CEconItemView: schema size {schemaSize}, allocating {size} (extra {extra})");
        }

        var loud = ConVars.AttributeTrace.Value >= 2;
        if (loud) Server.PrintToConsole($"[InventorySimulator] view: allocating {size}");

        var ptr = Marshal.AllocHGlobal(size);
        unsafe
        {
            NativeMemory.Clear((void*) ptr, (nuint) size);
        }

        if (loud) Server.PrintToConsole($"[InventorySimulator] view: constructing at 0x{ptr:x}");
        Natives.CEconItemView_Constructor.Invoke(ptr);
        if (loud) Server.PrintToConsole("[InventorySimulator] view: constructed");

        // Did the constructor write anything?
        //
        // The buffer went in zeroed, so this is a direct question with a useful
        // answer either way. A real constructor leaves vtable pointers, sentinel
        // values and initialised containers behind — hundreds of non-zero bytes.
        // A byte pattern that has drifted onto some other function may return
        // without touching the buffer at all, and then every field anything reads
        // afterwards is a zero we put there ourselves. Nothing else in this
        // plugin can tell those two apart.
        if (!_loggedConstruction)
        {
            _loggedConstruction = true;
            var written = 0;
            for (var i = 0; i < size; i++)
            {
                if (Marshal.ReadByte(ptr, i) != 0)
                    written++;
            }
            Server.PrintToConsole(
                $"[InventorySimulator] CEconItemView ctor wrote {written} of {size} bytes " +
                (written == 0
                    ? "— NOTHING. The constructor pattern is not landing on a constructor."
                    : "(non-zero, so it did something)"));
        }

        if (copyFrom != nint.Zero)
        {
            if (loud) Server.PrintToConsole($"[InventorySimulator] view: operator= from 0x{copyFrom:x}");
            Natives.CEconItemView_OperatorEquals.Invoke(ptr, copyFrom);
            if (loud) Server.PrintToConsole("[InventorySimulator] view: copied");
        }

        if (loud) Server.PrintToConsole("[InventorySimulator] view: ready");
        return new CEconItemView(ptr);
    }

    public static CEconItemSchema? GetItemSchema()
    {
        var ptr = Natives.GetItemSchema.Invoke();
        var schema = new CEconItemSchema(ptr);
        return schema.IsValid ? schema : null;
    }

    public static Vector ToVector(Vector3 vec)
    {
        return new(vec.X, vec.Y, vec.Z);
    }
}
