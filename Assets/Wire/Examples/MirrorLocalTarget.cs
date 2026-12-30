#if FEATURE_WIRING_MIRROR
using System;
using Mirror;
using UnityEngine;

namespace Wire.Examples
{
    // Place under a CLIENT WireRoot, never under the server match root.
    // For presentation only. Mirrors Mirror's existing local-player pointer;
    // there is no FindObjects call or need to edit the network player prefab.
    public sealed class MirrorLocalTarget : MonoBehaviour, IWireMember
    {
        [SerializeField] private WireRole localTarget;
        private WireScope scope;
        private NetworkIdentity current;
        private uint currentId;
        private IDisposable lease;

        public void Bind(WireScope next)
        {
            if (scope == next) return;
            Withdraw();
            scope = next;
            if (scope != null && localTarget == null)
                Debug.LogError("Assign the local target role.", this);
        }

        private void Update()
        {
            if (scope == null || scope.Closed || localTarget == null) { Withdraw(); return; }
            var player = NetworkClient.localPlayer;
            if (player == null || !player.isLocalPlayer || player.netId == 0) { Withdraw(); return; }
            if (player == current && player.netId == currentId) return;
            Withdraw();
            lease = scope.Publish(localTarget, player.transform, player.netId);
            current = player;
            currentId = player.netId;
        }

        private void OnDisable() => Withdraw();
        private void Withdraw()
        {
            lease?.Dispose();
            lease = null;
            current = null;
            currentId = 0;
        }
    }
}
#endif
