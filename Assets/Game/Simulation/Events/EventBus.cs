public class EventBus {
    private readonly EventChannel<UnitEvent> _unit = new();
    private readonly EventChannel<TurretEvent> _turret = new();
    private readonly EventChannel<BaseEvent> _base = new();
    private readonly EventChannel<ProjectileEvent> _proj = new();
    private readonly EventChannel<SpellEvent> _spell = new();
    private readonly EventChannel<PhaseEvent> _phase = new();

    public void Subscribe(IEventListener<UnitEvent> listener) {
        _unit.Subscribe(listener);
    }

    public void Unsubscribe(IEventListener<UnitEvent> listener) {
        _unit.Unsubscribe(listener);
    }

    public void Publish(UnitEvent e) {
        _unit.Publish(e);
    }

    public void Subscribe(IEventListener<TurretEvent> listener) {
        _turret.Subscribe(listener);
    }

    public void Unsubscribe(IEventListener<TurretEvent> listener) {
        _turret.Unsubscribe(listener);
    }

    public void Publish(TurretEvent e) {
        _turret.Publish(e);
    }

    public void Subscribe(IEventListener<BaseEvent> listener) {
        _base.Subscribe(listener);
    }

    public void Unsubscribe(IEventListener<BaseEvent> listener) {
        _base.Unsubscribe(listener);
    }

    public void Publish(BaseEvent e) {
        _base.Publish(e);
    }

    public void Subscribe(IEventListener<ProjectileEvent> listener) {
        _proj.Subscribe(listener);
    }

    public void Unsubscribe(IEventListener<ProjectileEvent> listener) {
        _proj.Unsubscribe(listener);
    }

    public void Publish(ProjectileEvent e) {
        _proj.Publish(e);
    }

    public void Subscribe(IEventListener<SpellEvent> listener) {
        _spell.Subscribe(listener);
    }

    public void Unsubscribe(IEventListener<SpellEvent> listener) {
        _spell.Unsubscribe(listener);
    }

    public void Publish(SpellEvent e) {
        _spell.Publish(e);
    }

    public void Subscribe(IEventListener<PhaseEvent> listener) {
        _phase.Subscribe(listener);
    }

    public void Unsubscribe(IEventListener<PhaseEvent> listener) {
        _phase.Unsubscribe(listener);
    }

    public void Publish(PhaseEvent e) {
        _phase.Publish(e);
    }
}