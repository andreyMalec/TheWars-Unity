using System.Collections.Generic;
using UnityEngine;

/**
 * Куча трупов. В отличие от юнита не живёт по времени, но копится: ближайшие трупы
 * сливаются в одну кучу, а с определённого веса куча становится горой и блокирует проход.
 * Каждый труп в куче учитывается отдельно: своя команда, свой конфиг юнита-источника,
 * свои теги (Свежий, Механический и т.д.) — поэтому куча из врага и союзника
 * при воскрешении отдаёт только союзника.
 */
public sealed class CorpseState : Damageable {
    public int Id { get; set; }
    public ConfigId ConfigId { get; set; }
    public EntityPosition Position { get; set; }

    public int Health { get; set; }
    public int MaxHealth { get; set; }

    // Общий вес кучи (для размера/радиуса/здоровья): складывается из весов трупов внутри
    public int Parts { get; set; }
    public CorpsePileTier Tier { get; set; }

    // Теги кучи: объединение тегов всех трупов в ней (для таргетинга/способностей)
    public CorpseTagSet Tags { get; } = new();

    /**
     * Отдельный труп внутри кучи. Команда хранится здесь, а не на куче:
     * в куче после боя могут лежать трупы обеих сторон.
     */
    public sealed class Part {
        public Team Team;
        public ConfigId SourceUnitConfigId;
        public int Weight;
        public CorpseTagSet Tags { get; } = new();
    }

    public readonly List<Part> Members = new();

    // Команда кучи для общего API Damageable — определяется по первому трупу;
    // для проверок «свой/чужой» и воскрешения используется Members[i].Team
    public Team Team {
        get { return Members.Count > 0 ? Members[0].Team : Team.Left; }
    }

    public bool IsMountain => Tier == CorpsePileTier.Mountain;

    public void AddPart(CorpseSpawnRequest request, int weight) {
        var part = new Part {
            Team = request.Team,
            SourceUnitConfigId = request.SourceUnitConfigId,
            Weight = weight,
        };
        if (request.Tags != null) {
            part.Tags.Set(request.Tags);
        }

        Members.Add(part);
        Parts += weight;
        Tags.AddRange(part.Tags.Tags);
    }

    public void AddExistingPart(Part source, int weight) {
        Members.Add(source);
        Parts += weight;
        Tags.AddRange(source.Tags.Tags);
    }

    /**
     * Есть ли в куче труп указанной команды с данным тегом.
     */
    public bool HasAllyPart(Team team) {
        for (var i = 0; i < Members.Count; i++) {
            if (Members[i].Team == team) return true;
        }

        return false;
    }

    /**
     * Забирает один труп указанной команды (для воскрешения/поглощения).
     * Возвращает конфиг юнита-источника или 0, если таких трупов в куче нет.
     */
    public ConfigId TakePart(Team team) {
        for (var i = 0; i < Members.Count; i++) {
            var part = Members[i];
            if (part.Team != team) continue;

            var configId = part.SourceUnitConfigId;
            Members.RemoveAt(i);
            Parts = Mathf.Max(0, Parts - part.Weight);
            return configId;
        }

        return default;
    }

    public bool HasParts => Members.Count > 0;

    public void RecalcTags() {
        Tags.Clear();
        for (var i = 0; i < Members.Count; i++) {
            Tags.AddRange(Members[i].Tags.Tags);
        }
    }
}
