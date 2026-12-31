// Colony Kill Counter for RimWorld 1.7
// Copyright (C) 2026 kakagkai. License: GPL-3.0, see LICENSE.
// Counts every kill made by the player's colony and by each colonist.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using Verse;

namespace ColonyKillCounter
{
    public enum VictimKind { Smart, Mech, Animal, Other }

    public class Tally : IExposable
    {
        public int smart;
        public int mechs;
        public int animals;
        public int other;

        public int Total { get { return smart + mechs + animals + other; } }

        public void Add(VictimKind kind, int n)
        {
            if (kind == VictimKind.Smart) smart += n;
            else if (kind == VictimKind.Mech) mechs += n;
            else if (kind == VictimKind.Animal) animals += n;
            else other += n;
        }

        public void ExposeData()
        {
            Scribe_Values.Look(ref smart, "smart", 0, false);
            Scribe_Values.Look(ref mechs, "mechs", 0, false);
            Scribe_Values.Look(ref animals, "animals", 0, false);
            Scribe_Values.Look(ref other, "other", 0, false);
        }
    }

    // One colonist, robot, animal, or the shared "turrets and traps" row.
    public class KillerRecord : IExposable
    {
        public string id;
        public string name;
        public string kind;
        public bool dead;
        public bool sold;
        public Tally tally = new Tally();

        public void ExposeData()
        {
            Scribe_Values.Look(ref id, "id", null, false);
            Scribe_Values.Look(ref name, "name", null, false);
            Scribe_Values.Look(ref kind, "kind", "Colonist", false);
            Scribe_Values.Look(ref dead, "dead", false, false);
            Scribe_Values.Look(ref sold, "sold", false, false);
            Scribe_Deep.Look(ref tally, "tally", new object[0]);
            if (tally == null) tally = new Tally();
        }
    }

    // How many were killed from one faction or one race.
    public class GroupCount : IExposable
    {
        public string key;
        public string label;
        public int count;

        public void ExposeData()
        {
            Scribe_Values.Look(ref key, "key", null, false);
            Scribe_Values.Look(ref label, "label", null, false);
            Scribe_Values.Look(ref count, "count", 0, false);
        }
    }

    public class KillCounterComponent : GameComponent
    {
        public const string DefencesId = "_defences";
        public const string NoFactionKey = "none";
        public const string BeforeModKey = "before";
        private const int BleedOutWindow = 60000; // one in-game day

        private struct LastHit
        {
            public Thing attacker;
            public int tick;
        }

        // Pawns can tick on several threads when RimThreaded is active.
        public readonly object sync = new object();

        public Tally total = new Tally();
        public List<KillerRecord> killers = new List<KillerRecord>();
        public List<GroupCount> factions = new List<GroupCount>();
        public List<GroupCount> races = new List<GroupCount>();
        // Fighters list: living first, then the dead, then the sold and those who left.
        public bool goneLast = true;
        private bool initialized;
        private readonly Dictionary<int, LastHit> lastHits = new Dictionary<int, LastHit>();

        public KillCounterComponent(Game game)
        {
        }

        public static KillCounterComponent Instance
        {
            get { return Current.Game == null ? null : Current.Game.GetComponent<KillCounterComponent>(); }
        }

        public override void ExposeData()
        {
            lock (sync)
            {
                Scribe_Values.Look(ref initialized, "initialized", false, false);
                Scribe_Values.Look(ref goneLast, "goneLast", true, false);
                Scribe_Deep.Look(ref total, "total", new object[0]);
                Scribe_Collections.Look(ref killers, "killers", LookMode.Deep, new object[0]);
                Scribe_Collections.Look(ref factions, "factions", LookMode.Deep, new object[0]);
                Scribe_Collections.Look(ref races, "races", LookMode.Deep, new object[0]);
                if (Scribe.mode == LoadSaveMode.PostLoadInit)
                {
                    if (total == null) total = new Tally();
                    if (killers == null) killers = new List<KillerRecord>();
                    if (factions == null) factions = new List<GroupCount>();
                    if (races == null) races = new List<GroupCount>();
                    killers.RemoveAll(delegate(KillerRecord r) { return r == null || r.id == null; });
                    factions.RemoveAll(delegate(GroupCount g) { return g == null || g.key == null; });
                    races.RemoveAll(delegate(GroupCount g) { return g == null || g.key == null; });
                }
            }
        }

