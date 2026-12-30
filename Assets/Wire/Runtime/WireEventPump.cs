using UnityEngine;

namespace Wire
{
    [DefaultExecutionOrder(-10000)]
    internal sealed class WireEventPump : MonoBehaviour
    {
        private static WireEventPump instance;
        internal static void ResetInstance() => instance = null;
        internal static void Ensure()
        {
            if (instance != null || !Application.isPlaying) return;
            var owner = new GameObject("Wire event validation") { hideFlags = HideFlags.HideAndDontSave };
            DontDestroyOnLoad(owner);
            instance = owner.AddComponent<WireEventPump>();
        }
        private void Update() => WireEvents.Refresh();
    }
}
