using UnityEngine;

/**
 * Точка прицеливания по цели: центр её коллайдера в 3D, а не точка на земле.
 * Спрайты юнитов выровнены по низу (pivot у ног), поэтому центр коллайдера поднят над землёй:
 *   - юнит: центр colliderBox (x спрайта — смещение по земле с учётом направления, y — высота)
 *           + высота полёта для летающих;
 *   - база: высота центра коллайдера базы (colliderOffset.y);
 *   - прочее (трупы и т.п.): позиция сущности.
 */
public static class AimUtility {
    public static bool TryGetAimPosition(Frame fr, int entityId, out EntityPosition aim) {
        if (fr.Units.TryGetValue(entityId, out var unit)) {
            aim = GetUnitAimPosition(fr, unit);
            return true;
        }

        if (fr.Bases.TryGetValue(entityId, out var baseState)) {
            var baseConfig = fr.FindConfig<BaseConfig>(baseState.ConfigId);
            var height = baseConfig != null ? Mathf.Max(0f, baseConfig.colliderOffset.y) : 0f;
            aim = baseState.Position.WithHeight(baseState.Position.height + height);
            return true;
        }

        return fr.TryGetEntityPosition(entityId, out aim);
    }

    public static EntityPosition GetUnitAimPosition(Frame fr, UnitState unit) {
        var config = fr.FindConfig<UnitConfig>(unit.ConfigId);
        if (config == null) return unit.Position;

        var center = Vector2.zero;
        if (config.colliderBox != null && config.colliderBox.Length == 2) {
            center = (config.colliderBox[0] + config.colliderBox[1]) * 0.5f;
        }

        var aim = UnitColliderUtility.ToWorldPosition(center, unit.Position,
            UnitColliderUtility.IsMirrored(unit.Direction));
        if (unit.Abilities.IsFlying) {
            aim = aim.WithHeight(aim.height + config.flyingHeight);
        }

        return aim;
    }

    /** Вертикальная скорость, с которой прямолетящий снаряд придёт на высоту цели к моменту подлёта. */
    public static float LinearVerticalVelocity(EntityPosition from, EntityPosition to, float speed) {
        if (speed <= 0f) return 0f;
        var distance = (to.Flat - from.Flat).magnitude;
        if (distance <= 0.0001f) return 0f;
        return (to.height - from.height) * speed / distance;
    }
}
