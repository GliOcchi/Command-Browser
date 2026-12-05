using System;
using System.Collections.Generic;
using HarmonyLib;
using RoR2;
using UnityEngine;

namespace CommandBrowser;

internal static class InputGuard
{
    internal static readonly HashSet<BrowserPanel> Panels = new HashSet<BrowserPanel>();
    private static readonly Dictionary<LocalUser, int> ReleaseFrames = new Dictionary<LocalUser, int>();
    private static Action<PlayerCharacterMasterController> suppressButtons;

    internal static void Initialize()
    {
        // The containing ButtonBuffer type is private, even though its methods are public.
        // Invoke the game's private aggregate method through a cached reflection delegate.
        var method = AccessTools.Method(typeof(PlayerCharacterMasterController), "SuppressAllButtonsUntilReleased")
            ?? throw new MissingMethodException("PlayerCharacterMasterController.SuppressAllButtonsUntilReleased");
        suppressButtons = AccessTools.MethodDelegate<Action<PlayerCharacterMasterController>>(method);
    }

    internal static void Release(LocalUser owner)
    {
        if (owner != null) ReleaseFrames[owner] = Time.frameCount + 2;
    }

    internal static bool Blocks(NetworkUser user)
    {
        if (!Application.isFocused || !user || user.localUser == null) return false;
        if (ReleaseFrames.TryGetValue(user.localUser, out int frame))
        {
            if (Time.frameCount <= frame) return true;
            ReleaseFrames.Remove(user.localUser);
        }
        foreach (BrowserPanel panel in Panels)
            if (panel && panel.isActiveAndEnabled && panel.CapturesInput && panel.Owner == user.localUser) return true;
        return false;
    }

    internal static void CanSend(NetworkUser networkUser, ref bool __result)
    {
        if (Blocks(networkUser)) __result = false;
    }

    internal static void Buffers(PlayerCharacterMasterController __instance)
    {
        if (!Blocks(__instance.networkUser)) return;
        // Preserve vanilla release suppression. A key held through menu close must be released first.
        suppressButtons(__instance);
    }

    internal static void Clear(PlayerCharacterMasterController __instance, InputBankTest ___bodyInputs)
    {
        if (!Blocks(__instance.networkUser) || !___bodyInputs) return;
        // Final bank gate remains effective even if a UI-passthrough mod changes CanSendBodyInput.
        ___bodyInputs.moveVector = Vector3.zero;
        ___bodyInputs.SetRawMoveStates(Vector2.zero);
        ___bodyInputs.skill1.PushState(false);
        ___bodyInputs.skill2.PushState(false);
        ___bodyInputs.skill3.PushState(false);
        ___bodyInputs.skill4.PushState(false);
        ___bodyInputs.interact.PushState(false);
        ___bodyInputs.jump.PushState(false);
        ___bodyInputs.sprint.PushState(false);
        ___bodyInputs.rawSprintInput.PushState(false);
        ___bodyInputs.activateEquipment.PushState(false);
        ___bodyInputs.activateKeyItem.PushState(false);
        ___bodyInputs.ping.PushState(false);
        ___bodyInputs.keyItemNextElement.PushState(false);
        ___bodyInputs.keyItemPrevElement.PushState(false);
    }
}
