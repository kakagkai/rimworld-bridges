// Copyright (C) 2026 kakagkai. GPL-3.0, see LICENSE.
using System.Reflection;
using HarmonyLib;

namespace EmpireRimWarBridge;

/// <summary>
/// Empire's raid timer picks an enemy and a target by weight and attacks at once. Skipping it leaves
/// AttackPlayerSettlement / AttackRaidTarget usable, so units that really arrive still start a battle.
/// </summary>
[HarmonyPatch(typeof(FactionFC), nameof(FactionFC.MilitaryTick))]
public static class Patch_NoRaidTimer
{
    private static bool Prefix() => !BridgeSettings.disableScriptedRaids;
}

/// <summary>Empire Refactored: More Events. The event still resolves, but no longer launches an attack.</summary>
[HarmonyPatch]
public static class Patch_NoEventAttacks
{
    private const string Handler = "FactionColonies.Events.FCEventHandlerExtension_TriggerAttack";

    private static bool Prepare() => AccessTools.TypeByName(Handler) is not null;

    private static MethodBase TargetMethod() => AccessTools.Method(AccessTools.TypeByName(Handler), "ResolveEvent");

    private static bool Prefix(ref bool __result)
    {
        if (!BridgeSettings.disableScriptedRaids) return true;
        __result = true;
        return false;
    }
}
