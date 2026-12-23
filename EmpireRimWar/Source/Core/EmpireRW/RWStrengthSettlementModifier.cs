// From Empire Refactored (Matathias, GPL-3.0), Source/Patch-RW/RimWarCompatInit.cs.
// Changed: the start-up class is replaced by EmpireRimWarBridge.BridgeInit.
using RimWar.Planet;

namespace FactionColonies.RW;

/// <summary>
/// Overrides the cached settlement power baseline using the target's RimWar points,
/// so settlements that have grown powerful through RimWar's warfare system are harder
/// to raid. Implemented as <see cref="ISettlementPowerModifier"/> so the override is
/// baked into the cached <see cref="EnemyPower"/> at recompute time, ensuring the
/// squad-attack window's displayed range matches the battle.
///
/// Uses sqrt(points) / 20 scaling:
///   400 pts -> level 1, 3600 -> 3, 10000 -> 5, 19600 -> 7, 32400 -> 9
/// </summary>
public class RWStrengthSettlementModifier : SettlementPowerModifierBase
{
    protected override string LogLabel => "RW strength";

    protected override bool TryGetLevel(Settlement settlement, out double level)
    {
        level = 0;
        RimWarSettlementComp rwsc = settlement.GetComponent<RimWarSettlementComp>();
        if (rwsc is null || rwsc.RimWarPoints <= 0) return false;

        level = Math.Max(Math.Sqrt(rwsc.RimWarPoints) / 20.0, 1.0);
        return true;
    }
}
