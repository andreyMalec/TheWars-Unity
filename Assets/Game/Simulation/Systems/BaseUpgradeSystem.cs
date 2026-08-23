public sealed class BaseUpgradeSystem : ISystem {
    public void Run(Simulation s, Frame fr) {
        while (s.UpgradeRequests.Count > 0) {
            var request = s.UpgradeRequests.Dequeue();

            if (fr.TryFindBaseByTeam(request.Team, out var baseState)) {
                var config = fr.FindConfig<BaseConfig>(baseState.ConfigId);
                if (baseState.ResourcesCollected < config.upgradeCost) {
                    continue;
                }

                var newEpochConfig = fr.FindConfig<BaseConfig>(baseState.Epoch + 1, EntityType.Type1);
                if (newEpochConfig == null) continue;

                baseState.Epoch += 1;
                baseState.Health += config.healthPerUpgrade;
                baseState.MaxHealth = newEpochConfig.startHealth;
                baseState.ResourcesToUpgrade = newEpochConfig.upgradeCost;

                baseState.ConfigId = newEpochConfig.id;
                s.Events.Publish(new BaseEvent.Upgrade(baseState.Id, baseState.ConfigId));
            }
        }
    }
}