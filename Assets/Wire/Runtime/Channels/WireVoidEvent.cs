using UnityEngine;

namespace Wire
{
    [CreateAssetMenu(menuName = "Wire/Events/Void")]
    public sealed class WireVoidEvent : WireEvent<WireVoid> { public void Raise() => Raise(default); }
}
