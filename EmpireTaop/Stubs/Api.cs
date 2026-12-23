// Names and signatures of the few members of These Are Our People (by Asunib,
// https://steamcommunity.com/sharedfiles/filedetails/?id=3840043127) that the bridge calls.
// Declarations only: none of the mod's code is here.
using System.Collections.Generic;
using Outposts;
using RimWorld;
using RimWorld.Planet;
using Verse;

#pragma warning disable CS0649, CS0626

namespace TheseAreOurPeople
{
    public enum BandPurpose : byte { Raid, Trade, Reinforce, Muster, Expand }

    public class FactionBand
    {
        public int id;
        public Faction faction;
        public PlanetTile destination;
        public int strength;
        public BandPurpose purpose;
        public bool spent;
    }

    public static class Bands
    {
        public static FactionBand Send(Faction f, PlanetTile from, PlanetTile to, BandPurpose purpose, int strength,
            int knownTiles, int ownerId, bool ordered) => null;
    }

    public class WorldComponent_Bands : WorldComponent
    {
        public WorldComponent_Bands(World world) : base(world) { }
        public static WorldComponent_Bands Current => null;
        public List<FactionBand> All => null;
    }

    public abstract class WarCamp : WorldObject
    {
        public int strength;
        public void Withdraw() { }
    }

    public class BandSiege : WarCamp
    {
        public int resolveTick;
        public PlanetTile besieging;
        public static void Begin(FactionBand band, Settlement target) { }
        public static void BeginOnPost(FactionBand band, Outpost post) { }
    }

    public class BandMarker : WorldObject
    {
        public int bandId;
        public bool Seen => false;
    }

    public static class DefectedHoldings
    {
        public static void Retake(FactionBand band, Outpost post) { }
    }
}
