using UnityEngine;

public static class BallisticsUtility {
    private const float Epsilon = 0.0001f;

    public static Vector2 ResolveTargetVelocity(Frame fr, int targetEntityId) {
        if (fr.TryGetUnit(targetEntityId, out var unit, out var config) && unit.IsMoving) {
            var destination = fr.GetEnemyBasePosition(unit);
            var toDestination = destination - unit.Position;
            if (toDestination.sqrMagnitude > Epsilon) {
                return toDestination.normalized * config.speed;
            }
        }

        return Vector2.zero;
    }

    /**
     * Прицеливание в изометрической плоскости (2D): направление на упреждённую точку
     * с учётом скорости цели. Гравитация/высота не используются.
     */
    /**
     * Баллистическое прицеливание с третьей координатой (высотой):
     *   origin/target — точки в плоскости поля (x, y), originHeight/targetHeight — высоты над полем.
     * Возвращает горизонтальную скорость (в плоскости x,y), verticalVelocity — начальную вертикальную скорость.
     * Полёт считается по параболе под действием gravity; горизонтальная скорость постоянна.
     */
    public static Vector2 CalculateAimedBallisticVelocity(
        Vector2 originPlane,
        float originHeight,
        Vector2 targetPlane,
        float targetHeight,
        Vector2 targetVelocity,
        float launchSpeed,
        float gravity,
        bool preferredHighArc,
        bool autoSwitchArcRoot,
        out float verticalVelocity
    ) {
        verticalVelocity = 0f;
        var toTarget = targetPlane - originPlane;
        var horizontalDistance = toTarget.magnitude;
        var planeDir = horizontalDistance > Epsilon ? toTarget / horizontalDistance : Vector2.right;

        if (launchSpeed <= Epsilon || gravity <= Epsilon || horizontalDistance <= Epsilon) {
            return planeDir * launchSpeed;
        }

        var heightDelta = targetHeight - originHeight;
        var interceptTime = CalculateInterceptTime(toTarget, targetVelocity, launchSpeed);
        var planeVelocity = planeDir * launchSpeed;

        for (var i = 0; i < 2; i++) {
            var predictedPosition = targetPlane + targetVelocity * interceptTime;
            var toPredicted = predictedPosition - originPlane;
            var distance = toPredicted.magnitude;
            if (distance <= Epsilon) {
                return planeDir * launchSpeed;
            }

            if (!TryCalculateBallisticLaunchWithFallback(
                    new Vector2(distance, heightDelta),
                    launchSpeed,
                    gravity,
                    preferredHighArc,
                    autoSwitchArcRoot,
                    out var launchDirection,
                    out var flightTime)) {
                planeVelocity = toPredicted / distance * launchSpeed;
                verticalVelocity = 0f;
                break;
            }

            // launchDirection.x — косинус угла (доля горизонтальной скорости),
            // launchDirection.y — синус угла (доля вертикальной скорости)
            var directionInPlane = toPredicted / distance;
            planeVelocity = directionInPlane * (launchDirection.x * launchSpeed);
            verticalVelocity = launchDirection.y * launchSpeed;
            interceptTime = flightTime;
        }

        return planeVelocity;
    }

    public static Vector2 CalculateAimedDirection(
        Vector2 origin,
        Vector2 targetPosition,
        Vector2 targetVelocity,
        float projectileSpeed
    ) {
        var toTarget = targetPosition - origin;
        if (toTarget.sqrMagnitude <= Epsilon) {
            return Vector2.right;
        }

        if (projectileSpeed <= Epsilon || targetVelocity.sqrMagnitude <= Epsilon) {
            return toTarget.normalized;
        }

        var interceptTime = CalculateInterceptTime(toTarget, targetVelocity, projectileSpeed);
        var predicted = targetPosition + targetVelocity * interceptTime;
        var toPredicted = predicted - origin;
        return toPredicted.sqrMagnitude > Epsilon ? toPredicted.normalized : toTarget.normalized;
    }

