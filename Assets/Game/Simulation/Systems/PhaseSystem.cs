/// <summary>
/// Система фаз:
///   - закупка бесконечна, бой запускает игрок (StartBattleCommand);
///   - бой заканчивается, когда любая база потеряла за бой заданную долю максимального здоровья
///     (World.battleEndBaseDamage, по умолчанию 10%), когда на поле не осталось живых юнитов
///     или по истечении максимальной длительности боя.
/// </summary>
public sealed class PhaseSystem : ISystem {
    public const int DefaultBattlePhaseSeconds = 30;
    public const float DefaultBattleEndBaseDamage = 0.1f;

    public void Init(Simulation simulation) {
        simulation.Frame.SetPhase(GamePhase.Buy, 0);
    }

    public void Run(Simulation s, Frame fr) {
        if (fr.IsBuyPhase) {
            var startRequested = s.StartBattleRequests.Count > 0;
            s.StartBattleRequests.Clear();
            if (startRequested) StartBattle(s, fr);
            return;
        }

        // Повторные запросы во время боя игнорируются
        s.StartBattleRequests.Clear();

        var timeIsUp = fr.AdvancePhaseTick();
        if (timeIsUp || IsBaseDamageLimitReached(s, fr) || !HasAliveUnits(fr)) {
            EndBattle(s, fr);
        }
    }

    private static void StartBattle(Simulation s, Frame fr) {
        fr.SetPhase(GamePhase.Battle, BattleSeconds(s) * Simulation.TickRate);

        foreach (var pair in fr.Bases) {
            pair.Value.BattleStartHealth = pair.Value.Health;
        }

        UnitDeployUtility.PrepareUnitsForBattle(fr);
        s.Events.Publish(new PhaseEvent(fr.Phase, fr.PhaseSecondsRemaining));
    }

    private static void EndBattle(Simulation s, Frame fr) {
        fr.NextRound();
        fr.SetPhase(GamePhase.Buy, 0);
        // Выжившие возвращаются на исходные клетки и полностью восстанавливаются
        UnitDeployUtility.ResetUnitsAfterBattle(s, fr);
        s.Events.Publish(new PhaseEvent(fr.Phase, fr.PhaseSecondsRemaining));
    }

    private static bool IsBaseDamageLimitReached(Simulation s, Frame fr) {
        var fraction = s.World.battleEndBaseDamage > 0f ? s.World.battleEndBaseDamage : DefaultBattleEndBaseDamage;

        foreach (var pair in fr.Bases) {
            var state = pair.Value;
            if (state.MaxHealth <= 0) continue;

            var lost = state.BattleStartHealth - state.Health + 1;
            if (lost >= state.MaxHealth * fraction) return true;
        }

        return false;
    }

    private static bool HasAliveUnits(Frame fr) {
        foreach (var pair in fr.Units) {
            if (pair.Value.IsAlive) return true;
        }

        return false;
    }

    private static int BattleSeconds(Simulation s) {
        return s.World.battlePhaseSeconds > 0 ? s.World.battlePhaseSeconds : DefaultBattlePhaseSeconds;
    }
}
