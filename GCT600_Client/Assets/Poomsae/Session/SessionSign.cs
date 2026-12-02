using TMPro;
using UnityEngine;

// The session's instructions, on the digital wall: a title, a body line and a big centre word (countdowns,
// "찰칵!"). It stays outside the dojang so it also shows in passthrough, where it hangs on the real wall.
public sealed class SessionSign : MonoBehaviour
{
    public TMP_Text title;
    public TMP_Text body;
    public TMP_Text big;
    [Tooltip("Dark panel behind the text.")]
    public Renderer panel;

    private float bigUntil;

    public void Show(string titleText, string bodyText)
    {
        gameObject.SetActive(true);
        if (title != null) title.text = titleText ?? "";
        if (body != null) body.text = bodyText ?? "";
    }

    public void Hide() => gameObject.SetActive(false);

    /// <summary>A big word in the middle of the sign, e.g. a countdown; it clears itself after `seconds`.</summary>
    public void Big(string word, float seconds = 0.8f)
    {
        if (big == null) return;
        big.text = word;
        bigUntil = Time.time + seconds;
    }

    private void Update()
    {
        if (big != null && big.text.Length > 0 && Time.time > bigUntil) big.text = "";
    }
}
