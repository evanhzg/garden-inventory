/*---------------------------------------------------------------------------------------------
 *  Copyright (c) Ian Lucas. All rights reserved.
 *  Licensed under the MIT License. See License.txt in the project root for license information.
 *--------------------------------------------------------------------------------------------*/

using System.Collections.Concurrent;
using CounterStrikeSharp.API;
using CounterStrikeSharp.API.Core;

namespace InventorySimulator;

public static class CSS
{
    public static BasePlugin Plugin { get; set; } = null!;

    // Global pin-bag: keeps any delegate alive until after the engine fires it.
    // Without this the GC can collect a lambda passed to NextWorldUpdate/RunOnTick
    // before the engine calls it, causing the "garbage collected delegate" crash.
    private static readonly ConcurrentDictionary<Action, bool> _pinBag = new();

    public static void Initialize(BasePlugin plugin)
    {
        Plugin = plugin;
    }

    /// <summary>
    /// Wraps <see cref="Server.NextWorldUpdate"/> so the delegate is pinned in
    /// the managed heap for the duration of the callback.
    /// </summary>
    public static void NextWorldUpdate(Action callback)
    {
        Action wrapper = null!;
        wrapper = () =>
        {
            _pinBag.TryRemove(wrapper, out _);
            callback();
        };
        _pinBag[wrapper] = true;
        Server.NextWorldUpdate(wrapper);
    }

    /// <summary>
    /// Wraps <see cref="Server.RunOnTick"/> so the delegate is pinned in
    /// the managed heap for the duration of the callback.
    /// </summary>
    public static void RunOnTick(int tick, Action callback)
    {
        Action wrapper = null!;
        wrapper = () =>
        {
            _pinBag.TryRemove(wrapper, out _);
            callback();
        };
        _pinBag[wrapper] = true;
        Server.RunOnTick(tick, wrapper);
    }

    /// <summary>
    /// Wraps <see cref="Server.NextFrame"/> so the delegate is pinned in
    /// the managed heap for the duration of the callback.
    /// </summary>
    public static void NextFrame(Action callback)
    {
        Action wrapper = null!;
        wrapper = () =>
        {
            _pinBag.TryRemove(wrapper, out _);
            callback();
        };
        _pinBag[wrapper] = true;
        Server.NextFrame(wrapper);
    }
}
