using System.Collections.Generic;
using UnityEngine;

// For a character whose head and body are one mesh: at start, moves the head's triangles (those skinned
// to the Head bone or anything under it: eyes, jaw, hair) into their own renderer and lists it in
// QuestBodyIK.hideInFirstPerson, so in the headset the head casts its shadow but does not block the view,
// as the boy's separate "head" mesh does. Both renderers share the same vertices, so no seam opens at the
// neck in other views. The mesh must be imported with Read/Write enabled.
[DefaultExecutionOrder(-100)] // before QuestBodyIK applies the first-person hiding
[RequireComponent(typeof(Animator))]
public sealed class FirstPersonHeadSplit : MonoBehaviour
{
    [Tooltip("A triangle goes to the head when at least two of its corners are this much skinned to the head.")]
    [Range(0.1f, 1f)] public float headWeight = 0.5f;

    public SkinnedMeshRenderer HeadRenderer { get; private set; }

    private void Awake()
    {
        var animator = GetComponent<Animator>();
        Transform head = animator.GetBoneTransform(HumanBodyBones.Head);
        if (head == null) return;
        var headBones = new HashSet<Transform>(head.GetComponentsInChildren<Transform>(true));

        var ik = GetComponent<QuestBodyIK>();
        foreach (var smr in GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            if (smr == HeadRenderer || smr.sharedMesh == null) continue;
            var split = Split(smr, headBones);
            if (split == null) continue;
            HeadRenderer = split;
            if (ik != null)
            {
                var list = new List<Renderer>(ik.hideInFirstPerson ?? new Renderer[0]) { split };
                ik.hideInFirstPerson = list.ToArray();
            }
            break; // one body mesh
        }
    }

    private SkinnedMeshRenderer Split(SkinnedMeshRenderer smr, HashSet<Transform> headBones)
    {
        Mesh src = smr.sharedMesh;
        if (!src.isReadable)
        {
            Debug.LogWarning($"[FirstPersonHeadSplit] {src.name} is not readable; enable Read/Write in its import settings.");
            return null;
        }
        Transform[] bones = smr.bones;
        var isHead = new bool[bones.Length];
        for (int i = 0; i < bones.Length; i++) isHead[i] = bones[i] != null && headBones.Contains(bones[i]);

        // How much of each vertex follows the head.
        var perVertex = src.GetBonesPerVertex();
        var weights = src.GetAllBoneWeights();
        var headShare = new float[src.vertexCount];
        int w = 0;
        for (int v = 0; v < src.vertexCount; v++)
        {
            int n = perVertex.Length > v ? perVertex[v] : 0;
            for (int k = 0; k < n; k++, w++)
            {
                var bw = weights[w];
                if (bw.boneIndex < isHead.Length && isHead[bw.boneIndex]) headShare[v] += bw.weight;
            }
        }

        Mesh bodyMesh = Instantiate(src), headMesh = Instantiate(src);
        bodyMesh.name = src.name + " (body)";
        headMesh.name = src.name + " (head)";
        int headTriangles = 0;
        for (int s = 0; s < src.subMeshCount; s++)
        {
            int[] tris = src.GetTriangles(s);
            var body = new List<int>(tris.Length);
            var headTris = new List<int>();
            for (int t = 0; t < tris.Length; t += 3)
            {
                int votes = (headShare[tris[t]] >= headWeight ? 1 : 0) + (headShare[tris[t + 1]] >= headWeight ? 1 : 0) + (headShare[tris[t + 2]] >= headWeight ? 1 : 0);
                var into = votes >= 2 ? headTris : body;
                into.Add(tris[t]); into.Add(tris[t + 1]); into.Add(tris[t + 2]);
            }
            bodyMesh.SetTriangles(body, s);
            headMesh.SetTriangles(headTris, s);
            headTriangles += headTris.Count / 3;
        }
        if (headTriangles == 0)
        {
            Destroy(bodyMesh);
            Destroy(headMesh);
            return null;
        }

        var go = new GameObject("head (first-person split)");
        go.transform.SetParent(smr.transform.parent, false);
        go.transform.localPosition = smr.transform.localPosition;
        go.transform.localRotation = smr.transform.localRotation;
        go.transform.localScale = smr.transform.localScale;
        go.layer = smr.gameObject.layer;
        var headRenderer = go.AddComponent<SkinnedMeshRenderer>();
        headRenderer.sharedMesh = headMesh;
        headRenderer.bones = bones;
        headRenderer.rootBone = smr.rootBone;
        headRenderer.sharedMaterials = smr.sharedMaterials;
        headRenderer.localBounds = smr.localBounds;
        headRenderer.updateWhenOffscreen = smr.updateWhenOffscreen;
        headRenderer.quality = smr.quality;
        headRenderer.shadowCastingMode = smr.shadowCastingMode;
        smr.sharedMesh = bodyMesh;
        Debug.Log($"[FirstPersonHeadSplit] {name}: {headTriangles} head triangles moved to their own renderer.");
        return headRenderer;
    }
}
