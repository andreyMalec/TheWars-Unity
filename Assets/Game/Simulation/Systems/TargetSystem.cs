using UnityEngine;

public sealed class TargetSystem : ISystem {
    public void Run(Simulation s, Frame fr) {
        foreach (var pair in fr.Units) {
            var unit = pair.Value;
            if (!unit.IsAlive) continue;

            var config = fr.FindConfig<UnitConfig>(unit.ConfigId);
            unit.TargetEntityId =
                FindTargetId(fr, unit.Team, unit.Position, TargetingUtility.OptionsFor(config));
        }

        foreach (var pair in fr.Turrets) {
            var turret = pair.Value;
            var turretConfig = fr.FindConfig<TurretConfig>(turret.ConfigId);
            turret.TargetEntityId =
                FindTargetId(fr, turret.Team, turret.Position, TargetingUtility.OptionsFor(turretConfig));
        }
    }

    private static int FindTargetId(Frame fr, Team team, Vector2 origin, TargetingOptions options) {
        TargetingUtility.FindTarget(fr, team, origin, options, out var damageable);
        return damageable?.Id ?? 0;
    }
}