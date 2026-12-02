using System;
using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR;

// The visitor's session in the headset, from putting it on to taking it off (docs/session-flow.html):
//   Welcome (passthrough, stand on your mark) -> Choose avatar -> Enter the dojang -> Practice pose ->
//   Four shots -> Pick your shots -> Take off the headset -> Done (waits for the next visitor)
// Every step has a timeout with a sensible default, so nobody stalls the booth.
// It runs on its own for now. The shutter decision here uses this headset's own match score; the wall PC
// (which sees both visitors) will take that over and drive the steps through RemoteStep/RemoteShutter.
// Staff keys on a keyboard: F1 restart, F2 skip the current step.
public sealed class SessionFlow : MonoBehaviour
{
    public enum Step { Welcome, ChooseAvatar, EnterDojang, Practice, Shots, Review, TakeOff, Done }

    [Header("Parts")]
    public InstructorGhost ghost;
    public PoseCardDisplay card;
    public SessionSign sign;
    public ScreenFade fade;
    public PassthroughSwitch world;
    public AvatarChoiceStation chooser;
    public PlayerBodySwitch bodies;
    public ReviewBoard review;
    public FloorMark[] marks;
    public TaekwonQuestSlot slot;
    public Transform eye;

    [Header("Timing (seconds)")]
    public float markHold = 2f;
    public float chooseTimeout = 20f;
    public float enterSeconds = 4f;
    public float practiceTimeout = 15f;
    public float shotTimeout = 12f;
    public float afterShot = 1.6f;
    public float reviewTimeout = 10f;
    public float takeOffTimeout = 10f;

    [Header("Matching")]
    [Range(0f, 1f)] public float practiceScore = 0.8f;
    [Range(0f, 1f)] public float shutterScore = 0.85f;

    [Header("Editor")]
    [Tooltip("Without a headset, steps that wait for the visitor move on by themselves after a few seconds.")]
    public bool autoplayWithoutHeadset = true;
    public float autoplaySeconds = 4f;

    public Step Current { get; private set; }
    public int Shot { get; private set; }
    public event Action<Step, int> StepChanged;
    public event Action<int> ShotTaken;

    private bool skip;
    private bool remoteShutter;
    private Coroutine run;

    private bool NoHeadset => !XRSettings.isDeviceActive;
    private bool Autoplay => autoplayWithoutHeadset && NoHeadset;
    private string SlotName => slot != null ? slot.ActiveSlot.ToString() : "A";

    private void Start() => Restart();

    public void Restart()
    {
        if (run != null) StopCoroutine(run);
        run = StartCoroutine(Run());
    }

    /// <summary>Skip the current step (staff).</summary>
    public void Skip() => skip = true;

    /// <summary>For the wall PC: fire the shutter for the current shot now.</summary>
    public void RemoteShutter() => remoteShutter = true;

    private void Update()
    {
        var kb = Keyboard.current;
        if (kb == null) return;
        if (kb.f1Key.wasPressedThisFrame) Restart();
        if (kb.f2Key.wasPressedThisFrame) Skip();
    }

    private void Enter(Step step, int shot = 0)
    {
        Current = step;
        Shot = shot;
        skip = false;
        remoteShutter = false;
        Debug.Log($"[Session] {step}{(step == Step.Shots ? " " + (shot + 1) : "")}");
        StepChanged?.Invoke(step, shot);
    }

    private IEnumerator Run()
    {
        while (true)
        {
            yield return Welcome();
            yield return ChooseAvatar();
            yield return EnterDojang();
            yield return Practice();
            int count = ghost != null && ghost.sequence != null ? ghost.sequence.poses.Count : 0;
            for (int i = 0; i < count; i++) yield return TakeShot(i);
            yield return Review(count);
            yield return TakeOff();
            yield return Done();
        }
    }

    // ---- Steps ----

