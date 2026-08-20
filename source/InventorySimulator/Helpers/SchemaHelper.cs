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

        var ptr = Marshal.AllocHGlobal(size);
        unsafe
        {
            NativeMemory.Clear((void*) ptr, (nuint) size);
        }

        Natives.CEconItemView_Constructor.Invoke(ptr);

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
            Natives.CEconItemView_OperatorEquals.Invoke(ptr, copyFrom);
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