        public override void StartedNewGame()
        {
            initialized = true;
        }

        public override void LoadedGame()
        {
            if (initialized) return;
            initialized = true;
            try
            {
                ImportVanillaRecords();
            }
            catch (Exception e)
            {
                Log.Error("[Colony Kill Counter] could not read old kill records: " + e);
            }
        }

        // The mod was added to an existing save: take over what the game already counted.
        private void ImportVanillaRecords()
        {
            foreach (Pawn p in PawnsFinder.AllMapsCaravansAndTravellingTransporters_Alive_FreeColonists)
            {
                if (p.records == null) continue;
                int all = p.records.GetAsInt(RecordDefOf.Kills);
                if (all <= 0) continue;
                int smart = p.records.GetAsInt(RecordDefOf.KillsHumanlikes);
                int mechs = p.records.GetAsInt(RecordDefOf.KillsMechanoids);
                int animals = p.records.GetAsInt(RecordDefOf.KillsAnimals);
                int other = Math.Max(0, all - smart - mechs - animals);
                lock (sync)
                {
                    KillerRecord rec = RecordFor(p);
                    AddAll(rec.tally, smart, mechs, animals, other);
                    AddAll(total, smart, mechs, animals, other);
                    Bump(factions, BeforeModKey, "", smart + mechs + animals + other);
                }
            }
        }

        private static void AddAll(Tally t, int smart, int mechs, int animals, int other)
        {
            t.smart += smart;
            t.mechs += mechs;
            t.animals += animals;
            t.other += other;
        }

        public static bool IsPlayers(Thing t)
        {
            return t != null && t.Faction != null && t.Faction.IsPlayer;
        }

        public static VictimKind KindOf(Pawn p)
        {
            RaceProperties race = p.RaceProps;
            if (race.Humanlike) return VictimKind.Smart;
            if (race.IsMechanoid) return VictimKind.Mech;
            if (race.Animal) return VictimKind.Animal;
            return VictimKind.Other;
        }

        // Remember who hurt whom, so that a victim that bleeds out later still counts.
        public void NoteHit(Pawn victim, Thing attacker, int tick)
        {
            LastHit hit = new LastHit();
            hit.attacker = attacker;
            hit.tick = tick;
            lock (sync)
            {
                if (lastHits.Count > 600)
                {
                    List<int> old = new List<int>();
                    foreach (KeyValuePair<int, LastHit> kv in lastHits)
                        if (tick - kv.Value.tick > BleedOutWindow) old.Add(kv.Key);
                    foreach (int k in old) lastHits.Remove(k);
                }
                lastHits[victim.thingIDNumber] = hit;
            }
        }

        // A hit by someone else after ours takes the credit away.
        public void ForgetHit(Pawn victim)
        {
            lock (sync)
            {
                lastHits.Remove(victim.thingIDNumber);
            }
        }

        // Returns the player's pawn or building that caused the death, or null.
        public Thing FindKiller(Pawn victim, Thing instigator, bool diedOfWounds, int tick)
        {
            if (IsPlayers(instigator)) return instigator;
            if (instigator is Pawn) return null;
            if (!diedOfWounds) return null;
            lock (sync)
            {
                LastHit hit;
                if (lastHits.TryGetValue(victim.thingIDNumber, out hit) && tick - hit.tick <= BleedOutWindow)
                    return hit.attacker;
            }
            return null;
        }

        public void RegisterKill(Pawn victim, Faction victimFaction, Thing killer)
        {
            VictimKind kind = KindOf(victim);
            string factionKey = victimFaction == null ? NoFactionKey : "f" + victimFaction.loadID;
            string factionLabel = victimFaction == null ? "" : victimFaction.Name;
            lock (sync)
            {
                RecordFor(killer).tally.Add(kind, 1);
                total.Add(kind, 1);
                Bump(factions, factionKey, factionLabel, 1);
                Bump(races, victim.def.defName, victim.def.label, 1);
            }
        }

        public void NotifyDeath(Pawn victim)
        {
            lock (sync)
            {
                lastHits.Remove(victim.thingIDNumber);
                string id = victim.ThingID;
                foreach (KillerRecord r in killers)
                    if (r.id == id) r.dead = true;
            }
        }

