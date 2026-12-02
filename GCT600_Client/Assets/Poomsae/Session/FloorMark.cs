using TMPro;
using UnityEngine;

// A glowing ring on the floor where a visitor stands (slot A or B). It pulses until the visitor's head is
// above it, then turns solid green.
public sealed class FloorMark : MonoBehaviour
{
    public TaekwonQuestSlot.Slot slot;
    public float radius = 0.35f;
    public Material material; // Poomsae/Overlay, additive
    public Color idle = new Color(0.3f, 0.6f, 1f, 0.8f);
    public Color occupied = new Color(0.3f, 1f, 0.5f, 0.9f);
    public Color other = new Color(1f, 1f, 1f, 0.25f);
    public TMP_Text label;

    /// <summary>True when this is the headset's own slot (set by the session).</summary>
    public bool Mine { get; set; } = true;
    public bool Occupied { get; private set; }

    private Renderer ring;
    private MaterialPropertyBlock block;

    private void Awake()
    {
        var go = new GameObject("Ring");
        go.transform.SetParent(transform, false);
        go.transform.localPosition = new Vector3(0f, 0.005f, 0f);
        go.AddComponent<MeshFilter>().sharedMesh = RingMesh(radius - 0.04f, radius, 64);
        ring = go.AddComponent<MeshRenderer>();
        ring.sharedMaterial = material;
        ring.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        block = new MaterialPropertyBlock();
        if (label != null) label.text = slot.ToString();
    }

    /// <summary>Update with the eye position; returns whether the visitor stands on the mark.</summary>
    public bool Track(Vector3 eye)
    {
        Vector3 d = eye - transform.position;
        d.y = 0f;
        Occupied = d.magnitude < radius;
        Color c = !Mine ? other : Occupied ? occupied : idle * new Color(1, 1, 1, 0.55f + 0.45f * Mathf.Sin(Time.time * 4f));
        ring.GetPropertyBlock(block);
        block.SetColor("_BaseColor", c);
        ring.SetPropertyBlock(block);
        return Occupied;
    }

    public static Mesh RingMesh(float inner, float outer, int segments)
    {
        var v = new Vector3[segments * 2];
        var tri = new int[segments * 6];
        for (int i = 0; i < segments; i++)
        {
            float a = i * Mathf.PI * 2f / segments;
            var dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
            v[i * 2] = dir * inner;
            v[i * 2 + 1] = dir * outer;
            int n = (i + 1) % segments;
            int k = i * 6;
            tri[k] = i * 2; tri[k + 1] = n * 2; tri[k + 2] = i * 2 + 1;
            tri[k + 3] = i * 2 + 1; tri[k + 4] = n * 2; tri[k + 5] = n * 2 + 1;
        }
        var m = new Mesh { name = "FloorRing", vertices = v, triangles = tri };
        m.RecalculateBounds();
        return m;
    }
}
