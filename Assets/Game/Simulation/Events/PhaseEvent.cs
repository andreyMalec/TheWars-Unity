public sealed class PhaseEvent : IEvent {
    public GamePhase Phase { get; }
    public float SecondsRemaining { get; }

    public PhaseEvent(GamePhase phase, float secondsRemaining) {
        Phase = phase;
        SecondsRemaining = secondsRemaining;
    }
}