        // Sold pawns are no longer the colony's, but that is not a death.
        public void NotifyTraded(Pawn pawn, bool soldByPlayer)
        {
            lock (sync)
            {
                string id = pawn.ThingID;
                foreach (KillerRecord r in killers)
                    if (r.id == id) r.sold = soldByPlayer;
            }
        }

        private KillerRecord RecordFor(Thing killer)
        {
            Pawn p = killer as Pawn;
            string id = p == null ? DefencesId : p.ThingID;
            KillerRecord rec = null;
            foreach (KillerRecord r in killers)
                if (r.id == id) { rec = r; break; }
            if (rec == null)
            {
                rec = new KillerRecord();
                rec.id = id;
                rec.kind = p == null ? "Defences" : KillerKind(p);
                killers.Add(rec);
            }
            if (p != null) rec.name = p.LabelShortCap;
            return rec;
        }

        public static string KillerKind(Pawn p)
        {
            RaceProperties race = p.RaceProps;
            if (race.Humanlike) return "Colonist";
            if (race.IsMechanoid) return "Mech";
            if (race.Animal) return "Animal";
            return "Vehicle";
        }

        private static void Bump(List<GroupCount> list, string key, string label, int n)
        {
            foreach (GroupCount g in list)
            {
                if (g.key == key)
                {
                    g.count += n;
                    if (!string.IsNullOrEmpty(label)) g.label = label;
                    return;
                }
            }
            GroupCount fresh = new GroupCount();
            fresh.key = key;
            fresh.label = label;
            fresh.count = n;
            list.Add(fresh);
        }
    }

    [StaticConstructorOnStartup]
    public static class Startup
    {
        static Startup()
        {
            try
            {
                Apply();
                Log.Message("[Colony Kill Counter] loaded");
            }
            catch (Exception e)
            {
                Log.Error("[Colony Kill Counter] failed: " + e);
            }
        }

        public static void Apply()
        {
            Harmony harmony = new Harmony("kakagkai.killcounter");
            MethodInfo kill = AccessTools.Method(typeof(Pawn), "Kill", new Type[] { typeof(DamageInfo?), typeof(Hediff) }, null);
            MethodInfo hurt = AccessTools.Method(typeof(Pawn), "PostApplyDamage", new Type[] { typeof(DamageInfo), typeof(float) }, null);
            harmony.Patch(kill, new HarmonyMethod(typeof(KillPatch), "Prefix"), new HarmonyMethod(typeof(KillPatch), "Postfix"));
            harmony.Patch(hurt, null, new HarmonyMethod(typeof(HurtPatch), "Postfix"));
            MethodInfo traded = AccessTools.Method(typeof(Pawn), "PreTraded", new Type[] { typeof(TradeAction), typeof(Pawn), typeof(ITrader) }, null);
            harmony.Patch(traded, null, new HarmonyMethod(typeof(TradePatch), "Postfix"));
        }
    }

    public class KillState
    {
        public bool wasAlive;
        public Faction faction;
    }

    public static class KillPatch
    {
        public static void Prefix(Pawn __instance, out KillState __state)
        {
            __state = new KillState();
            __state.wasAlive = !__instance.Dead;
            __state.faction = __instance.Faction;
        }

        public static void Postfix(Pawn __instance, DamageInfo? dinfo, Hediff exactCulprit, KillState __state)
        {
            try
            {
                if (__state == null || !__state.wasAlive || !__instance.Dead) return;
                if (Current.ProgramState != ProgramState.Playing) return;
                KillCounterComponent comp = KillCounterComponent.Instance;
                if (comp == null) return;

                bool ours = __state.faction != null && __state.faction.IsPlayer;
                if (!ours)
                {
                    Thing instigator = dinfo.HasValue ? dinfo.Value.Instigator : null;
                    Thing killer = comp.FindKiller(__instance, instigator, DiedOfWounds(exactCulprit), Find.TickManager.TicksGame);
                    if (killer != null) comp.RegisterKill(__instance, __state.faction, killer);
                }
                comp.NotifyDeath(__instance);
            }
            catch (Exception e)
            {
                Log.ErrorOnce("[Colony Kill Counter] could not count a death: " + e, 84150231);
            }
        }

        private static bool DiedOfWounds(Hediff culprit)
        {
            return culprit == null || culprit is Hediff_Injury || culprit is Hediff_MissingPart
                || culprit.def == HediffDefOf.BloodLoss;
        }
    }

