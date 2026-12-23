// Copyright (C) 2026 kakagkai. GPL-3.0, see LICENSE.
using System.Reflection;
using HarmonyLib;
using Outposts;
using RimWar;
using RimWar.Planet;

namespace EmpireRimWarBridge.VoeOutposts;

/// <summary>Loaded only with Empire Refactored: Outposts &amp; Settlements, which resolves the battles.</summary>
[StaticConstructorOnStartup]
public static class OutpostInit
{
    static OutpostInit()
    {
        int failed = BridgeInit.PatchAll(new Harmony("kakagkai.empire.rimwar.outposts"), Assembly.GetExecutingAssembly());
        BridgeLog.Message("outpost attacks loaded" + (failed > 0 ? $", {failed} patch(es) failed" : ""));
    }
}

/// <summary>
/// Rim War only knows settlements. When it sends out an attacking warband, this may point it at one of
/// the player's outposts instead. No extra warbands are created, and a warband that was not already
/// aimed at the player has to pass the same limits Rim War uses for attacks on the player.
/// </summary>
[HarmonyPatch(typeof(WorldUtility), nameof(WorldUtility.CreateWarband))]
public static class Patch_SendWarbandToOutpost
{
    private static void Prefix(RimWarData rwd, Settlement parentSettlement, PlanetTile startingTile,
        ref WorldObject destination, bool _launched)
    {
        if (!BridgeSettings.attackOutposts || _launched) return;

        Faction attacker = rwd?.RimWarFaction;
        Faction targetFaction = destination?.Faction;
        if (attacker is null || targetFaction is null || destination is Outpost) return;
        if (!attacker.HostileTo(Faction.OfPlayer)) return;
        // Same faction or not hostile: a reinforcement or a unit on its way home, not an attack.
        if (targetFaction == attacker || !targetFaction.HostileTo(attacker)) return;
        if (!Rand.Chance(BridgeSettings.outpostChance)) return;

        bool alreadyAgainstPlayer = targetFaction == Faction.OfPlayer || WorldUtility.IsVassalFaction(targetFaction);
        RimWarSettlementComp source = parentSettlement?.GetComponent<RimWarSettlementComp>();
        if (!alreadyAgainstPlayer && !MayAttackPlayer(rwd, source)) return;

        Outpost outpost = OutpostTargets.Pick(startingTile);
        if (outpost is null) return;

        destination = outpost;
        if (!alreadyAgainstPlayer) SpendHeat(source);
    }

    /// <summary>The checks of Rim War's SettlementActionJob.BlockedByPlayerGates for a player target.</summary>
    private static bool MayAttackPlayer(RimWarData rwd, RimWarSettlementComp source)
    {
        WorldComponent_PowerTracker tracker = WorldUtility.Get_WCPT();
        if (tracker is null || source is null) return false;
        if (tracker.preventActionsAgainstPlayerUntilTick > Find.TickManager.TicksGame) return false;
        return source.PlayerHeat >= tracker.minimumHeatForPlayerAction || rwd.IsAtWarWith(Faction.OfPlayer);
    }

    /// <summary>Same bookkeeping as SettlementActionJob.ApplyHostileActionHeat for a player target.</summary>
    private static void SpendHeat(RimWarSettlementComp source)
    {
        WorldComponent_PowerTracker tracker = WorldUtility.Get_WCPT();
        source.PlayerHeat = 0;
        tracker.minimumHeatForPlayerAction += tracker.GetHeatForAction(RimWarAction.Warband);
    }
}

/// <summary>A warband that reaches an outpost starts an Empire battle there; the unit is used up, as at a settlement.</summary>
[HarmonyPatch(typeof(Warband), nameof(Warband.ArrivalAction))]
public static class Patch_WarbandReachesOutpost
{
    private static bool Prefix(Warband __instance)
    {
        if (__instance.DestinationTarget is not Outpost outpost) return true;

        IRaidTarget target = RaidTargetRegistry.FindByWorldObject(outpost);
        bool canAttack = target is not null && !target.IsUnderAttack && __instance.Faction is not null
            && outpost.Faction == Faction.OfPlayer && __instance.Faction.HostileTo(Faction.OfPlayer);

        if (canAttack)
        {
            // Same scale as Empire uses for Rim War units at settlements, minus the damage taken on the way.
            double level = Math.Max(1.0, Math.Sqrt(Math.Max(1, __instance.EffectivePoints)) / 20.0);
            MilitaryForce force = MilitaryOperationsUtil.BuildAttackForce(__instance.Faction, level);
            MilitaryOperationsUtil.AttackRaidTarget(force, target, __instance.Faction);
            __instance.ImmediateDestroy();
            return false;
        }

        // Peace was made, or the outpost is already under attack: go home.
        if (__instance.ParentSettlement is { Destroyed: false } home) __instance.DestinationTarget = home;
        else __instance.ImmediateDestroy();
        return false;
    }
}

public static class OutpostTargets
{
    /// <summary>A random player outpost in range, nearer ones more likely. Null when none qualifies.</summary>
    public static Outpost Pick(PlanetTile from)
    {
        if (!from.Valid) return null;

        List<WorldObject> all = Find.WorldObjects.AllWorldObjects;
        HashSet<WorldObject> taken = all.OfType<Warband>().Select(w => w.DestinationTarget).Where(t => t is Outpost).ToHashSet();
        List<(Outpost outpost, float distance)> candidates = [];

        foreach (WorldObject worldObject in all)
        {
            if (worldObject is not Outpost outpost || outpost.Faction != Faction.OfPlayer) continue;
            if (outpost.Tile.Layer != from.Layer || taken.Contains(outpost)) continue;

            float distance = Find.WorldGrid.ApproxDistanceInTiles(from, outpost.Tile);
            if (distance > BridgeSettings.outpostRange) continue;

            IRaidTarget target = RaidTargetRegistry.FindByWorldObject(outpost);
            if (target is null || target.IsUnderAttack) continue;
            candidates.Add((outpost, distance));
        }

        while (candidates.TryRandomElementByWeight(c => 1f / (1f + c.distance), out (Outpost outpost, float distance) pick))
        {
            if (Find.WorldReachability.CanReach(from, pick.outpost.Tile)) return pick.outpost;
            candidates.Remove(pick);
        }
        return null;
    }
}
