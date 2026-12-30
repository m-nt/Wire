using System.Collections.Generic;
using UnityEngine;

namespace Wire.Examples
{
    // Export one Transform per enemy, not every collider. The list is reused.
    public sealed class EnemyCount : MonoBehaviour
    {
        [SerializeField] private WireLink enemies;
        private readonly List<Transform> results = new List<Transform>();
        public int Count { get; private set; }

        private void LateUpdate() => Count = enemies == null ? 0 : enemies.CopyTo(results);

        private void OnGUI() => GUI.Label(new Rect(16, 56, 420, 32), $"Active enemies: {Count}");
    }
}
