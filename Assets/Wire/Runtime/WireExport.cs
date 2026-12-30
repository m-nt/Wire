// WireExport.cs
using System;
using UnityEngine;

namespace Wire
{
    // Put WireExport on the GameObject that provides a component to others.
    // Assign a WireRole asset. If there is exactly one other gameplay script
    // on this GameObject, WireExport can use it automatically.
    // Otherwise, assign Source explicitly to choose the component to publish.
    //
    // WireExport publishes when enabled and withdraws when disabled or destroyed.
    // No scene setup, root object, or manual registration is required.
    //
    // Use serialized references and Unity's GetComponent APIs for local references.
    // Use WireExport when other GameObjects need to discover this provider.
    //
    // Leave Layer at 0 for ordinary use. A layer-0 export is visible to everyone.
    // A positive layer limits visibility to matching links and global links.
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
    // Use WireScope.Instance.Publish directly instead when enabling a component
    // does not mean that its gameplay state is ready.
    public sealed class WireExport : MonoBehaviour, IWireMember
    {
        [Tooltip("The Role asset shared with consumers' WireLinks.")]
        [SerializeField] private WireRole role;

        [Tooltip("The component to publish. Leave empty only when this GameObject has exactly one other gameplay script.")]
        [SerializeField] private Component source;

        [Tooltip("0 is visible to everyone. A positive layer isolates this provider.")]
        [Min(0)]
        [SerializeField] private int layer = 0;

        private WireScope scope;
        private WireScope publishedScope;
        private IDisposable lease;
        private bool explicitlyBound;

        // Fill the Inspector field automatically when the component is added
        // and the intended source is unambiguous.
        private void Reset()
        {
            source = FindSingleSource();
        }

        // Optional explicit binding for existing callers and isolated tests.
        // Bind(null) withdraws and disconnects the export.
        // Bind(WireScope.Instance) restores automatic global binding.
        public void Bind(WireScope next)
        {
            var current = explicitlyBound
                ? scope
                : WireScope.Instance;

            if (!ReferenceEquals(current, next))
                Withdraw();

            explicitlyBound = !ReferenceEquals(next, WireScope.Instance);
            scope = explicitlyBound ? next : null;

            Refresh();
        }

        // Move this registration to another layer immediately.
        // Disabled exports remember the layer and publish on their next enable.
        public void SetLayer(int layer)
        {
            if (layer < 0)
                throw new ArgumentOutOfRangeException(
                    nameof(layer),
                    "A Wire layer must be zero or greater.");

            if (this.layer == layer)
                return;

            Withdraw();

            this.layer = layer;

            Refresh();
        }

        private void OnEnable()
        {
            Refresh();
        }

        private void OnDisable()
        {
            Withdraw();
        }

        private void OnDestroy()
        {
            Withdraw();
        }

        private void Refresh()
        {
            var current = explicitlyBound
                ? scope
                : WireScope.Instance;

            // A previous play session may have owned the old registration
            // when Unity's domain reload was disabled.
            if (lease != null && !ReferenceEquals(publishedScope, current))
                Withdraw();

            if (current == null ||
                current.Closed ||
                lease != null ||
                !isActiveAndEnabled)
            {
                return;
            }

            if (role == null)
            {
                Debug.LogError(
                    "[Wiring] Assign a Role asset to WireExport.",
                    this);

                return;
            }

            // An unassigned Source is convenient for simple GameObjects.
            // Never choose arbitrarily between multiple gameplay components.
            // A destroyed explicitly assigned source is not silently replaced.
            if (ReferenceEquals(source, null))
                source = FindSingleSource();

            if (source == null)
            {
                Debug.LogError(
                    "[Wiring] Assign the Source component to WireExport. " +
                    "Automatic selection requires exactly one other gameplay " +
                    "script on this GameObject.",
                    this);

                return;
            }

            lease = current.Register(role, source, layer, null);
            publishedScope = current;
            WireEvents.Refresh();
        }

        // This is local Unity component configuration, not a Wire query.
        // It runs only when configuring an export without an assigned source,
        // never during TryGet, Resolve, or CopyTo.
        //
        // Built-in components such as Rigidbody and Camera can be published
        // by assigning them explicitly in the Source field.
        private Component FindSingleSource()
        {
            var components = GetComponents<MonoBehaviour>();

            MonoBehaviour candidate = null;

            for (int i = 0; i < components.Length; ++i)
            {
                var component = components[i];

                if (component == null ||
                    component is WireExport ||
                    component is WireLink || component is WireListenerBase)
                {
                    continue;
                }

                if (candidate != null)
                    return null;

                candidate = component;
            }

            return candidate;
        }

        private void Withdraw()
        {
            var previous = lease;
            lease = null;
            publishedScope = null;
            previous?.Dispose();
        }
    }
}
