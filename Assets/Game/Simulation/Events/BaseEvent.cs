public interface BaseEvent : IEvent {
    public int EntityId { get; }

    public struct Upgrade : BaseEvent {
        public int EntityId { get; }
        public ConfigId ConfigId { get; }

        public Upgrade(int entityId, ConfigId configId) {
            EntityId = entityId;
            ConfigId = configId;
        }
    }
}