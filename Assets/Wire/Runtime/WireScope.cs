// Runtime/WireScope.cs (modified)
using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Wire
{
    // The shared registry of components published under WireRole assets.
    // WireExport and WireLink use WireScope.Instance automatically.
    // No scene object, initialization script, or manual attachment is required.
    //
    // Use serialized references and Unity's GetComponent APIs for local references.
    // Use Wire for references outside the local GameObject or prefab hierarchy.
    //
    // Layer 0 is global. Positive layers isolate independent contexts.
    // Wire layers are simple integer labels, not Unity physics layers or bitmasks.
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
    // Main thread only. Publish returns a caller-owned registration lease.
    // Dispose that lease when the provider is no longer available.
    //
    // Constructing a separate WireScope remains supported for explicit binding
    // and isolated tests. Scopes do not inherit from one another.
    public sealed class WireScope : IDisposable
    {
        internal sealed class Entry : IDisposable
        {
            private List<Entry> bucket;

            internal readonly Component Source;
            internal readonly int Layer;
            internal readonly ulong? Id;

            internal Entry(
                List<Entry> bucket,
                Component source,
                int layer,
                ulong? id)
            {
                this.bucket = bucket;
                Source = source;
                Layer = layer;
                Id = id;
            }

            // Remove this exact registration, never its eventual replacement.
            public void Dispose()
            {
                if (bucket == null) return;

                bucket.Remove(this);
                bucket = null;
                WireEvents.Refresh();
            }
        }

        // Read-only information for editor tools and debugging.
        // This is a value, not a registration lease. It cannot remove an export.
        //
        // Source is the component provided to other GameObjects.
        // Layer 0 is global; positive layers isolate independent contexts.
        // Local references should still use Unity's GetComponent APIs.
        public readonly struct EntryInfo
        {
            public Component Source { get; }
            public int Layer { get; }
            public ulong? Id { get; }

            internal EntryInfo(
                Component source,
                int layer,
                ulong? id)
            {
                Source = source;
                Layer = layer;
                Id = id;
            }
        }

        // A cached read-only projection of an existing role bucket.
        // The underlying mutable collection and registration leases are never
        // returned to inspection callers.
        private sealed class EntryView : IReadOnlyList<EntryInfo>
        {
            private readonly List<Entry> entries;

            internal EntryView(List<Entry> entries)
            {
                this.entries = entries;
            }

            public int Count => entries.Count;

            public EntryInfo this[int index]
            {
                get
                {
                    var entry = entries[index];

                    return new EntryInfo(
                        entry.Source,
                        entry.Layer,
                        entry.Id);
                }
            }

            public IEnumerator<EntryInfo> GetEnumerator()
            {
                for (int i = 0; i < entries.Count; ++i)
                    yield return this[i];
            }

            IEnumerator IEnumerable.GetEnumerator()
            {
                return GetEnumerator();
            }
        }

        private static WireScope instance = new WireScope();

        private readonly Dictionary<WireRole, List<Entry>> roles =
            new Dictionary<WireRole, List<Entry>>();

        // Created lazily so normal gameplay does not allocate inspection views.
        private Dictionary<WireRole, EntryView> inspectionViews;

        // The default registry used automatically by WireExport and WireLink.
        public static WireScope Instance => instance;

        public bool Closed { get; private set; }

        // Clear surviving static registrations when domain reload is disabled.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetRegistry()
        {
            WireEvents.Reset();
            instance.Dispose();
            instance = new WireScope();
        }

        // Publish only when the component is ready to be discovered.
        // The caller owns the returned lease.
        //
        // A component may publish the same role on different layers.
        // Publishing the same role twice on the same layer is an error,
        // even when the two registrations specify different IDs.
        public IDisposable Publish(
            WireRole role,
            Component source,
            int layer = 0,
            ulong? id = null)
        {
            var lease = Register(role, source, layer, id);
            WireEvents.Refresh();
            return lease;
        }

        // Export stores its lease before dispatching potentially reentrant callbacks.
        internal IDisposable Register(WireRole role, Component source, int layer, ulong? id)
        {
            if (Closed)
                throw new ObjectDisposedException(nameof(WireScope));

            if (role == null)
                throw new ArgumentNullException(nameof(role));

            if (source == null)
                throw new ArgumentNullException(nameof(source));

            if (layer < 0)
                throw new ArgumentOutOfRangeException(
                    nameof(layer),
                    "A Wire layer must be zero or greater.");

            if (!roles.TryGetValue(role, out var entries))
            {
                entries = new List<Entry>();
                roles.Add(role, entries);
            }

            for (int i = entries.Count - 1; i >= 0; --i)
            {
                var entry = entries[i];

                if (entry.Source == null)
                {
                    entries.RemoveAt(i);
                }
                else if (entry.Source == source && entry.Layer == layer)
                {
                    throw new InvalidOperationException(
                        "This component already publishes this role on this layer.");
                }
            }

            var lease = new Entry(entries, source, layer, id);

            entries.Add(lease);

            return lease;
        }

        // Compatibility overload for existing positional ulong and ulong? IDs.
        // Integer literals now represent layers. Use id: for numeric ID literals.
        public IDisposable Publish(
            WireRole role,
            Component source,
            ulong? providerId)
        {
            return Publish(role, source, 0, providerId);
        }

        // A view can exist before its first provider is published.
        // Layer 0 sees every layer. No ID means all IDs for this role.
        // Cache the returned view when performing repeated reads.
        public Wire<T> Select<T>(
            WireRole role,
            int layer = 0,
            ulong? id = null)
            where T : class
        {
            if (role == null)
                throw new ArgumentNullException(nameof(role));

            if (layer < 0)
                throw new ArgumentOutOfRangeException(
                    nameof(layer),
                    "A Wire layer must be zero or greater.");

            return new Wire<T>(this, role, layer, id);
        }

        // Compatibility overload for existing positional ulong and ulong? IDs.
        // Integer literals now represent layers. Use id: for numeric ID literals.
        public Wire<T> Select<T>(
            WireRole role,
            ulong? providerId)
            where T : class
        {
            return Select<T>(role, 0, providerId);
        }

        internal List<Entry> Members(WireRole role)
        {
            return roles.TryGetValue(role, out var entries)
                ? entries
                : null;
        }

        // ---------------------------------------------------------------
        // Read-only inspection API for editor tools and debugging.
        //
        // These methods do not resolve T, choose a provider, publish anything,
        // or expose registration leases.
        //
        // As with the rest of WireScope, use only on the main thread.
        // Do not change registrations while enumerating them.
        // ---------------------------------------------------------------

        // Enumerates roles that currently have at least one registration.
        public IEnumerable<WireRole> GetAllRoles()
        {
            foreach (var pair in roles)
            {
                if (pair.Key != null && pair.Value.Count != 0)
                    yield return pair.Key;
            }
        }

        // Returns a live, read-only view of one role's registrations.
        // Cached after the first request for an existing role.
        // Use indexed access to avoid allocating an enumerator.
        public IReadOnlyList<EntryInfo> GetEntries(WireRole role)
        {
            if (role == null ||
                !roles.TryGetValue(role, out var entries))
            {
                return Array.Empty<EntryInfo>();
            }

            if (inspectionViews == null)
            {
                inspectionViews =
                    new Dictionary<WireRole, EntryView>();
            }

            if (!inspectionViews.TryGetValue(role, out var view))
            {
                view = new EntryView(entries);
                inspectionViews.Add(role, view);
            }

            return view;
        }

        // Flat enumeration for occasional inspection and debugging.
        public IEnumerable<(WireRole role, EntryInfo entry)> GetAllEntries()
        {
            foreach (var pair in roles)
            {
                if (pair.Key == null)
                    continue;

                var entries = pair.Value;

                for (int i = 0; i < entries.Count; ++i)
                {
                    var entry = entries[i];

                    yield return (
                        pair.Key,
                        new EntryInfo(
                            entry.Source,
                            entry.Layer,
                            entry.Id));
                }
            }
        }

        // Allocation-free alternative for frequently refreshed editor tools.
        // The caller owns and reuses the destination list.
        // Only inspection values are copied, never registration leases.
        public int CopyEntriesTo(
            List<(WireRole role, EntryInfo entry)> destination)
        {
            if (destination == null)
                throw new ArgumentNullException(nameof(destination));

            destination.Clear();

            foreach (var pair in roles)
            {
                if (pair.Key == null)
                    continue;

                var entries = pair.Value;

                for (int i = 0; i < entries.Count; ++i)
                {
                    var entry = entries[i];

                    destination.Add((
                        pair.Key,
                        new EntryInfo(
                            entry.Source,
                            entry.Layer,
                            entry.Id)));
                }
            }

            return destination.Count;
        }

        // Closing a scope invalidates its views and removes every registration.
        // Ordinary gameplay code should dispose its own leases, not Instance.
        public void Dispose()
        {
            if (Closed) return;

            Closed = true;

            foreach (var bucket in roles.Values)
                bucket.Clear();

            roles.Clear();

            inspectionViews?.Clear();
            WireEvents.Refresh();
        }
    }
}
