// Copyright (C) 2026 kakagkai. GPL-3.0, see LICENSE.
using HarmonyLib;
using Outposts;
using TheseAreOurPeople;

namespace EmpireTaopBridge;

/// <summary>Empire's raid timer and the events of More Events both attack settlements through this method.</summary>
[HarmonyPatch(typeof(MilitaryOperationsUtil), nameof(MilitaryOperationsUtil.AttackPlayerSettlement))]
public static class Patch_SettlementAttackNeedsColumn
{
    private static bool Prefix(MilitaryForce attackingForce, WorldSettlementFC settlement, Faction enemyFaction, ref bool __result)
    {
        if (!BridgeSettings.attacksNeedColumns || WorldComponent_EmpireColumns.StartingBattle) return true;
        if (settlement?.MilitaryComp is null || WorldComponent_EmpireColumns.Current is not { } columns) return true;
        __result = columns.TrySend(attackingForce, settlement, enemyFaction);
        return false;
    }
}

[HarmonyPatch(typeof(MilitaryOperationsUtil), nameof(MilitaryOperationsUtil.AttackRaidTarget))]
public static class Patch_OutpostAttackNeedsColumn
{
    private static bool Prefix(MilitaryForce attackingForce, IRaidTarget target, Faction enemyFaction)
    {
        if (!BridgeSettings.attacksNeedColumns || WorldComponent_EmpireColumns.StartingBattle) return true;
        if (target?.WorldObject is not Outpost outpost || WorldComponent_EmpireColumns.Current is not { } columns) return true;
        columns.TrySend(attackingForce, outpost, enemyFaction);
        return false;
    }
}

/// <summary>TAOP sends columns home when four sieges are under way anywhere. An Empire attack goes ahead regardless.</summary>
[HarmonyPatch(typeof(Bands), "Siege")]
public static class Patch_EmpireColumnLaysSiege
{
    private static bool Prefix(FactionBand band)
    {
        if (WorldComponent_EmpireColumns.Current?.IsOurs(band.id) != true) return true;
        if (Find.WorldObjects.SettlementAt(band.destination) is not WorldSettlementFC settlement) return true;
        BandSiege.Begin(band, settlement);
        return false;
    }
}

[HarmonyPatch(typeof(BandSiege), nameof(BandSiege.Begin))]
public static class Patch_SiegeOfSettlementBegins
{
    private static void Postfix(FactionBand band, Settlement target) =>
        WorldComponent_EmpireColumns.Current?.Arrived(band, target);
}

[HarmonyPatch(typeof(BandSiege), nameof(BandSiege.BeginOnPost))]
public static class Patch_SiegeOfOutpostBegins
{
    private static void Postfix(FactionBand band, Outpost post) =>
        WorldComponent_EmpireColumns.Current?.Arrived(band, post);
}

/// <summary>TAOP lets every siege of an Empire settlement fail. Here the siege ends in an Empire battle instead.</summary>
[HarmonyPatch(typeof(BandSiege), "Resolve")]
public static class Patch_SiegeOfSettlementEnds
{
    private static bool Prefix(BandSiege __instance, Settlement target)
    {
        if (target is not WorldSettlementFC settlement || WorldComponent_EmpireColumns.Current is not { } columns) return true;
        // The camp waits while another battle is being fought there or a caravan is on its way to break the siege,
        // and TAOP asks again.
        if (settlement.MilitaryComp?.isUnderAttack == true || CaravanComing(__instance.Tile)) return false;
        if (!columns.StartBattle(__instance, settlement)) return true;
        __instance.Destroy();
        return false;
    }

    private static bool CaravanComing(PlanetTile camp) => Find.WorldObjects.Caravans
        .Any(c => c.IsPlayerControlled && c.pather is { Moving: true } && c.pather.Destination == camp);
}

/// <summary>
/// TAOP keeps at most four sieges in the world and sends the least newsworthy ones home. Those that carry an Empire
/// attack stay.
/// </summary>
[HarmonyPatch(typeof(Bands), "TrimSieges")]
public static class Patch_TrimSieges
{
    internal static bool Trimming { get; private set; }

    private static void Prefix() => Trimming = true;

    private static void Finalizer() => Trimming = false;
}

[HarmonyPatch(typeof(WarCamp), nameof(WarCamp.Withdraw))]
public static class Patch_KeepEmpireSieges
{
    private static bool Prefix(WarCamp __instance) => !Patch_TrimSieges.Trimming
        || __instance is not BandSiege siege || WorldComponent_EmpireColumns.Current?.IsOurs(siege) != true;
}

/// <summary>
/// TAOP besieges outposts only to take back those that defected to the player. A siege that carries an Empire attack
/// ends in an Empire battle; TAOP removes the camp itself right after this call.
/// </summary>
[HarmonyPatch(typeof(DefectedHoldings), nameof(DefectedHoldings.Retake))]
public static class Patch_SiegeOfOutpostEnds
{
    private static bool Prefix(FactionBand band, Outpost post)
    {
        WorldComponent_EmpireColumns columns = WorldComponent_EmpireColumns.Current;
        BandSiege siege = columns?.SiegeAt(post.Tile, band.faction);
        if (siege is null) return true;
        columns.StartBattle(siege, post);
        return false;
    }
}

/// <summary>To TAOP an Empire settlement is somebody else's, so its letter would be a neutral one or none at all.</summary>
[HarmonyPatch(typeof(BandSiege), "TellLaid")]
public static class Patch_TellPlayerOfSiege
{
    private static bool Prefix(BandSiege siege, Settlement target)
    {
        if (target is not WorldSettlementFC || siege.Faction is null) return true;
        int days = Math.Max(1, (siege.resolveTick - Find.TickManager.TicksGame) / GenDate.TicksPerDay);
        Find.LetterStack.ReceiveLetter("ETP_SiegeLabel".Translate(target.Label),
            "ETP_SiegeText".Translate(siege.Faction.NameColored, target.Label, days), LetterDefOf.ThreatBig, siege, siege.Faction);
        return false;
    }
}

/// <summary>TAOP hides columns the player has no intelligence on.</summary>
[HarmonyPatch(typeof(BandMarker), nameof(BandMarker.Seen), MethodType.Getter)]
public static class Patch_ShowEmpireColumns
{
    private static void Postfix(BandMarker __instance, ref bool __result)
    {
        if (!__result && BridgeSettings.showColumns)
            __result = WorldComponent_EmpireColumns.Current?.IsOurs(__instance.bandId) == true;
    }
}
