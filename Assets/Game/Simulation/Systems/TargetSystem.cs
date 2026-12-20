using UnityEngine;

public sealed class TargetSystem : ISystem {
    public void Run(Simulation s, Frame fr) {
        if (!fr.IsBattlePhase) return;
        foreach (var pair in fr.Units) {
            var unit = pair.Value;
            if (!unit.IsAlive) continue;

            // Гора трупов перекрывает путь — пока не сломаем, идём только на неё
            if (unit.BlockedCorpseId != 0 &&
                fr.TryFindCorpse(unit.BlockedCorpseId, out var blockingCorpse) &&
                blockingCorpse.IsMountain && blockingCorpse.Health > 0) {
                unit.TargetEntityId = unit.BlockedCorpseId;
                continue;
            }

            unit.BlockedCorpseId = 0;

            var config = fr.FindConfig<UnitConfig>(unit.ConfigId);
            var strategy = TargetingUtility.StrategyFor(config);
            var context = TargetingUtility.ContextFor(config, unit);

            unit.TargetEntityId = strategy.FindTarget(fr, unit.Team, unit.Position, context, out var target)
                ? target.Id
                : 0;
        }

        foreach (var pair in fr.Turrets) {
            var turret = pair.Value;
            var turretConfig = fr.FindConfig<TurretConfig>(turret.ConfigId);
            var strategy = TargetingUtility.StrategyFor(turretConfig);
            var context = TargetingUtility.ContextFor(turretConfig, turret);

            turret.TargetEntityId = strategy.FindTarget(fr, turret.Team, turret.Position, context, out var target)
                ? target.Id
                : 0;
        }
    }
}
