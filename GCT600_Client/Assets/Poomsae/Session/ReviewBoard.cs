using System.IO;
using TMPro;
using UnityEngine;

// Pick your shots: for each shot, two renderings side by side (the study's blind A/B choice). The visitor
// picks left or right; the choice is written to ab_choices.csv in the app's data folder.
// Until the wall PC sends the real renderings (SetImages), both sides show the shot's pose card.
public sealed class ReviewBoard : MonoBehaviour
{
    public Renderer leftImage, rightImage;
    public Renderer leftFrame, rightFrame;
    public TMP_Text leftLabel, rightLabel;
    public Transform eye;
    public float gazeAngle = 12f;
    public Color frameIdle = new Color(1f, 1f, 1f, 0.25f);
    public Color frameOn = new Color(0.35f, 0.65f, 1f, 1f);

    public int Highlighted { get; private set; } = -1;
    public bool Confirmed { get; private set; }

    private MaterialPropertyBlock block;

    public void Begin(Texture left, Texture right)
    {
        gameObject.SetActive(true);
        block ??= new MaterialPropertyBlock();
        SetTexture(leftImage, left);
        SetTexture(rightImage, right);
        Highlighted = -1;
        Confirmed = false;
    }

    public void End() => gameObject.SetActive(false);

    private void SetTexture(Renderer r, Texture t)
    {
        if (r == null) return;
        r.GetPropertyBlock(block);
        if (t != null) { block.SetTexture("_BaseMap", t); block.SetTexture("_MainTex", t); }
        r.SetPropertyBlock(block);
    }

    private void Update()
    {
        if (Confirmed) return;
        if (SessionInput.Left) Highlighted = 0;
        if (SessionInput.Right) Highlighted = 1;
        if (eye != null)
        {
            float a0 = leftImage != null ? Vector3.Angle(eye.forward, leftImage.transform.position - eye.position) : 999f;
            float a1 = rightImage != null ? Vector3.Angle(eye.forward, rightImage.transform.position - eye.position) : 999f;
            if (Mathf.Min(a0, a1) < gazeAngle) Highlighted = a0 < a1 ? 0 : 1;
        }
        if (SessionInput.Confirm && Highlighted >= 0) Confirmed = true;

        block ??= new MaterialPropertyBlock();
        Tint(leftFrame, Highlighted == 0);
        Tint(rightFrame, Highlighted == 1);
    }

    private void Tint(Renderer r, bool on)
    {
        if (r == null) return;
        r.GetPropertyBlock(block);
        block.SetColor("_BaseColor", on ? frameOn : frameIdle);
        r.SetPropertyBlock(block);
    }

    /// <summary>Append one choice: time, slot, shot (1-4), side ("left", "right" or "none"), and which
    /// rendering was on that side (as sent by the wall PC; empty until then).</summary>
    public static void Log(string slot, int shot, string side, string which)
    {
        try
        {
            string path = Path.Combine(Application.persistentDataPath, "ab_choices.csv");
            bool header = !File.Exists(path);
            using var w = new StreamWriter(path, true);
            if (header) w.WriteLine("time,slot,shot,side,rendering");
            w.WriteLine($"{System.DateTime.Now:yyyy-MM-dd HH:mm:ss},{slot},{shot},{side},{which}");
        }
        catch (System.Exception e)
        {
            Debug.LogWarning("[ReviewBoard] Could not write the choice: " + e.Message);
        }
    }
}
