using UnityEngine;

namespace AlpineShred
{
    public enum RiderCrashType
    {
        HeelCatch,
        ToeCatch,
        ShortLanding,
        NoseDive,
        ObstacleHit,
        Shove
    }

    /// <summary>
    /// Course obstacles only. Bone names such as Spine must not count as a pine hit.
    /// </summary>
    public static class RiderObstacle
    {
        public static bool IsObstacle(Collider hit)
        {
            if (hit == null) return false;
            if (hit.GetComponentInParent<RiderRagdoll>() != null) return false;
            if (hit.GetComponentInParent<SnowboardController>() != null) return false;
            if (hit.GetComponentInParent<PackRivalAI>() != null) return false;
            string n = hit.name ?? "";
            // Grind rails are for riding, not crashing.
            if (hit.CompareTag("GrindRail") || n.IndexOf("GrindRail", System.StringComparison.OrdinalIgnoreCase) >= 0) return false;
            // Cave walls deflect and slide; a glancing touch must not ragdoll.
            if (n.IndexOf("IceCave", System.StringComparison.OrdinalIgnoreCase) >= 0) return false;
            if (n.IndexOf("Guardrail", System.StringComparison.OrdinalIgnoreCase) >= 0) return true;
            if (n.IndexOf("FinishGate", System.StringComparison.OrdinalIgnoreCase) >= 0) return true;
            if (n.IndexOf("Arch", System.StringComparison.OrdinalIgnoreCase) >= 0) return true;
            if (n.IndexOf("Wall", System.StringComparison.OrdinalIgnoreCase) >= 0) return true;
            if (n.StartsWith("Pine", System.StringComparison.OrdinalIgnoreCase)) return true;
            if (n.IndexOf("PineChunk", System.StringComparison.OrdinalIgnoreCase) >= 0) return true;
            if (n.IndexOf("PineTrunk", System.StringComparison.OrdinalIgnoreCase) >= 0) return true;
            return false;
        }
    }
}
