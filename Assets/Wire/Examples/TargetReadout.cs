using UnityEngine;

namespace Wire.Examples
{
    // Example binder + tiny display. No hard-coded object name or global player.
    public sealed class TargetReadout : MonoBehaviour, IWireMember
    {
        [SerializeField] private WireRole targetRole;
        private Wire<Transform> target;
        private string text = "Waiting for scope";
        private WireState last;

        public void Bind(WireScope scope)
        {
            target = null;
            text = "Waiting for scope";
            last = WireState.Missing;
            if (scope == null) return;
            if (targetRole == null) { Debug.LogError("Assign a target role.", this); return; }
            target = scope.Select<Transform>(targetRole);
        }

        private void LateUpdate()
        {
            if (target == null) return;
            var state = target.Resolve(out var actor);
            if (state == WireState.Ambiguous && state != last)
                Debug.LogError($"More than one Transform for {targetRole.name} in this scope.", this);
            last = state;
            text = state == WireState.Ready ? $"Target: {actor.name}" : $"Target: {state}";
        }

        private void OnGUI() => GUI.Label(new Rect(16, 16, 420, 32), text);
    }
}