    public static class HurtPatch
    {
        public static void Postfix(Pawn __instance, DamageInfo dinfo, float totalDamageDealt)
        {
            try
            {
                if (totalDamageDealt <= 0f || __instance.Dead) return;
                Thing attacker = dinfo.Instigator;
                if (attacker == null) return;
                if (Current.ProgramState != ProgramState.Playing) return;
                KillCounterComponent comp = KillCounterComponent.Instance;
                if (comp == null) return;
                if (KillCounterComponent.IsPlayers(attacker))
                {
                    if (!KillCounterComponent.IsPlayers(__instance))
                        comp.NoteHit(__instance, attacker, Find.TickManager.TicksGame);
                }
                else if (attacker is Pawn)
                {
                    comp.ForgetHit(__instance);
                }
            }
            catch (Exception e)
            {
                Log.ErrorOnce("[Colony Kill Counter] could not note a hit: " + e, 84150232);
            }
        }
    }

    public static class TradePatch
    {
        public static void Postfix(Pawn __instance, TradeAction action)
        {
            try
            {
                KillCounterComponent comp = KillCounterComponent.Instance;
                if (comp == null || action == TradeAction.None) return;
                comp.NotifyTraded(__instance, action == TradeAction.PlayerSells);
            }
            catch (Exception e)
            {
                Log.ErrorOnce("[Colony Kill Counter] could not note a sale: " + e, 84150233);
            }
        }
    }

    [StaticConstructorOnStartup]
    public static class SortIcons
    {
        public static readonly Texture2D Ascending = ContentFinder<Texture2D>.Get("UI/Icons/Sorting", true);
        public static readonly Texture2D Descending = ContentFinder<Texture2D>.Get("UI/Icons/SortingDescending", true);
    }

    public class MainTabWindow_Kills : MainTabWindow
    {
        private class Row
        {
            public string name;
            public string kind;
            public string status;
            public Color statusColor = Color.white;
            public Tally tally;
            public Pawn pawn;
            public Texture2D icon;
            public Color iconColor = Color.white;
            public int count;
            public int bases = -1;
            public int group; // 0: with the colony, 1: dead, 2: sold or left
        }

        private const float RowHeight = 30f;
        private int view;
        // Sorted column and direction of each view: total kills, then number killed.
        private readonly int[] sortColumn = new int[] { 7, 1, 1 };
        private readonly bool[] sortDescending = new bool[] { true, true, true };
        private Vector2 scroll;
        private float nextRefresh;
        private List<Row> rows = new List<Row>();
        private Tally total = new Tally();

        public override Vector2 RequestedTabSize
        {
            get { return new Vector2(860f, 620f); }
        }

        public override void PostOpen()
        {
            base.PostOpen();
            nextRefresh = 0f;
        }

        public override void DoWindowContents(Rect inRect)
        {
            KillCounterComponent comp = KillCounterComponent.Instance;
            if (comp == null) return;
            if (Time.realtimeSinceStartup >= nextRefresh)
            {
                nextRefresh = Time.realtimeSinceStartup + 1f;
                Refresh(comp);
            }

            Text.Anchor = TextAnchor.UpperLeft;
            Text.Font = GameFont.Medium;
            Widgets.Label(new Rect(inRect.x, inRect.y, inRect.width, 34f), T("CKC_Total") + ": " + total.Total);
            Text.Font = GameFont.Small;
            string parts = T("CKC_Smart") + ": " + total.smart + "     " + T("CKC_Mechs") + ": " + total.mechs
                + "     " + T("CKC_Animals") + ": " + total.animals + "     " + T("CKC_Other") + ": " + total.other;
            Widgets.Label(new Rect(inRect.x, inRect.y + 36f, inRect.width, 26f), parts);

            float y = inRect.y + 70f;
            ViewButton(new Rect(inRect.x, y, 160f, 32f), 0, "CKC_ViewKillers");
            ViewButton(new Rect(inRect.x + 168f, y, 160f, 32f), 1, "CKC_ViewFactions");
            ViewButton(new Rect(inRect.x + 336f, y, 160f, 32f), 2, "CKC_ViewRaces");
            if (view == 0)
            {
                Rect box = new Rect(inRect.x + 520f, y + 3f, inRect.width - 520f, 26f);
                bool before = comp.goneLast;
                Widgets.CheckboxLabeled(box, T("CKC_GoneLast"), ref comp.goneLast);
                TooltipHandler.TipRegion(box, T("CKC_GoneLastTip"));
                if (before != comp.goneLast) nextRefresh = 0f;
            }

            Rect table = new Rect(inRect.x, y + 42f, inRect.width, inRect.yMax - y - 42f);
            if (view == 0) DrawKillers(table);
            else DrawGroups(table);

            Text.Anchor = TextAnchor.UpperLeft;
            Text.Font = GameFont.Small;
            GUI.color = Color.white;
        }