    private IEnumerator Welcome()
    {
        Enter(Step.Welcome);
        world.SetPassthrough(true);
        bodies.SetVisible(false);
        ghost.Hide();
        chooser.End();
        review.End();
        if (card != null) card.gameObject.SetActive(false); // until the first shot
        yield return fade.FadeIn(0.4f);
        sign.Show(SessionText.WelcomeTitle, SessionText.WelcomeBody + "\n<size=60%>" + SessionText.WelcomeEn + "</size>");
        SetMarks(true);
        float held = 0f, t = 0f;
        while (!skip)
        {
            t += Time.deltaTime;
            bool on = TrackMarks();
            held = on ? held + Time.deltaTime : 0f;
            if (held >= markHold || SessionInput.Confirm || (Autoplay && t > autoplaySeconds)) break;
            yield return null;
        }
    }

    private IEnumerator ChooseAvatar()
    {
        Enter(Step.ChooseAvatar);
        SetMarks(false);
        sign.Show(SessionText.ChooseTitle, SessionText.ChooseBody + "\n<size=60%>" + SessionText.ChooseEn + "</size>");
        chooser.Begin();
        yield return null; // the confirm that ended the last step must not choose straight away
        float t = 0f;
        while (!chooser.Confirmed && !skip && t < chooseTimeout && !(Autoplay && t > autoplaySeconds))
        {
            t += Time.deltaTime;
            yield return null;
        }
        chooser.ConfirmHighlighted();
        sign.Big(SessionText.Chosen, 1.2f);
        bodies.Choose(chooser.Highlighted);
        bodies.SetVisible(false);
        yield return new WaitForSeconds(1.2f);
    }

    private IEnumerator EnterDojang()
    {
        Enter(Step.EnterDojang);
        yield return fade.FadeOut(0.6f);
        chooser.End();
        world.SetPassthrough(false);
        bodies.SetVisible(true);
        sign.Show(SessionText.EnterTitle, SessionText.EnterBody);
        yield return fade.FadeIn(0.8f);
        yield return Wait(enterSeconds);
    }

    private IEnumerator Practice()
    {
        Enter(Step.Practice);
        var seq = ghost.sequence;
        sign.Show(SessionText.PracticeTitle + "  <size=70%>" + seq.practice.label + "</size>", SessionText.PracticeBody);
        ghost.ShowPose(seq.practice);
        float t = 0f, held = 0f;
        while (!skip && t < practiceTimeout && !(Autoplay && t > autoplaySeconds + 3f))
        {
            t += Time.deltaTime;
            held = ghost.AtPose && ghost.Score >= practiceScore ? held + Time.deltaTime : 0f;
            if (held > 1f || SessionInput.Confirm) break;
            yield return null;
        }
        sign.Big(SessionText.PracticeDone, 1.5f);
        yield return new WaitForSeconds(1.5f);
    }

    private IEnumerator TakeShot(int i)
    {
        Enter(Step.Shots, i);
        var seq = ghost.sequence;
        var pose = seq.poses[i];
        bool kick = pose.mode == PoomsaeSequence.Mode.Peak;
        sign.Show(string.Format(SessionText.ShotTitle, i + 1, seq.poses.Count) + "   " + pose.label,
                  kick ? SessionText.ShotKickBody : SessionText.ShotHoldBody);
        if (card != null) { card.gameObject.SetActive(true); card.Show(pose, i, seq.poses.Count); }
        ghost.ShowPose(i);

        // Wait until the ghost has shown the pose once.
        float t = 0f;
        while (!ghost.AtPose && !skip && t < shotTimeout) { t += Time.deltaTime; yield return null; }

        bool taken = false;
        if (!kick)
        {
            // Hold: count down, then shoot as soon as the visitor matches (or when time runs out).
            foreach (string word in new[] { SessionText.CountThree, SessionText.CountTwo, SessionText.CountOne })
            {
                sign.Big(word, 0.75f);
                yield return Wait(0.8f);
                t += 0.8f;
            }
            while (!taken && !skip && t < shotTimeout && !(Autoplay && t > autoplaySeconds + 3f))
            {
                t += Time.deltaTime;
                taken = remoteShutter || ghost.Score >= shutterScore;
                if (!taken) yield return null;
            }
        }
        else
        {
            // Kick: "하나, 둘, 차!" on the ghost's rhythm; shoot at a matching peak.
            void OnPeak() => sign.Big(SessionText.Kick, 0.5f);
            ghost.Peak += OnPeak;
            while (!taken && !skip && t < shotTimeout && !(Autoplay && t > autoplaySeconds + 3f))
            {
                t += Time.deltaTime;
                taken = remoteShutter || (ghost.AtPose && ghost.RecentBest >= shutterScore);
                if (!taken) yield return null;
            }
            ghost.Peak -= OnPeak;
        }

        fade.Flash();
        sign.Big(SessionText.Shutter, afterShot);
        if (card != null) card.Matched();
        ShotTaken?.Invoke(i);
        yield return new WaitForSeconds(afterShot);
    }

