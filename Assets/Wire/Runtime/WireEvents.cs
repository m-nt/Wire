using System;
using System.Collections.Generic;
using UnityEngine;

namespace Wire
{
    public interface IEvent<T> { event Action<T> Raised; }
    public interface IObservableOutput<T> : IOutput<T>, IEvent<T> { }
    [Serializable] public struct WireVoid { }

    // Structural changes refresh synchronously. The pump covers activity changes
    // on arbitrary Unity components which cannot notify the registry themselves.
    public static class WireEvents
    {
        private static readonly List<Subscription> live = new List<Subscription>();
        private static bool refreshing, dirty;
        internal static int Session { get; private set; }

        public static IDisposable Watch<T>(this WireLink link, Action<WireState,T> callback, ulong? id = null) where T : class
            => Start(new Watcher<T>(new Query<T>(link, id), callback));
        public static IDisposable Watch<T>(this Wire<T> view, Action<WireState,T> callback) where T : class
            => Start(new Watcher<T>(new Query<T>(view), callback));
        public static IDisposable Subscribe<T>(this WireLink link, Action<T> callback, ulong? id = null)
            => Start(new Signals<IEvent<T>,T>(new Query<IEvent<T>>(link, id), callback, false, false));
        public static IDisposable Subscribe<T>(this Wire<IEvent<T>> view, Action<T> callback)
            => Start(new Signals<IEvent<T>,T>(new Query<IEvent<T>>(view), callback, false, false));
        public static IDisposable SubscribeAll<T>(this WireLink link, Action<T> callback, ulong? id = null)
            => Start(new Signals<IEvent<T>,T>(new Query<IEvent<T>>(link, id), callback, true, false));
        public static IDisposable SubscribeAll<T>(this Wire<IEvent<T>> view, Action<T> callback)
            => Start(new Signals<IEvent<T>,T>(new Query<IEvent<T>>(view), callback, true, false));
        public static IDisposable Observe<T>(this WireLink link, Action<T> callback, ulong? id = null)
            => Start(new Signals<IObservableOutput<T>,T>(new Query<IObservableOutput<T>>(link, id), callback, false, true));
        public static IDisposable Observe<T>(this Wire<IObservableOutput<T>> view, Action<T> callback)
            => Start(new Signals<IObservableOutput<T>,T>(new Query<IObservableOutput<T>>(view), callback, false, true));
        public static IDisposable Subscribe<T>(this WireEvent<T> channel, Action<T> callback)
            => Start(new Signals<IEvent<T>,T>(new Query<IEvent<T>>(channel), callback, false, false));

        private static IDisposable Start(Subscription item)
        {
            WireEventPump.Ensure();
            live.Add(item);
            if (refreshing) dirty = true;
            else Run(item);
            return item;
        }

        internal static void Reset()
        {
            for (int i = live.Count - 1; i >= 0; --i) live[i].Dispose();
            live.Clear();
            ++Session;
            WireEventPump.ResetInstance();
        }

        internal static void Forget(Subscription item)
        {
            if (!refreshing) live.Remove(item);
        }

        internal static void Refresh()
        {
            if (live.Count == 0) return;
            if (refreshing) { dirty = true; return; }
            Run(null);
        }

        // Never recursively iterate the registry while user callbacks mutate it.
        private static void Run(Subscription first)
        {
            refreshing = true;
            try
            {
                int passes = 0;
                do
                {
                    dirty = false;
                    int end = live.Count;
                    for (int i = first == null ? 0 : end - 1; i < end; ++i)
                    {
                        var item = live[i];
                        if (item.Done) continue;
                        try { item.UpdateBinding(); }
                        catch (Exception error) { Debug.LogException(error); }
                    }
                    first = null;
                    for (int i = live.Count - 1; i >= 0; --i)
                        if (live[i].Done) live.RemoveAt(i);
                    // Bound feedback loops caused by callbacks that change registrations.
                } while (dirty && ++passes < 16);
            }
            finally { refreshing = false; }
        }

        // Editor/debugging snapshots expose no callback or disposal handles.
        public static void CopyDiagnostics(List<WireSubscriptionInfo> destination)
        {
            destination.Clear();
            for (int i = 0; i < live.Count; ++i)
                if (!live[i].Done) live[i].CopyInfo(destination);
        }
    }

    public readonly struct WireSubscriptionInfo
    {
        public readonly string Mode;
        public readonly Type Contract;
        public readonly WireLink Link;
        public readonly WireRole Role;
        public readonly UnityEngine.Object Source, Receiver;
        public readonly WireState State;
        public readonly long Deliveries;
        public readonly int LastFrame;

        internal WireSubscriptionInfo(Subscription item, UnityEngine.Object source)
        {
            Mode = item.Mode;
            Contract = item.Contract;
            Link = item.Link;
            Role = item.Role;
            Source = source;
            Receiver = item.Receiver;
            State = item.State;
            Deliveries = item.Deliveries;
            LastFrame = item.LastFrame;
        }
    }
}
