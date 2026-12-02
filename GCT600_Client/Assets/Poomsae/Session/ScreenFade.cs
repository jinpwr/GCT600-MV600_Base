using System.Collections;
using UnityEngine;

// A quad just in front of the eyes, drawn over everything: fades to black between the room and the dojang,
// and flashes white with a shutter sound when a shot is taken. Put it on the eye camera.
public sealed class ScreenFade : MonoBehaviour
{
    public Material material; // Poomsae/Overlay with ZTest Always
    public float distance = 0.12f;

    private Renderer quad;
    private MaterialPropertyBlock block;
    private Color color = new Color(0, 0, 0, 0);
    private AudioSource audioSource;
    private AudioClip shutter;

    private void Awake()
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
        go.name = "ScreenFadeQuad";
        Destroy(go.GetComponent<Collider>());
        go.transform.SetParent(transform, false);
        var cam = GetComponent<Camera>();
        float d = cam != null ? Mathf.Max(distance, cam.nearClipPlane * 2f) : distance;
        go.transform.localPosition = new Vector3(0f, 0f, d);
        go.transform.localScale = Vector3.one * d * 8f; // ~150 degrees wide at any distance
        quad = go.GetComponent<Renderer>();
        quad.sharedMaterial = material;
        quad.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        block = new MaterialPropertyBlock();
        Apply();

        audioSource = gameObject.AddComponent<AudioSource>();
        audioSource.playOnAwake = false;
        audioSource.spatialBlend = 0f;
        shutter = MakeShutterClip();
    }

    public float Alpha => color.a;

    public IEnumerator FadeTo(Color target, float seconds)
    {
        Color from = color;
        for (float t = 0f; t < seconds; t += Time.deltaTime)
        {
            color = Color.Lerp(from, target, t / seconds);
            Apply();
            yield return null;
        }
        color = target;
        Apply();
    }

    public IEnumerator FadeOut(float seconds = 0.5f) => FadeTo(Color.black, seconds);
    public IEnumerator FadeIn(float seconds = 0.5f) => FadeTo(new Color(0, 0, 0, 0), seconds);

    /// <summary>White flash and shutter sound.</summary>
    public void Flash()
    {
        StopAllCoroutines();
        audioSource.PlayOneShot(shutter);
        StartCoroutine(FlashRoutine());
    }

    private IEnumerator FlashRoutine()
    {
        color = new Color(1f, 1f, 1f, 0.85f);
        Apply();
        yield return FadeTo(new Color(1f, 1f, 1f, 0f), 0.35f);
    }

    private void Apply()
    {
        quad.enabled = color.a > 0.001f;
        quad.GetPropertyBlock(block);
        block.SetColor("_BaseColor", color);
        quad.SetPropertyBlock(block);
    }

    // Two short clicks of filtered noise, like a camera shutter.
    private static AudioClip MakeShutterClip()
    {
        const int rate = 44100;
        int n = (int)(rate * 0.16f);
        var data = new float[n];
        var rng = new System.Random(7);
        float lp = 0f;
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)rate;
            float env = Mathf.Exp(-t * 90f) + 0.7f * (t > 0.07f ? Mathf.Exp(-(t - 0.07f) * 120f) : 0f);
            float noise = (float)rng.NextDouble() * 2f - 1f;
            lp += (noise - lp) * 0.35f;
            data[i] = lp * env * 0.9f;
        }
        var clip = AudioClip.Create("Shutter", n, 1, rate, false);
        clip.SetData(data, 0);
        return clip;
    }
}
