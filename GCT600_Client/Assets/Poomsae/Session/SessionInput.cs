using UnityEngine;
using UnityEngine.InputSystem;

// The booth's one-button input: left, right and confirm, from whatever the visitor or staff has.
//   Clicker (a presentation remote is a keyboard): Page Up / Page Down, arrows, Enter, Space, B or period
//   Controllers: thumbstick left / right, A, X or either trigger
//   Hands: a pinch (index finger and thumb) confirms
//   Keyboard on the PC: arrows, Enter, Space
public static class SessionInput
{
    private static int polledFrame = -1;
    private static bool left, right, confirm;
    private static OVRHand[] hands;
    private static bool[] wasPinching = new bool[0];

    public static bool Left { get { Poll(); return left; } }
    public static bool Right { get { Poll(); return right; } }
    public static bool Confirm { get { Poll(); return confirm; } }

    private static void Poll()
    {
        if (polledFrame == Time.frameCount) return;
        polledFrame = Time.frameCount;
        left = right = confirm = false;

        var kb = Keyboard.current;
        if (kb != null)
        {
            left |= kb.leftArrowKey.wasPressedThisFrame || kb.pageUpKey.wasPressedThisFrame;
            right |= kb.rightArrowKey.wasPressedThisFrame || kb.pageDownKey.wasPressedThisFrame;
            confirm |= kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame
                       || kb.bKey.wasPressedThisFrame || kb.periodKey.wasPressedThisFrame;
        }

        left |= OVRInput.GetDown(OVRInput.Button.PrimaryThumbstickLeft) || OVRInput.GetDown(OVRInput.Button.SecondaryThumbstickLeft);
        right |= OVRInput.GetDown(OVRInput.Button.PrimaryThumbstickRight) || OVRInput.GetDown(OVRInput.Button.SecondaryThumbstickRight);
        confirm |= OVRInput.GetDown(OVRInput.Button.One) || OVRInput.GetDown(OVRInput.Button.Three)
                   || OVRInput.GetDown(OVRInput.Button.PrimaryIndexTrigger) || OVRInput.GetDown(OVRInput.Button.SecondaryIndexTrigger);

        if (hands == null || hands.Length == 0)
        {
            hands = Object.FindObjectsByType<OVRHand>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            wasPinching = new bool[hands.Length];
        }
        for (int i = 0; i < hands.Length; i++)
        {
            var h = hands[i];
            bool pinch = h != null && h.IsTracked && h.GetFingerIsPinching(OVRHand.HandFinger.Index);
            if (pinch && !wasPinching[i]) confirm = true;
            wasPinching[i] = pinch;
        }
    }
}
