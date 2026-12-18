using System.Collections.Generic;
using UnityEngine;

/**
 * Создаёт трупы по запросам смерти, сливает ближайшие трупы в одну кучу (каждый труп
 * внутри учитывается отдельно — со своей командой и тегами) и убирает сломанные горы.
 */
public sealed class CorpseSystem : ISystem {
    private readonly List<CorpseState> _mergeBuffer = new();
    private readonly List<int> _removeBuffer = new();
    private float _groundLevel;
    private const float GroundOffset = .1f;

    public void Init(Simulation simulation) {
        _groundLevel = simulation.World.ground;
    }

    public void Run(Simulation s, Frame fr) {
        SpawnRequests(s, fr);
        RemoveDestroyed(fr);
    }

    private void SpawnRequests(Simulation s, Frame fr) {
        var config = s.World.corpseConfig;
        if (config == null) {
            s.CorpseSpawnRequests.Clear();
            return;
        }

        while (s.CorpseSpawnRequests.Count > 0) {
            Spawn(fr, config, s.CorpseSpawnRequests.Dequeue());
        }
    }

    private void Spawn(Frame fr, CorpseConfig config, CorpseSpawnRequest request) {
        var weight = Mathf.Max(1, request.Weight);
        var mergeRadiusSqr = config.mergeRadius * config.mergeRadius;
        var requestPosition = new Vector2(request.Position.x, _groundLevel + GroundOffset);

        CorpseState anchor = null;
        _mergeBuffer.Clear();

        foreach (var pair in fr.Corpses) {
            var corpse = pair.Value;
            // Гора — финальный размер кучи: новые трупы рядом не прирастают к ней,
            // а образуют собственную кучу, которую тоже можно сломать
            if (corpse.IsMountain) continue;
            if ((corpse.Position - requestPosition).sqrMagnitude > mergeRadiusSqr) continue;

            _mergeBuffer.Add(corpse);
            if (anchor == null || IsBetterAnchor(corpse, anchor, requestPosition)) {
                anchor = corpse;
            }
        }

        if (anchor == null) {
            var corpse = new CorpseState {
                Id = fr.GenerateEntityId(),
                ConfigId = config.id,
                Position = requestPosition,
                Tier = CorpsePileTier.Small,
            };
            corpse.AddPart(request, weight);
            corpse.Tier = config.TierFor(corpse.Parts);
            corpse.MaxHealth = config.HealthFor(corpse.Parts);
            corpse.Health = corpse.MaxHealth;
            fr.AddCorpse(corpse);
            return;
        }

        // Трупы хранятся по отдельности: куча может содержать трупы обеих команд,
        // каждый сохраняет свою команду и теги
        for (var i = 0; i < _mergeBuffer.Count; i++) {
            var corpse = _mergeBuffer[i];
            if (corpse == anchor) continue;

            for (var j = 0; j < corpse.Members.Count; j++) {
                anchor.AddExistingPart(corpse.Members[j], corpse.Members[j].Weight);
            }

            fr.RemoveCorpse(corpse.Id);
        }

        anchor.AddPart(request, weight);
        anchor.Tier = config.TierFor(anchor.Parts);
        anchor.MaxHealth = config.HealthFor(anchor.Parts);
        // Куча не лечится до полного: добавленные трупы добавляют своё здоровье
        anchor.Health = Mathf.Min(anchor.Health + weight * config.healthPerPart, anchor.MaxHealth);
    }

    /**
     * Более крупная куча остаётся на месте; при равном весе - ближайшая к новому трупу.
     */
    private static bool IsBetterAnchor(CorpseState candidate, CorpseState current, Vector2 position) {
        if (candidate.Parts != current.Parts) return candidate.Parts > current.Parts;

        return (candidate.Position - position).sqrMagnitude < (current.Position - position).sqrMagnitude;
    }

    private void RemoveDestroyed(Frame fr) {
        _removeBuffer.Clear();

        foreach (var pair in fr.Corpses) {
            if (pair.Value.Health <= 0) {
                _removeBuffer.Add(pair.Key);
            }
        }

        for (var i = 0; i < _removeBuffer.Count; i++) {
            fr.RemoveCorpse(_removeBuffer[i]);
        }
    }
}