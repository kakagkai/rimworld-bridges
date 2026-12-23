// Copyright (C) 2026 kakagkai. GPL-3.0, see LICENSE.
using UnityEngine;

namespace EmpireTaopBridge;

public class BridgeSettings : ModSettings
{
    /// <summary>An Empire attack needs a column that marches to its target.</summary>
    public static bool attacksNeedColumns = true;

    /// <summary>Show those columns on the world map even without intelligence on the attacker.</summary>
    public static bool showColumns = true;

    public override void ExposeData()
    {
        base.ExposeData();
        Scribe_Values.Look(ref attacksNeedColumns, "attacksNeedColumns", true);
        Scribe_Values.Look(ref showColumns, "showColumns", true);
    }
}

public class BridgeMod : Mod
{
    public BridgeMod(ModContentPack content) : base(content)
    {
        GetSettings<BridgeSettings>();
    }

    public override string SettingsCategory() => "Empire + These Are Our People";

    public override void DoSettingsWindowContents(Rect inRect)
    {
        Listing_Standard ls = new();
        ls.Begin(inRect);
        ls.CheckboxLabeled("ETP_AttacksNeedColumns".Translate(), ref BridgeSettings.attacksNeedColumns,
            "ETP_AttacksNeedColumnsTip".Translate());
        if (BridgeSettings.attacksNeedColumns)
        {
            ls.CheckboxLabeled("ETP_ShowColumns".Translate(), ref BridgeSettings.showColumns, "ETP_ShowColumnsTip".Translate());
            if (FCSettings.disableHostileMilitaryActions)
            {
                ls.Gap();
                ls.Label("ETP_EmpireAttacksOff".Translate());
            }
        }
        ls.End();
    }
}
