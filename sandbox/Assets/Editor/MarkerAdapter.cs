using Bloodnity;
using UnityEditor;

// The game owns the setting and decides which instances may expose it.
[InitializeOnLoad]
static class MarkerAdapter
{
    internal static int Writes { get; private set; }
    static MarkerAdapter()
    {
        LiveAdapters.RegisterFloat<Marker>("marker.spinSpeed", "degrees/second", 0, 360,
            owner => owner.name=="Marker" && owner.gameObject.scene.path=="Assets/Sandbox.unity",
            owner => owner.SpinSpeed,
            (owner,value) => { owner.SetSpinSpeed(value); Writes++; });
    }
}
