public static class StatusUtility {
    public static void EnqueueOnHit(
        Simulation s,
        StatusOnHit[] onHit,
        int sourceEntityId,
        int targetEntityId
    ) {
        if (onHit == null) return;

        for (var i = 0; i < onHit.Length; i++) {
            var entry = onHit[i];
            if (entry.status == null) continue;

            var hitsToProc = entry.hitsToProc <= 0 ? 1 : entry.hitsToProc;
            if (!s.StatusHits.RegisterHit(sourceEntityId, targetEntityId, entry.status.id, hitsToProc)) {
                SimLog.Log(LogCategory.Status,
                    $"{entry.status.name}: попадание {SimLog.Name(sourceEntityId)} -> {SimLog.Name(targetEntityId)} засчитано, нужно {hitsToProc}");
                continue;
            }

            s.StatusRequests.Enqueue(new StatusRequest {
                SourceEntityId = sourceEntityId,
                TargetEntityId = targetEntityId,
                Spec = entry.status.ToSpec(entry.durationTicks),
            });
        }
    }
}