        private void ViewButton(Rect rect, int index, string key)
        {
            if (view == index) Widgets.DrawHighlightSelected(rect);
            if (Widgets.ButtonText(rect, T(key)))
            {
                view = index;
                rows = new List<Row>(); // the old rows belong to the other view
                scroll = Vector2.zero;
                nextRefresh = 0f;
            }
        }

        private static string T(string key)
        {
            return key.Translate().ToString();
        }

        private void DrawKillers(Rect rect)
        {
            float[] x = new float[] { 6f, 250f, 360f, 460f, 545f, 635f, 715f, 775f };
            Header(rect, x, new string[] { "CKC_Name", "CKC_Kind", "CKC_Status", "CKC_Smart", "CKC_Mechs", "CKC_Animals", "CKC_Other", "CKC_Sum" });
            Rect outRect = new Rect(rect.x, rect.y + RowHeight, rect.width, rect.height - RowHeight);
            Rect viewRect = new Rect(0f, 0f, outRect.width - 18f, Math.Max(rows.Count * RowHeight, 1f));
            Widgets.BeginScrollView(outRect, ref scroll, viewRect);
            for (int i = 0; i < rows.Count; i++)
            {
                Row r = rows[i];
                Rect line = new Rect(0f, i * RowHeight, viewRect.width, RowHeight);
                if (line.yMax < scroll.y || line.y > scroll.y + outRect.height) continue;
                if (i % 2 == 1) Widgets.DrawLightHighlight(line);
                Widgets.DrawHighlightIfMouseover(line);
                Text.Anchor = TextAnchor.MiddleLeft;
                Cell(line, x, 0, r.name, Color.white);
                Cell(line, x, 1, r.kind, Color.gray);
                Cell(line, x, 2, r.status, r.statusColor);
                Cell(line, x, 3, r.tally.smart.ToString(), Color.white);
                Cell(line, x, 4, r.tally.mechs.ToString(), Color.white);
                Cell(line, x, 5, r.tally.animals.ToString(), Color.white);
                Cell(line, x, 6, r.tally.other.ToString(), Color.white);
                Cell(line, x, 7, r.tally.Total.ToString(), Color.yellow);
                if (r.pawn != null && Widgets.ButtonInvisible(line, true))
                    CameraJumper.TryJumpAndSelect(r.pawn);
            }
            Widgets.EndScrollView();
        }

        private void DrawGroups(Rect rect)
        {
            bool byFaction = view == 1;
            float[] x = new float[] { 40f, 520f, 660f };
            Header(rect, x, byFaction
                ? new string[] { "CKC_Faction", "CKC_Killed", "CKC_Bases" }
                : new string[] { "CKC_Race", "CKC_Killed" });
            Rect outRect = new Rect(rect.x, rect.y + RowHeight, rect.width, rect.height - RowHeight);
            Rect viewRect = new Rect(0f, 0f, outRect.width - 18f, Math.Max(rows.Count * RowHeight, 1f));
            Widgets.BeginScrollView(outRect, ref scroll, viewRect);
            for (int i = 0; i < rows.Count; i++)
            {
                Row r = rows[i];
                Rect line = new Rect(0f, i * RowHeight, viewRect.width, RowHeight);
                if (line.yMax < scroll.y || line.y > scroll.y + outRect.height) continue;
                if (i % 2 == 1) Widgets.DrawLightHighlight(line);
                if (r.icon != null)
                {
                    GUI.color = r.iconColor;
                    GUI.DrawTexture(new Rect(8f, line.y + 3f, 24f, 24f), r.icon);
                }
                Text.Anchor = TextAnchor.MiddleLeft;
                Cell(line, x, 0, r.name, Color.white);
                Cell(line, x, 1, r.count.ToString(), r.count > 0 ? Color.yellow : Color.gray);
                if (byFaction && r.bases >= 0)
                    Cell(line, x, 2, r.bases.ToString(), r.bases == 0 ? Color.green : Color.white);
            }
            Widgets.EndScrollView();
        }

