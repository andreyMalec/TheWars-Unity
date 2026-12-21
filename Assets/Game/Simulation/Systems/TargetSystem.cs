using UnityEngine;

public sealed class TargetSystem : ISystem {
    public void Run(Simulation s, Frame fr) {
        if (!fr.IsBattlePhase) return;
        foreach (var pair in fr.Units) {
            var unit = pair.Value;
            if (!unit.IsAlive) continue;

            var config = fr.FindConfig<UnitConfig>(unit.ConfigId);

            // Труп для способности (Пожиратель, Воскрешатель, Мародёр) - в приоритете над атакой и ходьбой
            var hasCorpse = CorpseInteractionUtility.TryFindCorpse(fr, unit, config, out var interaction, out var reason);
            var interactionId = hasCorpse ? interaction.Id : 0;

            // Гора трупов перекрывает путь — пока не сломаем, идём только на неё
            // (если это не тот самый труп, ради которого юнит идёт)
            if (unit.BlockedCorpseId != 0 && unit.BlockedCorpseId != interactionId &&
                fr.TryFindCorpse(unit.BlockedCorpseId, out var blockingCorpse) &&
                blockingCorpse.IsMountain && blockingCorpse.Health > 0) {
                unit.TargetEntityId = unit.BlockedCorpseId;
                unit.InteractionCorpseId = 0;
                continue;
            }

            unit.BlockedCorpseId = 0;

            if (hasCorpse) {
                if (unit.InteractionCorpseId != interactionId) {
                    SimLog.Log(LogCategory.Corpse,
                        $"{SimLog.Name(unit)} идёт к Corpse#{interactionId} ({reason}) вместо {SimLog.Name(unit.TargetEntityId)}");
                }

                unit.InteractionCorpseId = interactionId;
                unit.TargetEntityId = interactionId;
                continue;
            }

            if (unit.InteractionCorpseId != 0) {
                SimLog.Log(LogCategory.Corpse, $"{SimLog.Name(unit)}: труп больше не нужен, возвращается к бою");
                unit.InteractionCorpseId = 0;
            }

            var strategy = TargetingUtility.StrategyFor(config);
            var context = TargetingUtility.ContextFor(config, unit);

            var previous = unit.TargetEntityId;
            unit.TargetEntityId = strategy.FindTarget(fr, unit.Team, unit.Position, context, out var target)
                ? target.Id
                : 0;
            if (previous != unit.TargetEntityId) {
                SimLog.Log(LogCategory.Targeting,
                    $"{SimLog.Name(unit)} цель: {SimLog.Name(previous)} -> {SimLog.Name(unit.TargetEntityId)} ({strategy.name})");
            }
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
