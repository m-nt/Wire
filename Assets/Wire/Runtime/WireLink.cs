// WireLink.cs
using System;
using System.Collections.Generic;
using UnityEngine;

namespace Wire
{
    // Put WireLink on the consumer that needs a reference to another GameObject.
    // Assign the same WireRole asset used by the provider's WireExport.
    // No scene setup, root object, or manual binding is required.
    //
    // Use serialized references and Unity's GetComponent APIs for components
    // on the same GameObject or within the local prefab hierarchy.
    // Use WireLink for external references that cannot be assigned in advance.
    //
    // Leave Layer at 0 for ordinary use. A layer-0 link sees every export.
    // A positive layer sees exports on the same layer and global exports.
    // SetLayer lets spawned prefab instances choose their context at runtime.
    //
    // Split-screen example:
    //   Player 1 rig: WireExport.layer = 1, Camera 1 WireLink.layer = 1
    //   Player 2 rig: WireExport.layer = 2, Camera 2 WireLink.layer = 2
    //   AudioManager: WireExport.layer = 0  (global, visible to both cameras)
    // Camera 1 (layer 1) sees: Player 1 (1), Audio (0). NOT Player 2 (2).
    // Camera 2 (layer 2) sees: Player 2 (2), Audio (0). NOT Player 1 (1).
    // A global camera (layer 0) sees all three (and gets Ambiguous for a
    // single-target role if both players publish it).
    //
    // TryGet requests one usable provider.
    // Resolve also explains why a request failed.
    // CopyTo collects every usable matching provider.
    public sealed class WireLink : MonoBehaviour, IWireMember
    {
        [Tooltip("The Role asset shared with the provider's WireExport.")]
        [SerializeField] private WireRole role;

        [Tooltip("0 sees every layer. A positive layer sees its own layer and global exports.")]
        [Min(0)]
        [SerializeField] private int layer = 0;

        private WireScope scope;
        private bool explicitlyBound;

        internal WireScope CurrentScope => explicitlyBound ? scope : WireScope.Instance;
        internal WireRole Role => role;
        private void OnEnable() => WireEvents.Refresh();
        private void OnDisable() => WireEvents.Refresh();

        // Automatic binding needs no WireRoot or scene initialization.
        // An explicit Bind call made before Awake is respected.
        private void Awake()
        {
            if (!explicitlyBound && role == null)
            {
                Debug.LogError(
                    "[Wiring] Assign a Role asset to WireLink.",
                    this);
            }
        }

        // Optional explicit binding for existing callers and isolated tests.
        // Bind(null) disconnects the link.
        // Bind(WireScope.Instance) restores automatic global binding.
        public void Bind(WireScope next)
        {
            explicitlyBound = !ReferenceEquals(next, WireScope.Instance);
            scope = explicitlyBound ? next : null;
            WireEvents.Refresh();

            if (next != null && role == null)
            {
                Debug.LogError(
                    "[Wiring] Assign a Role asset to WireLink.",
                    this);
            }
        }

        // Changes the matching layer immediately.
        // No rebinding or scene traversal is required.
        public void SetLayer(int layer)
        {
            if (layer < 0)
                throw new ArgumentOutOfRangeException(
                    nameof(layer),
                    "A Wire layer must be zero or greater.");

            this.layer = layer;
            WireEvents.Refresh();
        }

        public bool TryGet<T>(
            out T value,
            ulong? id = null)
            where T : class
        {
            return Resolve(out value, id) == WireState.Ready;
        }

        public WireState Resolve<T>(
            out T value,
            ulong? id = null)
            where T : class
        {
            return Read(null, out value, id);
        }

        // Reuse the destination list to avoid allocating on repeated reads.
        public int CopyTo<T>(
            List<T> destination,
            ulong? id = null)
            where T : class
        {
            if (destination == null)
                throw new ArgumentNullException(nameof(destination));

            destination.Clear();

            Read(destination, out _, id);

            return destination.Count;
        }

        internal WireState Read<T>(
            List<T> many,
            out T value,
            ulong? id)
            where T : class
        {
            value = null;

            if (!isActiveAndEnabled)
                return WireState.Inactive;

            var current = explicitlyBound
                ? scope
                : WireScope.Instance;

            return Wire<T>.Scan(
                current,
                role,
                layer,
                id,
                many,
                out value);
        }
    }
}
