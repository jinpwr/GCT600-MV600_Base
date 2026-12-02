using UnityEngine;

// The player's body is the avatar they chose: both characters carry QuestBodyIK (and WebcamLegs), and only
// the chosen one is active. The instructor ghost and its matcher follow the active body.
public sealed class PlayerBodySwitch : MonoBehaviour
{
    [Tooltip("0 = male, 1 = female.")]
    public QuestBodyIK[] bodies = new QuestBodyIK[2];
    public InstructorGhost ghost;
    public GhostTestView testView;

    public int Chosen { get; private set; }

    public void Choose(int index)
    {
        Chosen = Mathf.Clamp(index, 0, bodies.Length - 1);
        // Off first, so the body going away restores Meta's avatar and hands before the new one hides them.
        for (int i = 0; i < bodies.Length; i++)
            if (i != Chosen && bodies[i] != null) bodies[i].gameObject.SetActive(false);
        var body = bodies[Chosen];
        if (body == null) return;
        body.gameObject.SetActive(true);
        if (ghost != null)
        {
            ghost.player = body.GetComponent<Animator>();
            ghost.webcamLegs = body.webcamLegs;
        }
        if (testView != null) testView.RefreshPlayer();
    }

    /// <summary>Hide every body (the lobby, in passthrough), or show the chosen one again.</summary>
    public void SetVisible(bool visible)
    {
        for (int i = 0; i < bodies.Length; i++)
            if (bodies[i] != null) bodies[i].gameObject.SetActive(visible && i == Chosen);
    }
}
