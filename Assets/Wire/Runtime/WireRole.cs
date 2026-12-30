// Runtime/WireRole.cs (modified)
using UnityEngine;

namespace Wire
{
    // A WireRole names something that other GameObjects can request.
    // Create a Role asset and assign the same asset to a WireExport and WireLink.
    // The asset never holds scene objects, listeners, or runtime registrations.
    //
    // Use serialized references and Unity's GetComponent APIs for local references.
    // Use Wire for references outside the local GameObject or prefab hierarchy.
    // Layers isolate independent instances without requiring separate Role assets.
    //
    // Split-screen example:
    //   Player 1 rig: WireExport.layer = 1, Camera 1 WireLink.layer = 1
    //   Player 2 rig: WireExport.layer = 2, Camera 2 WireLink.layer = 2
    //   AudioManager: WireExport.layer = 0  (global, visible to both cameras)
    // Camera 1 (layer 1) sees: Player 1 (1), Audio (0). NOT Player 2 (2).
    // Camera 2 (layer 2) sees: Player 2 (2), Audio (0). NOT Player 1 (1).
    // A global camera (layer 0) sees all three (and gets Ambiguous for a
    // single-target role if both players publish it).
    [CreateAssetMenu(menuName = "Wire/Role")]
    public sealed class WireRole : ScriptableObject { }
}
