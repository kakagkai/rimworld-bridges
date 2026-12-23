// Copyright (C) 2026 kakagkai. GPL-3.0, see LICENSE.
using UnityEngine;

namespace EmpireTaopBridge;

public class BridgeSettings : ModSettings
{
    // Off until TAOP columns can start Empire battles. With both missing, settlements might never be attacked.
    private const bool DefaultDisableScriptedRaids = false;

    /// <summary>Empire attacks that start on a timer or from an event, with no unit on the world map.</summary>
    public static bool disableScriptedRaids = DefaultDisableScriptedRaids;

    public override void ExposeData()
    {
        base.ExposeData();
        Scribe_Values.Look(ref disableScriptedRaids, "disableScriptedRaids", DefaultDisableScriptedRaids);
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
        ls.CheckboxLabeled("ETP_DisableScripted".Translate(), ref BridgeSettings.disableScriptedRaids,
            "ETP_DisableScriptedTip".Translate());
        ls.End();
    }
}
