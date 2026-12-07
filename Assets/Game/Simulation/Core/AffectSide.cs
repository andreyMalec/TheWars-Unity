/**
 * Determines which team an effect is allowed to affect, relative to the team that produced it.
 */
public enum AffectSide {
    Enemies,
    Allies,
    Everything,
}

public static class AffectSideUtility {
    public static bool Allows(AffectSide side, Team sourceTeam, Team targetTeam) {
        switch (side) {
            case AffectSide.Enemies:
                return targetTeam != sourceTeam;
            case AffectSide.Allies:
                return targetTeam == sourceTeam;
            default:
                return true;
        }
    }
}
