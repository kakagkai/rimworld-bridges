// Copyright (C) 2026 kakagkai. GPL-3.0, see LICENSE.
using System.Reflection;
using HarmonyLib;

namespace EmpireTaopBridge;

[StaticConstructorOnStartup]
public static class BridgeInit
{
    private const string Prefix = "[Empire + TAOP] ";

    static BridgeInit()
    {
        Harmony harmony = new("kakagkai.empire.taop");
        int failed = 0;
        // Class by class, so one that no longer matches another mod is logged and skipped.
        foreach (Type type in AccessTools.GetTypesFromAssembly(Assembly.GetExecutingAssembly()))
        {
            try
            {
                if (type.GetCustomAttributes(typeof(HarmonyPatch), false).Length == 0) continue;
                harmony.CreateClassProcessor(type).Patch();
            }
            catch (Exception e)
            {
                failed++;
                Log.Error($"{Prefix}patch {type.FullName} failed and was skipped: {e}");
            }
        }
        Log.Message(Prefix + "loaded" + (failed > 0 ? $", {failed} patch(es) failed" : ""));
    }
}
