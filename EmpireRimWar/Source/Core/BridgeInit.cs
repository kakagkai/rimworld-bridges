// Copyright (C) 2026 kakagkai. GPL-3.0, see LICENSE.
using System.Reflection;
using FactionColonies.RW;
using HarmonyLib;

namespace EmpireRimWarBridge;

/// <summary>
/// Applies the patches once all defs are loaded. The FactionColonies.RW patches come from Empire
/// Refactored, which loads its own copy only for packageId "Torann.RimWar". They are applied here
/// only when that copy is absent, so nothing is patched twice.
/// </summary>
[StaticConstructorOnStartup]
public static class BridgeInit
{
    private const string EmpireOwnPatch = "Empire.RW";
    private const string EmpirePatchNamespace = "FactionColonies.RW";

    private static readonly RWStrengthSettlementModifier StrengthModifier = new();

    static BridgeInit()
    {
        bool empireHasItsOwn = AppDomain.CurrentDomain.GetAssemblies()
            .Any(a => a.GetName().Name == EmpireOwnPatch);

        if (!empireHasItsOwn) EmpireRegistry.RegisterPersistent(StrengthModifier);

        Harmony harmony = new("kakagkai.empire.rimwar");
        int failed = PatchAll(harmony, Assembly.GetExecutingAssembly(),
            t => !empireHasItsOwn || t.Namespace != EmpirePatchNamespace);

        BridgeLog.Message("loaded" + (empireHasItsOwn ? " (Empire's own Rim War patch is active)" : "")
            + (failed > 0 ? $", {failed} patch(es) failed" : ""));
    }

    /// <summary>Patches class by class, so one that no longer matches another mod is logged and skipped.</summary>
    public static int PatchAll(Harmony harmony, Assembly assembly, Predicate<Type> filter = null)
    {
        int failed = 0;
        foreach (Type type in AccessTools.GetTypesFromAssembly(assembly))
        {
            try
            {
                if (filter is not null && !filter(type)) continue;
                if (type.GetCustomAttributes(typeof(HarmonyPatch), false).Length == 0) continue;
                harmony.CreateClassProcessor(type).Patch();
            }
            catch (Exception e)
            {
                failed++;
                BridgeLog.Error($"patch {type.FullName} failed and was skipped: {e}");
            }
        }
        return failed;
    }
}

public static class BridgeLog
{
    private const string Prefix = "[Empire + Rim War] ";

    public static void Message(string text) => Log.Message(Prefix + text);

    public static void Error(string text) => Log.Error(Prefix + text);
}
