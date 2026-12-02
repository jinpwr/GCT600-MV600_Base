using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

// A character standing in a pose from the poomsae clip, or looping a short stretch of it (the avatar choice
// figures: 준비 stance at rest, a strike while highlighted).
[RequireComponent(typeof(Animator))]
public sealed class PosedFigure : MonoBehaviour
{
    public AnimationClip clip;
    public float restTime = 2.17f;
    [Tooltip("Played in a loop while active: from, to (clip seconds).")]
    public Vector2 activeRange = new Vector2(5.6f, 6.9f);
    public bool active;
    public float speed = 0.8f;

    private PlayableGraph graph;
    private AnimationClipPlayable playable;
    private float t;

    private void OnEnable()
    {
        var animator = GetComponent<Animator>();
        animator.applyRootMotion = false;
        graph = PlayableGraph.Create("PosedFigure");
        graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
        var output = AnimationPlayableOutput.Create(graph, "pose", animator);
        playable = AnimationClipPlayable.Create(graph, clip);
        playable.SetApplyFootIK(false);
        output.SetSourcePlayable(playable);
        t = restTime;
    }

    private void OnDisable()
    {
        if (graph.IsValid()) graph.Destroy();
    }

    private void Update()
    {
        if (!graph.IsValid() || clip == null) return;
        if (active)
        {
            if (t < activeRange.x || t > activeRange.y) t = activeRange.x;
            t += Time.deltaTime * speed;
        }
        else t = restTime;
        playable.SetTime(t);
        playable.SetTime(t);
        graph.Evaluate(0f);
    }
}
