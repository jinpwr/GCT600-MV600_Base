using System.IO;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;

// Tools > Poomsae: build the Korean UI font and set up the session UI in the open scene (AvatarQuest).
public static class SessionSetup
{
    const string FontFile = "Assets/Poomsae/Fonts/NotoSansKR-VF.ttf";
    const string SystemFontFile = @"C:\Windows\Fonts\NotoSansKR-VF.ttf";
    const string FontAssetPath = "Assets/Poomsae/Fonts/NotoSansKR-Bold SDF.asset";
    const string SequencePath = "Assets/Poomsae/Taegeuk5/Taegeuk5_FourCut.asset";
    const string OverlayMatPath = "Assets/Poomsae/Materials/SessionOverlay.mat";
    const string GlowMatPath = "Assets/Poomsae/Materials/SessionGlow.mat";
    const string FadeMatPath = "Assets/Poomsae/Materials/SessionFade.mat";
    const string ImageMatPath = "Assets/Poomsae/Materials/PoseCard.mat";
    const string BodyController = "Assets/Avatars/QuestBodyIK.controller";
    const int BoldInstance = 6; // named instance in the variable font: 4 Regular, 5 Medium, 6 Bold

    [MenuItem("Tools/Poomsae/Build Korean UI Font")]
    public static TMP_FontAsset BuildFont()
    {
        // Every character the session can show: SessionText, the pose labels, and printable ASCII.
        string text = File.ReadAllText("Assets/Poomsae/Session/SessionText.cs");
        var seq = AssetDatabase.LoadAssetAtPath<PoomsaeSequence>(SequencePath);
        if (seq != null) text += string.Concat(seq.poses.Select(p => p.label)) + seq.practice.label;
        for (char c = ' '; c <= '~'; c++) text += c;
        string chars = new string(text.Where(c => c >= ' ' && c != '\\').Distinct().OrderBy(c => c).ToArray());

        // The font file is not in the repository (Noto Sans KR, OFL); Windows 11 ships it.
        string fontFile = File.Exists(FontFile) ? Path.GetFullPath(FontFile) : SystemFontFile;
        if (!File.Exists(fontFile))
        {
            EditorUtility.DisplayDialog("Poomsae", $"Noto Sans KR not found. Put NotoSansKR-VF.ttf in {Path.GetDirectoryName(FontFile)}.", "OK");
            return null;
        }
        var font = TMP_FontAsset.CreateFontAsset(fontFile, BoldInstance << 16, 72, 7, GlyphRenderMode.SDFAA, 2048, 2048);
        font.name = "NotoSansKR-Bold SDF";
        font.TryAddCharacters(chars, out string missing);
        if (!string.IsNullOrEmpty(missing)) Debug.LogWarning("[Poomsae] Font lacks: " + missing);
        // Static: the atlas holds every glyph the UI needs, so the device never needs the font file.
        font.atlasPopulationMode = AtlasPopulationMode.Static;

        // Update the existing asset, its atlas texture and its material in place, so texts that use them
        // keep their references.
        var target = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontAssetPath);
        if (target == null)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(FontAssetPath));
            AssetDatabase.CreateAsset(font, FontAssetPath);
            for (int i = 0; i < font.atlasTextures.Length; i++)
            {
                font.atlasTextures[i].name = font.name + " Atlas" + (i > 0 ? " " + i : "");
                AssetDatabase.AddObjectToAsset(font.atlasTextures[i], font);
            }
            font.material.name = font.name + " Material";
            AssetDatabase.AddObjectToAsset(font.material, font);
            target = font;
        }
        else
        {
            var oldTextures = AssetDatabase.LoadAllAssetsAtPath(FontAssetPath).OfType<Texture2D>().ToList();
            var oldMaterial = AssetDatabase.LoadAllAssetsAtPath(FontAssetPath).OfType<Material>().FirstOrDefault();
            var newTextures = font.atlasTextures;
            var newMaterial = font.material;
            EditorUtility.CopySerialized(font, target);
            target.name = font.name;

            var textures = new Texture2D[newTextures.Length];
            for (int i = 0; i < newTextures.Length; i++)
            {
                if (i < oldTextures.Count) { EditorUtility.CopySerialized(newTextures[i], oldTextures[i]); textures[i] = oldTextures[i]; }
                else { textures[i] = newTextures[i]; AssetDatabase.AddObjectToAsset(textures[i], target); }
                textures[i].name = font.name + " Atlas" + (i > 0 ? " " + i : "");
            }
            for (int i = newTextures.Length; i < oldTextures.Count; i++) Object.DestroyImmediate(oldTextures[i], true);

            Material material = oldMaterial;
            if (material == null) { material = newMaterial; AssetDatabase.AddObjectToAsset(material, target); }
            else EditorUtility.CopySerialized(newMaterial, material);
            material.name = font.name + " Material";
            material.SetTexture(ShaderUtilities.ID_MainTex, textures[0]);

            target.atlasTextures = textures;
            target.material = material;
            EditorUtility.SetDirty(material);
        }
        EditorUtility.SetDirty(target);
        AssetDatabase.SaveAssets();
        Debug.Log($"[Poomsae] Font built: {chars.Length} characters.");
        return AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontAssetPath);
    }

    [MenuItem("Tools/Poomsae/Add Session UI To Scene")]
    public static void AddSessionUI()
    {
        var ghost = Object.FindFirstObjectByType<InstructorGhost>();
        if (ghost == null) { EditorUtility.DisplayDialog("Poomsae", "Add the instructor ghost first (Tools > Poomsae).", "OK"); return; }
        var existing = GameObject.Find("Session");
        if (existing != null) Undo.DestroyObjectImmediate(existing);

        var font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontAssetPath) ?? BuildFont();
        var overlay = Mat(OverlayMatPath, "Poomsae/Overlay", m => { m.SetFloat("_ZTest", 4); m.SetFloat("_DstBlend", 10); m.SetColor("_BaseColor", new Color(0.05f, 0.07f, 0.12f, 0.78f)); m.renderQueue = 2990; }); // panels draw before the text on them
        var glow = Mat(GlowMatPath, "Poomsae/Overlay", m => { m.SetFloat("_ZTest", 4); m.SetFloat("_DstBlend", 1); });
        var fadeMat = Mat(FadeMatPath, "Poomsae/Overlay", m => { m.SetFloat("_ZTest", 8); m.SetFloat("_DstBlend", 10); m.renderQueue = 4000; });
        var imageMat = AssetDatabase.LoadAssetAtPath<Material>(ImageMatPath);

        var eye = GameObject.Find("CenterEyeAnchor").transform;
        var wall = GameObject.Find("Wall1").transform;
        var boy = GameObject.Find("TaekwondoBoy").GetComponent<QuestBodyIK>();
        var girlGo = FindIncludingInactive("TaekwondoGirl");
        var player = boy.transform;
        Vector3 toWall = Vector3.ProjectOnPlane(wall.position - player.position, Vector3.up).normalized; // the way visitors face
        Quaternion facing = Quaternion.LookRotation(toWall);
        Vector3 wallFront = wall.position - toWall * 0.03f;                // just in front of the wall surface
        Vector3 Wall(float x, float y) => new Vector3(wallFront.x, 0f, wallFront.z) + facing * new Vector3(x, y, 0f);

        var root = new GameObject("Session");
        Undo.RegisterCreatedObjectUndo(root, "Add session UI");

        // Sign on the wall (upper left; the pose card is on the right).
        var sign = new GameObject("SessionSign").AddComponent<SessionSign>();
        sign.transform.SetParent(root.transform, false);
        sign.transform.SetPositionAndRotation(Wall(-0.45f, 1.85f), facing);
        sign.panel = Quad("Panel", sign.transform, new Vector3(0f, 0f, 0.005f), new Vector2(2.5f, 0.62f), overlay);
        sign.title = Text("Title", sign.transform, font, new Vector3(0f, 0.15f, 0f), new Vector2(2.4f, 0.2f), 1.25f, Color.white);
        sign.body = Text("Body", sign.transform, font, new Vector3(0f, -0.1f, 0f), new Vector2(2.4f, 0.34f), 0.62f, new Color(0.86f, 0.9f, 1f));
        sign.big = Text("Big", sign.transform, font, new Vector3(0f, -0.62f, 0f), new Vector2(2.4f, 0.5f), 3.6f, new Color(1f, 0.92f, 0.4f));
        sign.big.text = "";

        // Floor marks A and B, either side of where the visitor stands.
        var marks = new FloorMark[2];
        for (int i = 0; i < 2; i++)
        {
            var m = new GameObject("FloorMark " + (i == 0 ? "A" : "B")).AddComponent<FloorMark>();
            m.transform.SetParent(root.transform, false);
            m.transform.position = new Vector3(player.position.x, 0f, player.position.z) + facing * new Vector3(i == 0 ? -0.45f : 0.45f, 0f, 0f);
            m.slot = i == 0 ? TaekwonQuestSlot.Slot.A : TaekwonQuestSlot.Slot.B;
            m.material = glow;
            m.label = Text("Label", m.transform, font, new Vector3(0f, 0.01f, 0f), new Vector2(0.4f, 0.4f), 2.2f, new Color(1f, 1f, 1f, 0.8f));
            m.label.transform.localRotation = Quaternion.Euler(90f, 0f, 0f) * Quaternion.identity;
            m.label.transform.rotation = Quaternion.LookRotation(Vector3.down, toWall);
            marks[i] = m;
        }

        // Avatar choice: two small figures on pedestals between the visitor and the wall.
        var chooser = new GameObject("AvatarChoice").AddComponent<AvatarChoiceStation>();
        chooser.transform.SetParent(root.transform, false);
        chooser.eye = eye;
        var seq = ghost.sequence;
        var models = new[] { boy.gameObject, girlGo };
        string[] names = { SessionText.Male, SessionText.Female };
        Vector3 standCentre = Vector3.Lerp(new Vector3(player.position.x, 0f, player.position.z), new Vector3(wallFront.x, 0f, wallFront.z), 0.72f);
        for (int i = 0; i < 2; i++)
        {
            Vector3 p = standCentre + facing * new Vector3(i == 0 ? -0.5f : 0.5f, 0f, 0f);
            var pedestal = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            pedestal.name = "Pedestal " + (i == 0 ? "Male" : "Female");
            Object.DestroyImmediate(pedestal.GetComponent<Collider>());
            pedestal.transform.SetParent(chooser.transform, false);
            pedestal.transform.position = p + Vector3.up * 0.2f;
            pedestal.transform.localScale = new Vector3(0.36f, 0.2f, 0.36f);

            var stand = new GameObject("Figure " + (i == 0 ? "Male" : "Female")).transform;
            stand.SetParent(chooser.transform, false);
            stand.SetPositionAndRotation(p + Vector3.up * 0.4f, Quaternion.LookRotation(-toWall)); // facing the visitor
            var source = PrefabUtility.GetCorrespondingObjectFromOriginalSource(models[i]) ?? models[i];
            var fig = (GameObject)PrefabUtility.InstantiatePrefab(source);
            fig.transform.SetParent(stand, false);
            fig.transform.localScale = Vector3.one * 0.62f;
            foreach (var c in fig.GetComponents<MonoBehaviour>()) Object.DestroyImmediate(c);
            var anim = fig.GetComponent<Animator>();
            anim.runtimeAnimatorController = null;
            var posed = fig.AddComponent<PosedFigure>();
            posed.clip = seq.clip;
            posed.restTime = seq.readyTime;
            posed.activeRange = new Vector2(seq.poses[0].time - 1.1f, seq.poses[0].time + 0.3f);
            chooser.figures[i] = posed;

            var ring = new GameObject("Ring");
            ring.transform.SetParent(chooser.transform, false);
            ring.transform.position = p + Vector3.up * 0.405f;
            ring.AddComponent<MeshFilter>().sharedMesh = FloorMark.RingMesh(0.2f, 0.24f, 64);
            var rr = ring.AddComponent<MeshRenderer>();
            rr.sharedMaterial = glow;
            chooser.rings[i] = rr;

            var label = Text("Label", chooser.transform, font, Vector3.zero, new Vector2(0.8f, 0.15f), 0.9f, Color.white);
            label.transform.SetPositionAndRotation(p + Vector3.up * 1.5f, facing);
            label.text = names[i];
            chooser.labels[i] = label;
        }
        chooser.gameObject.SetActive(false);

        // Pick your shots: two images side by side on the wall.
        var review = new GameObject("ReviewBoard").AddComponent<ReviewBoard>();
        review.transform.SetParent(root.transform, false);
        review.transform.SetPositionAndRotation(Wall(-0.45f, 1.0f), facing);
        review.eye = eye;
        review.leftFrame = Quad("Left Frame", review.transform, new Vector3(-0.47f, 0f, 0.004f), new Vector2(0.84f, 0.84f), glow);
        review.rightFrame = Quad("Right Frame", review.transform, new Vector3(0.47f, 0f, 0.004f), new Vector2(0.84f, 0.84f), glow);
        review.leftImage = Quad("Left Image", review.transform, new Vector3(-0.47f, 0f, 0f), new Vector2(0.76f, 0.76f), imageMat);
        review.rightImage = Quad("Right Image", review.transform, new Vector3(0.47f, 0f, 0f), new Vector2(0.76f, 0.76f), imageMat);
        review.gameObject.SetActive(false);

        // Fade and flash on the eye camera.
        var fade = eye.GetComponent<ScreenFade>() ?? Undo.AddComponent<ScreenFade>(eye.gameObject);
        fade.material = fadeMat;

        // Passthrough switch: the dojang and the walls are the virtual world.
        var world = root.AddComponent<PassthroughSwitch>();
        world.virtualWorld = new[] { GameObject.Find("DojangRoom"), GameObject.Find("Space") }.Where(g => g != null).ToArray();
        world.passthrough = Object.FindFirstObjectByType<OVRPassthroughLayer>(FindObjectsInactive.Include);

        // The girl becomes a full player body too.
        SetUpBody(girlGo, boy, player.position);
        var bodies = root.AddComponent<PlayerBodySwitch>();
        bodies.bodies = new[] { boy, girlGo.GetComponent<QuestBodyIK>() };
        bodies.ghost = ghost;
        bodies.testView = Object.FindFirstObjectByType<GhostTestView>();

        var flow = root.AddComponent<SessionFlow>();
        flow.ghost = ghost;
        flow.card = Object.FindFirstObjectByType<PoseCardDisplay>(FindObjectsInactive.Include);
        flow.sign = sign;
        flow.fade = fade;
        flow.world = world;
        flow.chooser = chooser;
        flow.bodies = bodies;
        flow.review = review;
        flow.marks = marks;
        flow.slot = Object.FindFirstObjectByType<TaekwonQuestSlot>(FindObjectsInactive.Include);
        flow.eye = eye;

        // The session now paces the shots; the stand-alone test guide steps aside.
        var guide = Object.FindFirstObjectByType<PoomsaeGuide>();
        if (guide != null) { Undo.RecordObject(guide, "Disable guide"); guide.enabled = false; }

        EditorSceneManager.MarkSceneDirty(root.scene);
        Selection.activeObject = root;
        Debug.Log("[Poomsae] Session UI added. Press Play: without a headset the steps move on by themselves.");
    }

    // Give the girl the same body rig as the boy: the IK controller, QuestBodyIK and WebcamLegs.
    static void SetUpBody(GameObject girl, QuestBodyIK boy, Vector3 position)
    {
        Undo.RecordObject(girl.transform, "Girl body");
        girl.transform.SetPositionAndRotation(position, boy.transform.rotation);
        var anim = girl.GetComponent<Animator>();
        anim.runtimeAnimatorController = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(BodyController);
        anim.applyRootMotion = false;

        var legs = girl.GetComponent<WebcamLegs>() ?? Undo.AddComponent<WebcamLegs>(girl);
        if (boy.webcamLegs != null) EditorUtility.CopySerialized(boy.webcamLegs, legs);
        var ik = girl.GetComponent<QuestBodyIK>() ?? Undo.AddComponent<QuestBodyIK>(girl);
        EditorUtility.CopySerialized(boy, ik);
        ik.webcamLegs = legs;
        ik.hideInFirstPerson = new Renderer[0]; // her head and body are one mesh: split at start instead
        if (girl.GetComponent<FirstPersonHeadSplit>() == null) Undo.AddComponent<FirstPersonHeadSplit>(girl);
        girl.SetActive(false);
    }

    static GameObject FindIncludingInactive(string name) =>
        Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None).First(t => t.name == name && t.parent == null).gameObject;

    static Material Mat(string path, string shader, System.Action<Material> init)
    {
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            m = new Material(Shader.Find(shader));
            AssetDatabase.CreateAsset(m, path);
        }
        init(m);
        EditorUtility.SetDirty(m);
        return m;
    }

    static Renderer Quad(string name, Transform parent, Vector3 local, Vector2 size, Material mat)
    {
        var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
        q.name = name;
        Object.DestroyImmediate(q.GetComponent<Collider>());
        q.transform.SetParent(parent, false);
        q.transform.localPosition = local;
        q.transform.localScale = new Vector3(size.x, size.y, 1f);
        var r = q.GetComponent<Renderer>();
        r.sharedMaterial = mat;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        return r;
    }

    static TextMeshPro Text(string name, Transform parent, TMP_FontAsset font, Vector3 local, Vector2 size, float fontSize, Color color)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        var t = go.AddComponent<TextMeshPro>();
        t.font = font;
        t.fontSize = fontSize;
        t.color = color;
        t.alignment = TextAlignmentOptions.Center;
        t.textWrappingMode = TextWrappingModes.Normal;
        t.rectTransform.sizeDelta = size;
        t.rectTransform.localPosition = local;
        return t;
    }
}
