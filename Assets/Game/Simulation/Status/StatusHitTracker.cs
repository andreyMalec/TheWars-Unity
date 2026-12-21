using System;
using System.Collections.Generic;

/**
 * Counts hits between a source, a target and a status config so a status can require
 * several hits before it procs (StatusOnHit.hitsToProc).
 */
public sealed class StatusHitTracker {
    private readonly Dictionary<HitKey, int> _counters = new();

    public bool RegisterHit(int sourceEntityId, int targetEntityId, ConfigId statusId, int hitsToProc) {
        if (hitsToProc <= 1) return true;

        var key = new HitKey(sourceEntityId, targetEntityId, statusId);
        _counters.TryGetValue(key, out var count);
        count++;
        // Статус срабатывает на N-м попадании, после чего счётчик начинается заново
        if (count >= hitsToProc) {
            _counters.Remove(key);
            return true;
        }

        _counters[key] = count;
        return false;
    }

    public bool ShouldProc(int sourceEntityId, int targetEntityId, ConfigId statusId, int hitsToProc) {
        if (hitsToProc <= 1) return true;

        var key = new HitKey(sourceEntityId, targetEntityId, statusId);
        _counters.TryGetValue(key, out var count);
        return count + 1 >= hitsToProc;
    }

    public void Clear() {
        _counters.Clear();
    }

    private readonly struct HitKey : IEquatable<HitKey> {
        private readonly int _source;
        private readonly int _target;
        private readonly ConfigId _status;

        public HitKey(int source, int target, ConfigId status) {
            _source = source;
            _target = target;
            _status = status;
        }

        public bool Equals(HitKey other) {
            return _source == other._source && _target == other._target && _status == other._status;
        }

        public override bool Equals(object obj) {
            return obj is HitKey other && Equals(other);
        }

        public override int GetHashCode() {
            return HashCode.Combine(_source, _target, _status.Value);
        }
    }
}