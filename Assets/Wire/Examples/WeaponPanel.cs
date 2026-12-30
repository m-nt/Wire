using UnityEngine;

namespace Wire.Examples
{
    public sealed class WeaponPanel : MonoBehaviour
    {
        [SerializeField] private WireLink equipped;
        private string lastAction = "Ready";

        private void OnGUI()
        {
            GUI.Label(new Rect(20, 20, 360, 25), equipped.TryRead(out AmmoState ammo)
                ? $"Loaded: {ammo.Loaded}   Reserve: {ammo.Reserve}" : "No unique weapon");
            if (GUI.Button(new Rect(20, 50, 100, 30), "Fire"))
                lastAction = equipped.TrySend(new Fire(), out Shot shot) ? shot.ToString() : "Not delivered";
            if (GUI.Button(new Rect(130, 50, 100, 30), "Reload"))
                lastAction = equipped.TrySend(new Reload(), out Refill refill) ? refill.ToString() : "Not delivered";
            GUI.Label(new Rect(20, 90, 360, 25), "Last action: " + lastAction);
        }
    }
}
