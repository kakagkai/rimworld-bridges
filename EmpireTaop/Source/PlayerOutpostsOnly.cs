// Copyright (C) 2026 kakagkai. GPL-3.0, see LICENSE.
using System.Collections;
using System.Reflection;
using System.Reflection.Emit;
using EmpireVOE;
using HarmonyLib;
using Outposts;

namespace EmpireTaopBridge;

public static class PlayerOutposts
{
    public static bool Owns(WorldObject worldObject) => worldObject.Faction == Faction.OfPlayer;

    /// <summary>Stands in for Enumerable.OfType&lt;Outpost&gt;() in the methods patched below.</summary>
    public static IEnumerable<Outpost> Of(IEnumerable worldObjects) =>
        worldObjects.OfType<Outpost>().Where(Owns);
}

/// <summary>
/// These Are Our People gives other factions outposts built on the same class as the player's (VEF's Outpost).
/// Outposts &amp; Settlements collects every Outpost on the map in these places without checking the owner, so
/// foreign ones show up in its lists and can even be linked to the player's settlements.
/// </summary>
[HarmonyPatch]
public static class Patch_ListPlayerOutpostsOnly
{
    private static readonly MethodInfo AnyOutpost =
        AccessTools.Method(typeof(Enumerable), nameof(Enumerable.OfType)).MakeGenericMethod(typeof(Outpost));

    private static readonly MethodInfo OwnOutposts = AccessTools.Method(typeof(PlayerOutposts), nameof(PlayerOutposts.Of));

    private static IEnumerable<MethodBase> TargetMethods()
    {
        // The Outposts tab of the Empire window.
        yield return AccessTools.Method(typeof(OutpostMainTab), "DrawByOutpost");
        // The delivery and financing menus of a settlement, and whether their buttons are shown.
        yield return AccessTools.Method(typeof(WorldObjectComp_OutpostLinks), "OutpostsByDistance");
        yield return AccessTools.EnumeratorMoveNext(
            AccessTools.Method(typeof(WorldObjectComp_OutpostLinks), nameof(WorldObjectComp_OutpostLinks.GetGizmos)));
        // Outposts a settlement can draw resources from.
        yield return AccessTools.Method(typeof(WorldObjectComp_ResourceLink), "GetLinkableOutpostsInRange");
        // The tally in the codex.
        yield return AccessTools.Method(typeof(CodexProvider_VOEOverview), nameof(CodexProvider_VOEOverview.GetDynamicContent));
    }

    private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions, MethodBase original)
    {
        int replaced = 0;
        foreach (CodeInstruction instruction in instructions)
        {
            if (instruction.opcode == OpCodes.Call && instruction.operand is MethodInfo called && called == AnyOutpost)
            {
                instruction.operand = OwnOutposts;
                replaced++;
            }
            yield return instruction;
        }
        if (replaced == 0)
            Log.Warning($"[Empire + TAOP] {original.DeclaringType?.Name}.{original.Name} no longer lists outposts the expected way; foreign ones may appear there.");
    }
}

/// <summary>
/// Every outpost registers itself as a target of enemy raids on the player, foreign ones too. The owner is not
/// known yet at that point, so the filter sits where Empire reads the list.
/// </summary>
[HarmonyPatch(typeof(RaidTargetRegistry), nameof(RaidTargetRegistry.Targets), MethodType.Getter)]
public static class Patch_RaidPlayerOutpostsOnly
{
    private static void Postfix(ref IReadOnlyList<IRaidTarget> __result)
    {
        if (__result.Any(IsForeignOutpost)) __result = __result.Where(t => !IsForeignOutpost(t)).ToList();
    }

    private static bool IsForeignOutpost(IRaidTarget target) =>
        target.WorldObject is Outpost outpost && !PlayerOutposts.Owns(outpost);
}
