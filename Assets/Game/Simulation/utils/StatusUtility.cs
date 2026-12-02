public static class StatusUtility {
    public static void EnqueueOnHit(Simulation s, StatusOnHit[] onHit, int sourceEntityId, int targetEntityId) {
        if (onHit == null) return;

        for (var i = 0; i < onHit.Length; i++) {
            var entry = onHit[i];
            if (entry.status == null) continue;

            s.StatusRequests.Enqueue(new StatusRequest {
                SourceEntityId = sourceEntityId,
                TargetEntityId = targetEntityId,
                Spec = entry.status.ToSpec(entry.durationTicks),
            });
        }
    }
}
