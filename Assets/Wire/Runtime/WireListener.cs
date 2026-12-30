using System;
using UnityEngine;
using UnityEngine.Events;

namespace Wire
{
    public enum WireListenMode { Subscribe, Observe, SubscribeAll, Channel }

    public abstract class WireListenerBase : MonoBehaviour
    {
        [SerializeField] protected WireLink link;
        [SerializeField] protected WireListenMode mode;
        private IDisposable handle;
        private int generation;
        public abstract Type Payload { get; }
        public abstract void TestResponse();
        protected abstract IDisposable Connect();
        protected virtual void Reset() => link = GetComponent<WireLink>();
        protected virtual void OnEnable() => Reconnect();
        protected virtual void OnDisable() => Disconnect();
        private void Disconnect()
        {
            ++generation;
            handle?.Dispose();
            handle = null;
        }
        public void Reconnect()
        {
            Disconnect();
            if (!isActiveAndEnabled || !Application.isPlaying) return;
            int token = generation;
            var next = Connect();
            // An initial snapshot can synchronously disable or reconfigure us.
            if (token != generation || this == null || !isActiveAndEnabled) next?.Dispose();
            else handle = next;
        }
    }

    public abstract class WireReceiver<T> : WireListenerBase
    {
        [SerializeField] private WireEvent<T> channel;
        [SerializeField] private T testValue = default;
        public override Type Payload => typeof(T);
        protected abstract void Receive(T value);
        public override void TestResponse()
        {
            if (Application.isPlaying && isActiveAndEnabled) Receive(testValue);
        }
        protected override IDisposable Connect()
        {
            if (mode == WireListenMode.Channel)
            {
                if (channel != null) return channel.Subscribe(Receive);
                Debug.LogError("[Wire] Assign a matching event channel.", this);
                return null;
            }
            if (link == null)
            {
                Debug.LogError("[Wire] Assign a WireLink or choose Channel mode.", this);
                return null;
            }
            switch (mode)
            {
                case WireListenMode.Observe: return link.Observe<T>(Receive);
                case WireListenMode.SubscribeAll: return link.SubscribeAll<T>(Receive);
                default: return link.Subscribe<T>(Receive);
            }
        }
    }

    public abstract class WireListener<T> : WireReceiver<T>
    {
        [SerializeField] private UnityEvent<T> onReceived = new UnityEvent<T>();
        protected override void Receive(T value) => onReceived.Invoke(value);
    }
}
