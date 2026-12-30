using System;
using UnityEngine;

namespace Wire
{
    public abstract class WireEventBase : ScriptableObject
    {
        public abstract Type Payload { get; }
        public abstract int RaiseCount { get; }
        public abstract int LastRaisedFrame { get; }
        public abstract void RaiseTest();
    }

    // Channels are deliberately independent of scopes, roles and layers.
    public abstract class WireEvent<T> : WireEventBase, IEvent<T>
    {
        [SerializeField] private T testValue = default;
        [NonSerialized] private int session = -1;
        [NonSerialized] private Action<T> handlers;
        [NonSerialized] private int count, frame;
        public override Type Payload => typeof(T);
        public override int RaiseCount => session == WireEvents.Session ? count : 0;
        public override int LastRaisedFrame => session == WireEvents.Session ? frame : -1;

        private void CheckSession()
        {
            if (session == WireEvents.Session) return;
            session = WireEvents.Session;
            handlers = null;
            count = 0;
            frame = -1;
        }
        public event Action<T> Raised
        {
            add { CheckSession(); handlers += value; }
            remove { CheckSession(); handlers -= value; }
        }
        public void Raise(T value)
        {
            CheckSession();
            ++count;
            frame = Time.frameCount;
            handlers?.Invoke(value);
        }
        public override void RaiseTest()
        {
            if (Application.isPlaying) Raise(testValue);
        }
    }
}
