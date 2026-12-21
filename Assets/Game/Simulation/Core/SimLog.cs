using System;
using UnityEngine;

[Flags]
public enum LogCategory {
    None = 0,
    Phase = 1 << 0,
    Targeting = 1 << 1,
    Attack = 1 << 2,
    Damage = 1 << 3,
    Status = 1 << 4,
    Ability = 1 << 5,
    Trigger = 1 << 6,
    Death = 1 << 7,
    Corpse = 1 << 8,
    Spell = 1 << 9,
    Heal = 1 << 10,
    All = ~0,
}

/**
 * Лог боевой логики симуляции: "[t{тик}][Категория] сообщение".
 * Категории включаются/выключаются через Categories (например, из дебаг-меню),
 * Capture позволяет тестам перехватывать строки лога.
 */
public static class SimLog {
    // Выключен по умолчанию: Debug.Log на каждое событие боя сильно роняет FPS при большом числе юнитов.
    // Включается в дебаг-меню (F1); тесты получают строки через Capture независимо от Enabled
    public static bool Enabled = false;
    public static LogCategory Categories = LogCategory.All;

    // Дополнительный приёмник (тесты); вызывается даже при выключенном выводе в консоль
    public static Action<LogCategory, string> Capture;
    public static bool WriteToConsole = true;

    // Текущий кадр для тика и имён юнитов; выставляется Simulation перед каждым тиком
    public static Frame Frame;

    public static bool IsOn(LogCategory category) {
        return (Enabled || Capture != null) && (Categories & category) != 0;
    }

    public static void Log(LogCategory category, string message) {
        if (!IsOn(category)) return;

        var tick = Frame != null ? Frame.Tick : -1;
        var line = $"[t{tick}][{category}] {message}";
        Capture?.Invoke(category, line);
        if (Enabled && WriteToConsole) Debug.Log(line);
    }

    /** Имя сущности для лога: "Melee Unit#12(L)", "Base#1(R)", "Corpse#30". */
    public static string Name(int entityId) {
        var fr = Frame;
        if (entityId == 0) return "none";
        if (fr == null) return $"#{entityId}";

        if (fr.TryFindUnit(entityId, out var unit)) return Name(unit);
        if (fr.TryFindBase(entityId, out var baseState)) return $"Base#{entityId}({TeamLetter(baseState.Team)})";
        if (fr.TryFindCorpse(entityId, out _)) return $"Corpse#{entityId}";
        if (fr.TryFindTurret(entityId, out var turret)) return $"Turret#{entityId}({TeamLetter(turret.Team)})";
        if (fr.TryFindProjectile(entityId, out _)) return $"Projectile#{entityId}";
        if (fr.TryFindSpell(entityId, out _)) return $"Spell#{entityId}";
        return $"#{entityId}";
    }

    public static string Name(UnitState unit) {
        if (unit == null) return "none";
        var config = Frame?.FindConfig<UnitConfig>(unit.ConfigId);
        var name = config != null ? config.name : "Unit";
        var charm = unit.CharmedByStatus ? "*" : "";
        return $"{name}#{unit.Id}({TeamLetter(unit.Team)}{charm})";
    }

    public static string Hp(UnitState unit) {
        return $"{unit.Health}/{unit.MaxHealth}";
    }

    private static string TeamLetter(Team team) {
        return team == Team.Left ? "L" : "R";
    }
}
