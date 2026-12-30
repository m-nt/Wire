using UnityEngine;

namespace Wire
{
    public sealed class WireVoidListener : WireReceiver<WireVoid>
    {
        [SerializeField] private UnityEngine.Events.UnityEvent onReceived = new UnityEngine.Events.UnityEvent();
        protected override void Receive(WireVoid value) => onReceived.Invoke();
    }
}
