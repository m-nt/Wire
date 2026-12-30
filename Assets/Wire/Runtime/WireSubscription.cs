using System;
using System.Collections.Generic;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Wire
{
    // A dynamic Link, fixed selection or unscoped asset. Reuse Scan for both
    // single and multi-source subscriptions, including inactive duplicates.
    internal sealed class Query<T> where T : class
    {
        internal readonly WireLink Link;
        private readonly Wire<T> view;
        private readonly WireEventBase channel;
        private readonly ulong? id;
        internal WireRole Role => Link != null ? Link.Role : view?.Role;
        internal bool Asset => !ReferenceEquals(channel, null);
        internal bool Destroyed => (!ReferenceEquals(Link, null) && Link == null) || (Asset && channel == null);

        internal Query(WireLink link, ulong? id)
        {
            if (link == null) throw new ArgumentNullException(nameof(link));
            Link = link;
            this.id = id;
        }
        internal Query(Wire<T> view) { this.view = view ?? throw new ArgumentNullException(nameof(view)); }
        internal Query(WireEventBase channel)
        {
            if (channel == null) throw new ArgumentNullException(nameof(channel));
            this.channel = channel;
        }

        internal WireState Resolve(List<T> many, out T source)
        {
            many?.Clear();
            source = null;
            if (Destroyed) return WireState.Missing;
            if (Asset) { source = channel as T; return WireState.Ready; }
            if (view != null) return view.ReadMany(many, out source);
            return Link.Read(many, out source, id);
        }
    }

    internal abstract class Subscription : IDisposable
    {
        internal readonly string Mode;
        internal readonly Type Contract;
        internal readonly Object Receiver;
        internal abstract WireRole Role { get; }
        internal abstract WireLink Link { get; }
        internal WireState State;
        internal long Deliveries;
        internal int LastFrame = -1;
        internal bool Done { get; private set; }

        protected Subscription(string mode, Type contract, Delegate callback)
        {
            if (callback == null) throw new ArgumentNullException(nameof(callback));
            Mode = mode;
            Contract = contract;
            Receiver = callback.Target as Object;
        }
        protected bool ReceiverGone => !ReferenceEquals(Receiver, null) && Receiver == null;
        protected void Count() { ++Deliveries; LastFrame = Time.frameCount; }
        internal abstract void UpdateBinding();
        internal abstract void CopyInfo(List<WireSubscriptionInfo> destination);
        protected abstract void Detach();
        public void Dispose()
        {
            if (Done) return;
            Done = true;
            WireEvents.Forget(this);
            Detach();
        }
    }

    internal sealed class Watcher<T> : Subscription where T : class
    {
        private readonly Query<T> query;
        private Action<WireState,T> callback;
        private bool initialized;
        private T current;
        internal override WireRole Role => query.Role;
        internal override WireLink Link => query.Link;

        internal Watcher(Query<T> query, Action<WireState,T> callback) : base("Watch", typeof(T), callback)
        {
            this.query = query;
            this.callback = callback;
        }
        internal override void UpdateBinding()
        {
            if (ReceiverGone || query.Destroyed) { Dispose(); return; }
            var state = query.Resolve(null, out var next);
            if (initialized && State == state && ReferenceEquals(current, next)) return;
            initialized = true;
            State = state;
            current = next;
            Count();
            try { callback(state, next); }
            finally { if (state == WireState.Closed) Dispose(); }
        }
        protected override void Detach() { current = null; callback = null; }
        internal override void CopyInfo(List<WireSubscriptionInfo> destination)
            => destination.Add(new WireSubscriptionInfo(this, current as Object));
    }

    internal sealed class Signals<S,T> : Subscription where S : class, IEvent<T>
    {
        private sealed class Binding
        {
            internal S Source;
            internal Action<T> Handler;
        }
        private readonly Query<S> query;
        private readonly List<Binding> bound = new List<Binding>(1);
        private readonly List<S> many;
        private readonly bool observe;
        private Action<T> callback;
        internal override WireRole Role => query.Role;
        internal override WireLink Link => query.Link;

        internal Signals(Query<S> query, Action<T> callback, bool all, bool observe)
            : base(query.Asset ? "Channel" : all ? "SubscribeAll" : observe ? "Observe" : "Subscribe", typeof(T), callback)
        {
            this.query = query;
            this.callback = callback;
            this.observe = observe;
            if (all) many = new List<S>();
        }

        private bool Matches(S candidate, S single)
        {
            if (many == null) return ReferenceEquals(candidate, single);
            for (int i = 0; i < many.Count; ++i)
                if (ReferenceEquals(many[i], candidate)) return true;
            return false;
        }

        internal override void UpdateBinding()
        {
            if (ReceiverGone || query.Destroyed) { Dispose(); return; }
            State = query.Resolve(many, out var single);
            if (State == WireState.Closed) { Dispose(); return; }
            for (int i = bound.Count - 1; i >= 0; --i)
                if (!Matches(bound[i].Source, single)) Remove(i);
            if (State != WireState.Ready) return;
            if (many == null)
            {
                if (bound.Count == 0) Add(single);
                return;
            }
            for (int i = 0; i < many.Count; ++i)
            {
                bool found = false;
                for (int j = 0; j < bound.Count; ++j)
                    if (ReferenceEquals(bound[j].Source, many[i])) { found = true; break; }
                if (!found) Add(many[i]);
            }
        }

        private void Add(S source)
        {
            var binding = new Binding { Source = source };
            binding.Handler = value => Deliver(binding, value);
            source.Raised += binding.Handler;
            bound.Add(binding);
            if (observe) Deliver(binding, ((IOutput<T>)source).Read());
        }

        private void Deliver(Binding binding, T value)
        {
            // A multicast delegate may already have captured a detached handler.
            if (Done || binding.Source == null || ReceiverGone) return;
            if (query.Resolve(many, out var single) != WireState.Ready || !Matches(binding.Source, single)) return;
            Count();
            try { callback(value); }
            catch (Exception error) { Debug.LogException(error); }
        }

        private void Remove(int index)
        {
            var binding = bound[index];
            bound.RemoveAt(index);
            var source = binding.Source;
            binding.Source = null;
            source.Raised -= binding.Handler;
        }
        protected override void Detach()
        {
            callback = null;
            for (int i = bound.Count - 1; i >= 0; --i) Remove(i);
            many?.Clear();
        }
        internal override void CopyInfo(List<WireSubscriptionInfo> destination)
        {
            if (bound.Count == 0) destination.Add(new WireSubscriptionInfo(this, null));
            for (int i = 0; i < bound.Count; ++i)
                destination.Add(new WireSubscriptionInfo(this, bound[i].Source as Object));
        }
    }
}
