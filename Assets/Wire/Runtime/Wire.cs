// Wire.cs
using System;
using System.Collections.Generic;
using UnityEngine;

namespace Wire
{
    // Describes the result of looking up a provider on another GameObject.
    // Use Unity's GetComponent APIs for local hierarchy lookups instead.
    // The result considers only providers matching the role, type, ID, and layer.
    //
    // Missing:   No matching provider exists.
    // Inactive:  A matching provider exists but is not active and enabled,
    //            or the WireLink itself is disabled.
    // Ambiguous: More than one provider matches a single-target request.
    // Closed:    The registry has been disposed.
    // Ready:     A usable provider was found.
    //
    // Layer 0 is global. Positive layers isolate independent contexts.
    //
    // Split-screen example:
    //   Player 1 rig: WireExport.layer = 1, Camera 1 WireLink.layer = 1
    //   Player 2 rig: WireExport.layer = 2, Camera 2 WireLink.layer = 2
    //   AudioManager: WireExport.layer = 0  (global, visible to both cameras)
    // Camera 1 (layer 1) sees: Player 1 (1), Audio (0). NOT Player 2 (2).
    // Camera 2 (layer 2) sees: Player 2 (2), Audio (0). NOT Player 1 (1).
    // A global camera (layer 0) sees all three (and gets Ambiguous for a
    // single-target role if both players publish it).
    public enum WireState
    {
        Missing,
        Inactive,
        Ambiguous,
        Closed,
        Ready
    }

    // A reusable typed view of providers published under one WireRole.
    // Obtain a view with WireScope.Instance.Select<T>(role, layer, id).
    // Cache the view, not the result: providers may appear or disappear.
    //
    // Use serialized references for known objects that survive prefab creation.
    // Use GetComponent<T>() for components on the same GameObject.
    // Use GetComponentInParent<T>() and GetComponentInChildren<T>() for
    // references within the local hierarchy.
    //
    // Wire is for references outside that hierarchy, such as spawned objects
    // and scene services that cannot be assigned ahead of time.
    //
    // The former Here, Parent, Ancestors, Children, and Exact factories are
    // intentionally removed. Use Unity's own APIs for those references.
    //
    // Layer 0 sees every export. A positive layer sees its own layer and
    // global exports. Neither matching layer has priority over the other.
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
    // Main thread only. Reads do not allocate temporary collections.
    public sealed class Wire<T> where T : class
    {
        private readonly WireScope scope;
        private readonly WireRole role;
        private readonly int layer;
        private readonly ulong? id;

        internal WireRole Role => role;

        internal Wire(
            WireScope scope,
            WireRole role,
            int layer,
            ulong? id)
        {
            this.scope = scope;
            this.role = role;
            this.layer = layer;
            this.id = id;
        }

        // Returns true only when exactly one matching provider is usable.
        public bool TryGet(out T value)
        {
            return Resolve(out value) == WireState.Ready;
        }

        // Returns the reason a single provider could or could not be resolved.
        public WireState Resolve(out T value)
        {
            return Scan(scope, role, layer, id, null, out value);
        }

        // Copies all currently usable matching providers into the supplied list.
        // The caller owns the list and can reuse it between calls.
        // Multiple results are intentional. Order has no gameplay meaning.
        public int CopyTo(List<T> destination)
        {
            if (destination == null)
                throw new ArgumentNullException(nameof(destination));

            destination.Clear();

            Scan(scope, role, layer, id, destination, out _);

            return destination.Count;
        }

        internal WireState ReadMany(List<T> many, out T value)
            => Scan(scope, role, layer, id, many, out value);

        // Shared with WireLink so a typed read needs no temporary view.
        // Only the requested role bucket is scanned.
        //
        // Single-target reads count matching providers before checking activity.
        // An inactive duplicate must not silently change an ambiguous request
        // into a successful request.
        internal static WireState Scan(
            WireScope scope,
            WireRole role,
            int layer,
            ulong? id,
            List<T> many,
            out T value)
        {
            value = null;

            if (scope == null)
                return WireState.Missing;

            if (scope.Closed)
                return WireState.Closed;

            if (role == null)
                return WireState.Missing;

            var entries = scope.Members(role);

            if (entries == null)
                return WireState.Missing;

            int matches = 0;
            T single = null;

            for (int i = 0; i < entries.Count; ++i)
            {
                var entry = entries[i];

                // Either side can be global. Otherwise the layers must match.
                if (layer != 0 && entry.Layer != 0 && layer != entry.Layer)
                    continue;

                if (id.HasValue && id != entry.Id)
                    continue;

                Component source = entry.Source;

                // Check Unity's destroyed-object equality before casting
                // to an interface.
                if (source == null || !(source is T typed))
                    continue;

                ++matches;

                if (many == null && matches > 1)
                    return WireState.Ambiguous;

                if (!source.gameObject.activeInHierarchy)
                    continue;

                if (source is Behaviour behaviour &&
                    !behaviour.isActiveAndEnabled)
                {
                    continue;
                }

                single = typed;

                many?.Add(typed);
            }

            if (matches == 0)
                return WireState.Missing;

            if (single == null)
                return WireState.Inactive;

            value = single;

            return WireState.Ready;
        }
    }
}
