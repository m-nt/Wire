using UnityEngine;

namespace Wire.Examples
{
    // Author policy as an asset, but pass runtime state into the calculation.
    // 'default' means no eligible choice; ties use the smaller stable ID.
    [CreateAssetMenu(menuName = "Feature Wiring/Closest Target Policy")]
    public sealed class ClosestTargetPolicy : ScriptableObject
    {
        [SerializeField, Min(0)] private float range = 20f;

        public bool Prefer(float distanceSquared, ulong id, bool hasBest,
            float bestDistanceSquared, ulong bestId)
        {
            if (!(distanceSquared >= 0f && distanceSquared <= range * range)) return false;
            return !hasBest || distanceSquared < bestDistanceSquared ||
                (distanceSquared == bestDistanceSquared && id < bestId);
        }
    }
}
