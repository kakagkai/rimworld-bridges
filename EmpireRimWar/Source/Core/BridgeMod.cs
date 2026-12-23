// Copyright (C) 2026 kakagkai. GPL-3.0, see LICENSE.
using UnityEngine;

namespace EmpireRimWarBridge;

public class BridgeSettings : ModSettings
{
    public const float DefaultOutpostChance = 0.35f;
    public const int DefaultOutpostRange = 40;

    /// <summary>Empire attacks that start on a timer or from an event, with no unit on the world map.</summary>
    public static bool disableScriptedRaids = true;

    public static bool attackOutposts = true;

    /// <summary>Chance that a new warband goes for an outpost in range instead of its first target.</summary>
    public static float outpostChance = DefaultOutpostChance;

    /// <summary>Tiles between the warband's settlement and the outpost.</summary>
    public static int outpostRange = DefaultOutpostRange;

    public override void ExposeData()
    {
        base.ExposeData();
        Scribe_Values.Look(ref disableScriptedRaids, "disableScriptedRaids", true);
        Scribe_Values.Look(ref attackOutposts, "attackOutposts", true);
        Scribe_Values.Look(ref outpostChance, "outpostChance", DefaultOutpostChance);
        Scribe_Values.Look(ref outpostRange, "outpostRange", DefaultOutpostRange);
    }
}

public class BridgeMod : Mod
{
    private const string OutpostsAndSettlements = "Matathias.EmpireRefVOE";

    public BridgeMod(ModContentPack content) : base(content)
    {
        GetSettings<BridgeSettings>();
    }

    public override string SettingsCategory() => "Empire + Rim War";

    public override void DoSettingsWindowContents(Rect inRect)
    {
        Listing_Standard ls = new();
        ls.Begin(inRect);

        ls.CheckboxLabeled("ERW_DisableScripted".Translate(), ref BridgeSettings.disableScriptedRaids,
            "ERW_DisableScriptedTip".Translate());
        ls.GapLine();

        if (ModsConfig.IsActive(OutpostsAndSettlements))
        {
            ls.CheckboxLabeled("ERW_AttackOutposts".Translate(), ref BridgeSettings.attackOutposts,
                "ERW_AttackOutpostsTip".Translate());
            if (BridgeSettings.attackOutposts)
            {
                ls.Label("ERW_OutpostChance".Translate(BridgeSettings.outpostChance.ToStringPercent()));
                BridgeSettings.outpostChance = Mathf.Round(ls.Slider(BridgeSettings.outpostChance, 0f, 1f) * 20f) / 20f;
                ls.Label("ERW_OutpostRange".Translate(BridgeSettings.outpostRange));
                BridgeSettings.outpostRange = Mathf.RoundToInt(ls.Slider(BridgeSettings.outpostRange, 5f, 100f));
            }
        }
        else
        {
            ls.Label("ERW_OutpostsNeedMod".Translate());
        }

        ls.End();
    }
}