        private void Header(Rect rect, float[] x, string[] keys)
        {
            Rect line = new Rect(rect.x, rect.y, rect.width - 18f, RowHeight);
            Text.Anchor = TextAnchor.MiddleLeft;
            for (int i = 0; i < keys.Length; i++)
            {
                float right = i + 1 < x.Length ? x[i + 1] : line.width;
                Rect cell = new Rect(line.x + x[i], line.y, right - x[i] - 6f, line.height - 3f);
                bool sorted = sortColumn[view] == i;
                string label = T(keys[i]);
                Cell(line, x, i, label, sorted ? Color.white : Color.gray);
                if (sorted)
                {
                    Texture2D icon = sortDescending[view] ? SortIcons.Descending : SortIcons.Ascending;
                    float iconX = Math.Min(cell.x + Text.CalcSize(label).x + 2f, cell.xMax - icon.width + 4f);
                    GUI.DrawTexture(new Rect(iconX, cell.yMax - icon.height - 1f, icon.width, icon.height), icon);
                }
                Widgets.DrawHighlightIfMouseover(cell);
                TooltipHandler.TipRegion(cell, T("CKC_SortTip"));
                if (Widgets.ButtonInvisible(cell, true)) SortBy(i);
            }
            GUI.color = Color.white;
            Widgets.DrawLineHorizontal(rect.x, rect.y + RowHeight - 2f, rect.width);
        }

        private void SortBy(int column)
        {
            // Names, types and statuses start from A, numbers from the largest.
            if (sortColumn[view] == column) sortDescending[view] = !sortDescending[view];
            else sortDescending[view] = view == 0 ? column > 2 : column > 0;
            sortColumn[view] = column;
            nextRefresh = 0f;
        }

        private static void Cell(Rect line, float[] x, int i, string text, Color color)
        {
            float right = i + 1 < x.Length ? x[i + 1] : line.width;
            GUI.color = color;
            Widgets.LabelFit(new Rect(line.x + x[i], line.y, right - x[i] - 6f, line.height), text ?? "");
            GUI.color = Color.white;
        }

        private void Refresh(KillCounterComponent comp)
        {
            List<Row> fresh = new List<Row>();
            lock (comp.sync)
            {
                total = new Tally();
                total.smart = comp.total.smart;
                total.mechs = comp.total.mechs;
                total.animals = comp.total.animals;
                total.other = comp.total.other;
                if (view == 0) FillKillers(comp, fresh);
                else if (view == 1) FillFactions(comp, fresh);
                else FillRaces(comp, fresh);
            }
            bool goneLast = view == 0 && comp.goneLast;
            fresh.Sort(delegate(Row a, Row b)
            {
                if (goneLast && a.group != b.group) return a.group.CompareTo(b.group);
                int c = view == 0 ? CompareKillers(a, b, sortColumn[0]) : CompareGroups(a, b, sortColumn[view]);
                if (sortDescending[view]) c = -c;
                if (c == 0) c = view == 0 ? b.tally.Total.CompareTo(a.tally.Total) : b.count.CompareTo(a.count);
                return c != 0 ? c : CompareText(a.name, b.name);
            });
            rows = fresh;
        }

        private static int CompareText(string a, string b)
        {
            return string.Compare(a, b, StringComparison.CurrentCultureIgnoreCase);
        }

        private static int CompareKillers(Row a, Row b, int column)
        {
            switch (column)
            {
                case 0: return CompareText(a.name, b.name);
                case 1: return CompareText(a.kind, b.kind);
                case 2: return CompareText(a.status, b.status);
                case 3: return a.tally.smart.CompareTo(b.tally.smart);
                case 4: return a.tally.mechs.CompareTo(b.tally.mechs);
                case 5: return a.tally.animals.CompareTo(b.tally.animals);
                case 6: return a.tally.other.CompareTo(b.tally.other);
                default: return a.tally.Total.CompareTo(b.tally.Total);
            }
        }

        private static int CompareGroups(Row a, Row b, int column)
        {
            if (column == 0) return CompareText(a.name, b.name);
            return column == 1 ? a.count.CompareTo(b.count) : a.bases.CompareTo(b.bases);
        }

