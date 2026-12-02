using UnityEngine;

// Switches between the real room (passthrough) and the virtual dojang by hiding the dojang's objects; the
// passthrough layer sits underneath and shows wherever nothing is drawn.
public sealed class PassthroughSwitch : MonoBehaviour
{
    [Tooltip("Everything that belongs to the dojang: the room, the walls, lights that only light it.")]
    public GameObject[] virtualWorld;
    public OVRPassthroughLayer passthrough;

    public bool InPassthrough { get; private set; }

    public void SetPassthrough(bool on)
    {
        InPassthrough = on;
        foreach (var go in virtualWorld)
            if (go != null) go.SetActive(!on);
        if (passthrough != null) passthrough.enabled = true; // always underneath; the dojang covers it
    }
}
