// IWireMember.cs
namespace Wire
{
    // Optional binding contract implemented by WireLink and WireExport.
    // Ordinary Unity projects do not need to call Bind: both components
    // use WireScope.Instance automatically.
    //
    // Bind exists for explicit registry selection and isolated tests.
    // Bind(null) disconnects a member.
    // Bind(WireScope.Instance) restores automatic global binding.
    //
    // Implement this only on wiring adapters, not gameplay models.
    // Use serialized references and Unity's GetComponent APIs for local
    // components. Use Wire for references outside the local hierarchy.
    // Use layers rather than separate registries for gameplay isolation.
    //
    // Split-screen example:
    //   Player 1 rig: WireExport.layer = 1, Camera 1 WireLink.layer = 1
    //   Player 2 rig: WireExport.layer = 2, Camera 2 WireLink.layer = 2
    //   AudioManager: WireExport.layer = 0  (global, visible to both cameras)
    // Camera 1 (layer 1) sees: Player 1 (1), Audio (0). NOT Player 2 (2).
    // Camera 2 (layer 2) sees: Player 2 (2), Audio (0). NOT Player 1 (1).
    // A global camera (layer 0) sees all three (and gets Ambiguous for a
    // single-target role if both players publish it).
    public interface IWireMember
    {
        void Bind(WireScope scope);
    }
}
