// Copyright (C) 2026 kakagkai. GPL-3.0, see LICENSE.
using Outposts;
using TheseAreOurPeople;

namespace EmpireTaopBridge;

/// <summary>One Empire attack that is on its way: first as a column on the map, then as its siege camp.</summary>
public class EmpireColumn : IExposable
{
    public int bandId;
    /// <summary>Null until the column has arrived.</summary>
    public BandSiege siege;
    public int startStrength;
    /// <summary>The force Empire rolled for the attack.</summary>
    public double level;
    public double efficiency;

    public void ExposeData()
    {
        Scribe_Values.Look(ref bandId, "bandId");
        Scribe_References.Look(ref siege, "siege");
        Scribe_Values.Look(ref startStrength, "startStrength");
        Scribe_Values.Look(ref level, "level");
        Scribe_Values.Look(ref efficiency, "efficiency");
    }
}

/// <summary>
/// Turns attacks that Empire starts out of nowhere into columns of These Are Our People. The column marches from one of
/// the attacker's settlements and lays siege; only when that siege ends does the Empire battle begin. A column or a camp
/// that is beaten on the way ends the attack, and one that is weakened attacks with less.
/// </summary>
public class WorldComponent_EmpireColumns(World world) : WorldComponent(world)
{
    private const int PruneInterval = 2500;
    private const int OriginsToTry = 5;
    // TAOP's own columns are 2-8 strong and its war camps march at 15.
    private const int MinStrength = 2;
    private const int MaxStrength = 15;
    private const double MaxReinforcement = 2.0;

    private List<EmpireColumn> columns = [];

    /// <summary>Set while a finished siege hands its attack back to Empire, so that attack is not turned into a column again.</summary>
    public static bool StartingBattle { get; private set; }

    public static WorldComponent_EmpireColumns Current => Find.World?.GetComponent<WorldComponent_EmpireColumns>();

    public override void ExposeData()
    {
        base.ExposeData();
        Scribe_Collections.Look(ref columns, "columns", LookMode.Deep);
        columns ??= [];
        if (Scribe.mode == LoadSaveMode.PostLoadInit) columns.RemoveAll(c => c is null);
    }

    public override void WorldComponentTick()
    {
        base.WorldComponentTick();
        if (columns.Count == 0 || Find.TickManager.TicksGame % PruneInterval != 0) return;
        List<FactionBand> bands = WorldComponent_Bands.Current?.All;
        columns.RemoveAll(c => c.siege is null
            ? bands is null || !bands.Any(b => b.id == c.bandId && !b.spent)
            : c.siege.Destroyed);
    }

    public bool IsOurs(int bandId) => columns.Any(c => c.siege is null && c.bandId == bandId);

    public bool IsOurs(BandSiege siege) => columns.Any(c => c.siege == siege);

    public BandSiege SiegeAt(PlanetTile tile, Faction attacker) =>
        columns.Select(c => c.siege).FirstOrDefault(s => s is { Destroyed: false } && s.besieging == tile && s.Faction == attacker);

    /// <summary>Sends a column to carry out <paramref name="force"/>. False when the attacker has no way to get there.</summary>
    public bool TrySend(MilitaryForce force, WorldObject target, Faction attacker)
    {
        List<FactionBand> bands = WorldComponent_Bands.Current?.All;
        if (force is null || attacker is null || bands is null) return false;

        PlanetTile to = target.Tile;
        List<WorldObject> all = Find.WorldObjects.AllWorldObjects;
        if (bands.Any(b => !b.spent && b.purpose == BandPurpose.Raid && b.destination == to)
            || all.OfType<BandSiege>().Any(s => s.besieging == to)) return false;

        int strength = StrengthFor(force.militaryLevel);
        IEnumerable<Settlement> origins = Find.WorldObjects.Settlements
            .Where(s => s.Faction == attacker && s.Tile.Layer == to.Layer)
            .OrderBy(s => Find.WorldGrid.ApproxDistanceInTiles(s.Tile, to))
            .Take(OriginsToTry);
        foreach (Settlement origin in origins)
        {
            if (!Find.WorldReachability.CanReach(origin.Tile, to)) continue;
            // -1: TAOP works out the route. ordered: Empire's attacks do not compete for TAOP's limit on columns.
            FactionBand band = Bands.Send(attacker, origin.Tile, to, BandPurpose.Raid, strength, -1, 0, true);
            if (band is null) continue;
            columns.Add(new EmpireColumn
            {
                bandId = band.id, startStrength = strength, level = force.militaryLevel, efficiency = force.militaryEfficiency
            });
            return true;
        }
        return false;
    }

    /// <summary>The column has become a siege camp, or has joined an ally's.</summary>
    public void Arrived(FactionBand band, WorldObject target)
    {
        EmpireColumn column = columns.FirstOrDefault(c => c.siege is null && c.bandId == band.id);
        if (column is null) return;
        List<BandSiege> sieges = Find.WorldObjects.AllWorldObjects.OfType<BandSiege>()
            .Where(s => s.besieging == target.Tile).ToList();
        column.siege = sieges.FirstOrDefault(s => s.Faction == band.faction) ?? sieges.FirstOrDefault();
        if (column.siege is null) columns.Remove(column);
    }

    /// <summary>Starts the Empire battle for a siege that has run its course. False if none could be started.</summary>
    public bool StartBattle(BandSiege siege, WorldObject target)
    {
        MilitaryForce force = ForceOf(siege);
        columns.RemoveAll(c => c.siege == siege);
        StartingBattle = true;
        try
        {
            if (target is WorldSettlementFC settlement)
                return MilitaryOperationsUtil.AttackPlayerSettlement(force, settlement, siege.Faction);

            IRaidTarget raidTarget = RaidTargetRegistry.FindByWorldObject(target);
            if (raidTarget is null || raidTarget.IsUnderAttack) return false;
            MilitaryOperationsUtil.AttackRaidTarget(force, raidTarget, siege.Faction);
            return true;
        }
        finally
        {
            StartingBattle = false;
        }
    }

    private MilitaryForce ForceOf(BandSiege siege)
    {
        List<EmpireColumn> parts = columns.Where(c => c.siege == siege).ToList();
        int startStrength = parts.Sum(c => c.startStrength);
        // A siege Empire did not order: size it by the column, the way StrengthFor sizes columns by level.
        if (startStrength <= 0)
            return MilitaryOperationsUtil.BuildAttackForce(siege.Faction, Math.Max(1, siege.strength - MinStrength));

        double left = Math.Min(MaxReinforcement, (double)siege.strength / startStrength);
        return new MilitaryForce(parts.Sum(c => c.level) * left, parts.Average(c => c.efficiency), null, siege.Faction);
    }

    private static int StrengthFor(double level) =>
        Math.Clamp((int)Math.Round(MinStrength + level), MinStrength, MaxStrength);
}