    public static Vector2 CalculateAimedBallisticDirection(
        Vector2 origin,
        Vector2 targetPosition,
        Vector2 targetVelocity,
        float launchSpeed,
        float gravity,
        bool preferredHighArc,
        bool autoSwitchArcRoot
    ) {
        var toTarget = targetPosition - origin;
        var direction = toTarget.sqrMagnitude > Epsilon ? toTarget.normalized : Vector2.right;

        if (launchSpeed <= Epsilon || gravity <= Epsilon || toTarget.sqrMagnitude <= Epsilon) {
            return direction;
        }

        var interceptTime = CalculateInterceptTime(toTarget, targetVelocity, launchSpeed);

        for (var i = 0; i < 2; i++) {
            var predictedPosition = targetPosition + targetVelocity * interceptTime;
            var toPredicted = predictedPosition - origin;
            if (!TryCalculateBallisticLaunchWithFallback(new Vector2(toPredicted.magnitude, 0f), launchSpeed,
                    gravity, preferredHighArc, autoSwitchArcRoot,
                    out var ballisticDirection, out var flightTime)) {
                if (toPredicted.sqrMagnitude > Epsilon) {
                    direction = toPredicted.normalized;
                }

                break;
            }

            // ballisticDirection.x — доля горизонтальной скорости, .y — вертикальной (в 2D-плоскости не используется)
            direction = toPredicted.sqrMagnitude > Epsilon
                ? toPredicted.normalized * ballisticDirection.x
                : Vector2.right;
            interceptTime = flightTime;
        }

        return direction;
    }

    public static bool TryCalculateBallisticLaunchWithFallback(
        Vector2 toTarget,
        float launchSpeed,
        float gravity,
        bool preferredHighArc,
        bool autoSwitchArcRoot,
        out Vector2 direction,
        out float flightTime
    ) {
        if (TryCalculateBallisticLaunch(toTarget, launchSpeed, gravity, preferredHighArc, out direction, out flightTime)) {
            return true;
        }

        if (!autoSwitchArcRoot) {
            return false;
        }

        return TryCalculateBallisticLaunch(toTarget, launchSpeed, gravity, !preferredHighArc, out direction,
            out flightTime);
    }

    public static bool TryCalculateBallisticLaunch(
        Vector2 toTarget,
        float launchSpeed,
        float gravity,
        bool highArc,
        out Vector2 direction,
        out float flightTime
    ) {
        direction = Vector2.zero;
        flightTime = 0f;

        if (toTarget.sqrMagnitude <= Epsilon || launchSpeed <= Epsilon || gravity <= Epsilon) {
            return false;
        }

        var dx = toTarget.x;
        var dy = toTarget.y;
        var absDx = Mathf.Abs(dx);
        if (absDx <= Epsilon) {
            return false;
        }

        var speedSq = launchSpeed * launchSpeed;
        var discriminant = speedSq * speedSq - gravity * (gravity * absDx * absDx + 2f * dy * speedSq);
        if (discriminant < 0f) {
            return false;
        }

        var sqrtDiscriminant = Mathf.Sqrt(discriminant);
        var numerator = highArc ? speedSq + sqrtDiscriminant : speedSq - sqrtDiscriminant;
        var tanTheta = numerator / (gravity * absDx);
        var cosTheta = 1f / Mathf.Sqrt(1f + tanTheta * tanTheta);
        if (cosTheta <= Epsilon) {
            return false;
        }

        var sinTheta = tanTheta * cosTheta;
        var horizontalSign = dx >= 0f ? 1f : -1f;
        direction = new Vector2(cosTheta * horizontalSign, sinTheta);
        flightTime = absDx / (launchSpeed * cosTheta);
        return true;
    }

    public static float CalculateInterceptTime(Vector2 toTarget, Vector2 targetVelocity, float projectileSpeed) {
        var speedSq = projectileSpeed * projectileSpeed;
        var targetSpeedSq = targetVelocity.sqrMagnitude;
        var a = targetSpeedSq - speedSq;
        var b = 2f * Vector2.Dot(targetVelocity, toTarget);
        var c = toTarget.sqrMagnitude;

        if (Mathf.Abs(a) <= Epsilon) {
            if (Mathf.Abs(b) <= Epsilon) {
                return 0f;
            }

            var linearTime = -c / b;
            return Mathf.Max(0f, linearTime);
        }

        var discriminant = b * b - 4f * a * c;
        if (discriminant < 0f) {
            return 0f;
        }

        var sqrtDiscriminant = Mathf.Sqrt(discriminant);
        var t1 = (-b - sqrtDiscriminant) / (2f * a);
        var t2 = (-b + sqrtDiscriminant) / (2f * a);

        var hasPositiveTime = false;
        var bestTime = 0f;
        if (t1 > 0f) {
            bestTime = t1;
            hasPositiveTime = true;
        }

        if (t2 > 0f) {
            bestTime = hasPositiveTime ? Mathf.Min(bestTime, t2) : t2;
            hasPositiveTime = true;
        }

        return hasPositiveTime ? bestTime : 0f;
    }
}

