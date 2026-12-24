using Dalamud.Hooking;
using ECommons.DalamudServices;
using FFXIVClientStructs.FFXIV.Client.Game;
using System;
using System.Collections.Generic;

namespace YABOT.Helpers;

/// <summary>One UseAction hook shared by every feature that needs to see action presses.</summary>
public static unsafe class UseActionHook
{
    /// <summary>Runs before the game handles the action. Return true to swallow it.
    /// <paramref name="mode"/> tells a hotbar press from a macro line or a queued action going out.</summary>
    public delegate bool Handler(ActionManager* am, ActionType type, uint id, ulong target, ActionManager.UseActionMode mode);

    private delegate bool UseActionDelegate(ActionManager* self, ActionType actionType, uint actionID, ulong targetID, uint a4, uint a5, uint a6, void* a7);

    private static Hook<UseActionDelegate>? hook;
    private static readonly List<Handler> Handlers = [];

    public static void Subscribe(Handler handler)
    {
        Handlers.Add(handler);
        hook ??= Svc.Hook.HookFromAddress<UseActionDelegate>((nint)ActionManager.MemberFunctionPointers.UseAction, Detour);
        hook.Enable();
    }

    public static void Unsubscribe(Handler handler)
    {
        Handlers.Remove(handler);
        if (Handlers.Count > 0) return;
        hook?.Dispose();
        hook = null;
    }

    private static bool Detour(ActionManager* self, ActionType actionType, uint actionID, ulong targetID, uint a4, uint a5, uint a6, void* a7)
    {
        try
        {
            // copy: a handler calling UseAction re-enters this detour
            foreach (var handler in Handlers.ToArray())
                // a5 is the mode, after extraParam
                if (handler(self, actionType, actionID, targetID, (ActionManager.UseActionMode)a5))
                    return false;
        }
        catch (Exception ex)
        {
            Svc.Log.Error(ex, "[YABOT][UseActionHook] handler failed, running the original action anyway");
        }

        // always call Original with untouched arguments on the default path
        return hook!.Original(self, actionType, actionID, targetID, a4, a5, a6, a7);
    }
}
