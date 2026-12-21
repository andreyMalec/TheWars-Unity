using UnityEngine;

public sealed class BuildTurretSystem : ISystem {
    public void Run(Simulation s, Frame fr) {
        if (!fr.IsBuyPhase) {
            s.BuildTurretRequests.Clear();
            return;
        }

        while (s.BuildTurretRequests.Count > 0) {
            var request = s.BuildTurretRequests.Dequeue();
            if (!fr.TryFindBaseByTeam(request.Team, out var baseState)) {
                continue;
            }

            var config = fr.FindConfig<TurretConfig>(request.TurretConfigId);
            if (config == null) continue;
            // Турели строит мастерская башен
            if (!BuildingUtility.TowersReady(fr, baseState)) continue;
            if (baseState.Resources < config.cost) continue;
            var slot = baseState.Slots[(int)request.Slot];
            if (!slot.IsActive || slot.HasTurret) continue;

            var baseConfig = fr.FindConfig<BaseConfig>(baseState.ConfigId);
            baseState.Resources -= config.cost;

            var state = new TurretState {
                Id = fr.GenerateEntityId(),
                Team = request.Team,
                ConfigId = request.TurretConfigId,
                Position = SlotPosition(
                    baseConfig.slotPositions[(int)request.Slot],
                    baseState.Position,
                    request.Team == Team.Right),
                Rotation = request.Team == Team.Right ? 90f : 0f,
                Slot = request.Slot,
                TargetEntityId = 0,
                RecoveryTick = fr.Tick + 1
            };
            slot.HasTurret = true;
            slot.TurretId = state.Id;
            slot.TurretConfigId = state.ConfigId;

            BuildingUtility.ApplyToTurret(fr, state);
            fr.AddTurret(state);
        }
    }
    
    private static EntityPosition SlotPosition(Vector2 slotPoint, EntityPosition origin, bool mirrored) {
        var x = mirrored ? -slotPoint.x : slotPoint.x;
        var y = mirrored ? -slotPoint.y : slotPoint.y;
        return new EntityPosition(origin.x + x, origin.y + y, origin.height);
    }
}