    private IEnumerator Review(int count)
    {
        Enter(Step.Review);
        ghost.Hide();
        if (card != null) card.gameObject.SetActive(false);
        for (int i = 0; i < count; i++)
        {
            sign.Show(SessionText.ReviewTitle, string.Format(SessionText.ReviewBody, i + 1));
            var poseCard = ghost.sequence.poses[i].card;
            review.Begin(poseCard, poseCard); // until the wall PC sends both renderings
            yield return null;
            float t = 0f;
            while (!review.Confirmed && !skip && t < reviewTimeout && !(Autoplay && t > 1.5f)) { t += Time.deltaTime; yield return null; }
            string side = review.Confirmed ? (review.Highlighted == 0 ? "left" : "right") : "none";
            ReviewBoard.Log(SlotName, i + 1, side, "");
            skip = false;
            yield return new WaitForSeconds(0.4f);
        }
        review.End();
    }

    private IEnumerator TakeOff()
    {
        Enter(Step.TakeOff);
        yield return fade.FadeOut(0.6f);
        bodies.SetVisible(false);
        world.SetPassthrough(true);
        sign.Show(SessionText.TakeOffTitle, SessionText.TakeOffBody);
        yield return fade.FadeIn(0.6f);
        float t = 0f;
        // Until the headset comes off (proximity sensor), or the timeout.
        while (!skip && t < takeOffTimeout && (NoHeadset || OVRPlugin.userPresent) && !(Autoplay && t > 2.5f))
        {
            t += Time.deltaTime;
            yield return null;
        }
    }

    private IEnumerator Done()
    {
        Enter(Step.Done);
        sign.Show(SessionText.DoneTitle, SessionText.DoneBody);
        bodies.Choose(0);
        bodies.SetVisible(false);
        // Wait for the headset to come off and go on again (or staff, or the Editor's autoplay).
        bool wasOff = false;
        float t = 0f;
        while (!skip)
        {
            t += Time.deltaTime;
            if (!NoHeadset && !OVRPlugin.userPresent) wasOff = true;
            if (wasOff && OVRPlugin.userPresent) break;
            if (Autoplay && t > autoplaySeconds) break;
            yield return null;
        }
    }

    // ---- Helpers ----

    private IEnumerator Wait(float seconds)
    {
        for (float t = 0f; t < seconds && !skip; t += Time.deltaTime) yield return null;
    }

    private void SetMarks(bool on)
    {
        if (marks == null) return;
        foreach (var m in marks)
        {
            if (m == null) continue;
            m.gameObject.SetActive(on);
            m.Mine = slot == null || m.slot == slot.ActiveSlot;
        }
    }

    private bool TrackMarks()
    {
        bool mine = false;
        if (marks == null || eye == null) return false;
        foreach (var m in marks)
            if (m != null && m.isActiveAndEnabled && m.Track(eye.position) && m.Mine) mine = true;
        return mine;
    }
}
