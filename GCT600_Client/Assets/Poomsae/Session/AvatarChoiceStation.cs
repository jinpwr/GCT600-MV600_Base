using TMPro;
using UnityEngine;

// The avatar choice: the male and female taekwondo figures on two pedestals in front of the visitor.
// The one the visitor looks at (or picks with left / right) is highlighted: its ring glows, it turns to face
// them and shows a strike. Confirm chooses it.
public sealed class AvatarChoiceStation : MonoBehaviour
{
    [Tooltip("0 = male, 1 = female; same order as PlayerBodySwitch.bodies.")]
    public PosedFigure[] figures = new PosedFigure[2];
    public Renderer[] rings = new Renderer[2];
    public TMP_Text[] labels = new TMP_Text[2];
    public Transform eye;
    [Tooltip("Looking within this angle of a figure highlights it, in degrees.")]
    public float gazeAngle = 14f;
    public float turnSpeed = 30f;
    public Color ringIdle = new Color(1f, 1f, 1f, 0.25f);
    public Color ringOn = new Color(0.35f, 0.65f, 1f, 1f);

    public int Highlighted { get; private set; }
    public bool Confirmed { get; private set; }

    private MaterialPropertyBlock block;
    private float gazeHold;
    private int gazeCandidate = -1;

    public void Begin()
    {
        gameObject.SetActive(true);
        Confirmed = false;
        Highlighted = 0;
        block ??= new MaterialPropertyBlock();
        for (int i = 0; i < figures.Length; i++)
        {
            var f = figures[i];
            if (f == null) continue;
            f.transform.localRotation = Quaternion.identity;
            // Name above the figure's head, facing the same way as the wall text.
            if (i < labels.Length && labels[i] != null)
            {
                Transform stand = f.transform.parent != null ? f.transform.parent : f.transform;
                labels[i].transform.SetPositionAndRotation(stand.position + Vector3.up * labelHeight, Quaternion.LookRotation(-stand.forward));
            }
        }
    }

    [Tooltip("Height of the name labels above the top of the pedestals, in metres.")]
    public float labelHeight = 1.2f;

    public void End() => gameObject.SetActive(false);

    public void ConfirmHighlighted() => Confirmed = true;

    private void Update()
    {
        if (Confirmed) { Refresh(); return; }
        if (SessionInput.Left) Highlighted = 0;
        if (SessionInput.Right) Highlighted = 1;

        // Gaze: a figure the visitor keeps looking at for a moment becomes the highlighted one.
        if (eye != null)
        {
            int looked = -1;
            float best = gazeAngle;
            for (int i = 0; i < figures.Length; i++)
            {
                if (figures[i] == null) continue;
                Vector3 target = figures[i].transform.position + Vector3.up * 0.55f;
                float a = Vector3.Angle(eye.forward, target - eye.position);
                if (a < best) { best = a; looked = i; }
            }
            if (looked >= 0 && looked == gazeCandidate) gazeHold += Time.deltaTime;
            else { gazeCandidate = looked; gazeHold = 0f; }
            if (looked >= 0 && gazeHold > 0.35f) Highlighted = looked;
        }

        if (SessionInput.Confirm) Confirmed = true;
        Refresh();
    }

    private void Refresh()
    {
        block ??= new MaterialPropertyBlock();
        for (int i = 0; i < figures.Length; i++)
        {
            bool on = i == Highlighted;
            var f = figures[i];
            if (f != null)
            {
                f.active = on;
                // The highlighted figure turns to face the visitor; the other turns back to the front.
                Quaternion goal = Quaternion.identity;
                if (on && eye != null)
                {
                    Vector3 d = Vector3.ProjectOnPlane(eye.position - f.transform.position, Vector3.up);
                    if (d.sqrMagnitude > 1e-4f) goal = Quaternion.Inverse(f.transform.parent.rotation) * Quaternion.LookRotation(d);
                }
                f.transform.localRotation = Quaternion.RotateTowards(f.transform.localRotation, goal, turnSpeed * 4f * Time.deltaTime);
            }
            if (i < rings.Length && rings[i] != null)
            {
                Color c = on ? ringOn * new Color(1, 1, 1, Confirmed ? 1f : 0.7f + 0.3f * Mathf.Sin(Time.time * 5f)) : ringIdle;
                rings[i].GetPropertyBlock(block);
                block.SetColor("_BaseColor", c);
                rings[i].SetPropertyBlock(block);
            }
            if (i < labels.Length && labels[i] != null)
                labels[i].color = on ? Color.white : new Color(1f, 1f, 1f, 0.5f);
        }
    }
}
