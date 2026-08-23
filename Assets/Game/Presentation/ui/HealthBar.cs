using UnityEngine;

public class HealthBar : ProgressBar {
    public void Present(in UnitState state) {
        if (!state.IsAlive) {
            root.gameObject.SetActive(false);
            return;
        }

        var scaleX = state.Direction == UnitDirection.Left ? -1f : 1f;
        root.localScale = new Vector3(scaleX, 1f, 1f);

        Present(state.Health, state.MaxHealth);
    }

    public void Present(in BaseState state) {
        var scaleX = state.Team == Team.Left ? 1f : -1f;
        root.localScale = new Vector3(scaleX, 1f, 1f);

        Present(state.Health, state.MaxHealth);
    }
}