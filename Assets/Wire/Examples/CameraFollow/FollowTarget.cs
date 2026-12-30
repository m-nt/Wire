using System;
using UnityEngine;

namespace Wire.Examples
{
    // Put on a marker or a camera rig. The demo follows exactly (no offset).
    // With no unique active target the marker stays at its last position.
    public sealed class FollowTarget : MonoBehaviour
    {
        [SerializeField] private WireLink target;
        [SerializeField] private Vector3 offset;

        private void LateUpdate()
        {
            if (target != null && target.TryGet(out Transform actor))
                transform.position = actor.position - offset;
        }
    }
}