        private static void FillKillers(KillCounterComponent comp, List<Row> fresh)
        {
            Dictionary<string, Pawn> alive = new Dictionary<string, Pawn>();
            foreach (Pawn p in PawnsFinder.AllMapsWorldAndTemporary_Alive)
                if (p != null) alive[p.ThingID] = p;

            HashSet<string> listed = new HashSet<string>();
            foreach (KillerRecord rec in comp.killers)
            {
                listed.Add(rec.id);
                Row row = new Row();
                row.tally = rec.tally;
                row.kind = T("CKC_Kind_" + rec.kind);
                if (rec.id == KillCounterComponent.DefencesId)
                {
                    row.name = T("CKC_Defences");
                    row.kind = "";
                }
                else
                {
                    Pawn p;
                    alive.TryGetValue(rec.id, out p);
                    row.name = p != null ? p.LabelShortCap : rec.name;
                    if (p != null && KillCounterComponent.IsPlayers(p))
                    {
                        row.pawn = p;
                        row.status = T("CKC_Alive");
                        row.statusColor = Color.green;
                    }
                    else if (rec.sold)
                    {
                        row.group = 2;
                        row.status = T("CKC_Sold");
                        row.statusColor = Color.gray;
                    }
                    // A pawn that is merely gone from the world has not died: every death sets the flag.
                    else if (rec.dead)
                    {
                        row.group = 1;
                        row.status = T("CKC_Dead");
                        row.statusColor = Color.red;
                    }
                    else
                    {
                        row.group = 2;
                        row.status = T("CKC_Left");
                        row.statusColor = Color.gray;
                    }
                }
                fresh.Add(row);
            }
            foreach (Pawn p in PawnsFinder.AllMapsCaravansAndTravellingTransporters_Alive_FreeColonists)
            {
                if (listed.Contains(p.ThingID)) continue;
                Row row = new Row();
                row.name = p.LabelShortCap;
                row.kind = T("CKC_Kind_" + KillCounterComponent.KillerKind(p));
                row.status = T("CKC_Alive");
                row.statusColor = Color.green;
                row.pawn = p;
                row.tally = new Tally();
                fresh.Add(row);
            }
        }

        private static void FillFactions(KillCounterComponent comp, List<Row> fresh)
        {
            Dictionary<string, GroupCount> counts = new Dictionary<string, GroupCount>();
            foreach (GroupCount g in comp.factions) counts[g.key] = g;

            Dictionary<Faction, int> bases = new Dictionary<Faction, int>();
            foreach (Settlement s in Find.WorldObjects.Settlements)
            {
                if (s.Faction == null) continue;
                int n;
                bases.TryGetValue(s.Faction, out n);
                bases[s.Faction] = n + 1;
            }

            foreach (Faction f in Find.FactionManager.AllFactionsListForReading)
            {
                if (f.IsPlayer) continue;
                string key = "f" + f.loadID;
                GroupCount g;
                counts.TryGetValue(key, out g);
                counts.Remove(key);
                if (f.Hidden && g == null) continue;
                Row row = new Row();
                row.name = f.Name + "  (" + f.def.label + ")";
                row.count = g == null ? 0 : g.count;
                row.icon = f.def.FactionIcon;
                row.iconColor = f.Color;
                if (!f.Hidden)
                {
                    int n;
                    bases.TryGetValue(f, out n);
                    row.bases = n;
                }
                fresh.Add(row);
            }
            foreach (GroupCount g in counts.Values)
            {
                Row row = new Row();
                if (g.key == KillCounterComponent.NoFactionKey) row.name = T("CKC_NoFaction");
                else if (g.key == KillCounterComponent.BeforeModKey) row.name = T("CKC_BeforeMod");
                else row.name = g.label;
                row.count = g.count;
                fresh.Add(row);
            }
        }

        private static void FillRaces(KillCounterComponent comp, List<Row> fresh)
        {
            foreach (GroupCount g in comp.races)
            {
                Row row = new Row();
                ThingDef def = DefDatabase<ThingDef>.GetNamedSilentFail(g.key);
                row.name = def != null ? def.LabelCap.ToString() : g.label;
                row.icon = def != null ? def.uiIcon : null;
                row.count = g.count;
                fresh.Add(row);
            }
        }
    }
}
