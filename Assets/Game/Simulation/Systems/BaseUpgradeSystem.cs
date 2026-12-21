public sealed class BaseUpgradeSystem : ISystem {
    public void Run(Simulation s, Frame fr) {
        if (!fr.IsBuyPhase) {
            s.UpgradeRequests.Clear();
            return;
        }

        while (s.UpgradeRequests.Count > 0) {
            var request = s.UpgradeRequests.Dequeue();

            if (fr.TryFindBaseByTeam(request.Team, out var baseState)) {
                var config = fr.FindConfig<BaseConfig>(baseState.ConfigId);
                if (baseState.ResourcesCollected < config.upgradeCost) {
                    continue;
                }

                var epoches = fr.Epoches();
                var nextIndex = epoches.IndexOf(config.epoch) + 1;
                if (nextIndex >= epoches.Length) continue;
                var next = epoches[nextIndex];
                var newEpochConfig = fr.FindConfig<BaseConfig>(next, EntityType.Type1);
                if (newEpochConfig == null) continue;

                baseState.Epoch = next;
                baseState.Health += config.healthPerUpgrade;
                baseState.MaxHealth = newEpochConfig.startHealth;
                baseState.ResourcesToUpgrade = newEpochConfig.upgradeCost;

                baseState.ConfigId = newEpochConfig.id;
                // Специализации привязаны к эпохе: выбор делается заново
                BuildingUtility.ResetSpecializations(fr, baseState);
                s.Events.Publish(new BaseEvent.Upgrade(baseState.Id, baseState.ConfigId));
            }
        }
    }
}