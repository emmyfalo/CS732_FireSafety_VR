using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

// Salem, the virtual safety officer. Built from simple shapes at runtime (same low-poly style as the room),
// so there is no model to import and nothing to set up in the Inspector.
//  - Stands next to the "Ask the Instructor" panel, turns to look at the trainee, breathes, blinks.
//  - Waves at the start; points at the alarm (step 2) and at the extinguishers (step 3).
//  - His mouth moves with the voice, and the voice comes from him (3D sound).
//  - When the AI panel shows a new answer, he "talks" too: he is the AI instructor.
//  - During evacuation he waits for the trainee at the assembly point.
public class SafetyOfficer : MonoBehaviour
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Install()
    {
        AddToScene();
        UnityEngine.SceneManagement.SceneManager.sceneLoaded += (scene, mode) => AddToScene();
    }

    static void AddToScene()
    {
        if (FindAnyObjectByType<SafetyOfficer>() == null)
            new GameObject("Salem").AddComponent<SafetyOfficer>();
    }

    public static Transform Head { get; private set; }
    public static bool AutoMoveAiCorner = false;

    Transform body, head, mouth, armL, armR, eyeL, eyeR, nameTag, legL, legR;
    bool walking;
    float walkPhase;
    Transform viewer;
    Vector3 mouthScale;
    float baseYaw;
    float waveUntil;
    float blinkAt;
    Transform pointTarget;
    float pointUntil;
    TrainingStep lastStep = (TrainingStep)(-1);
    TMP_Text aiAnswer;
    AIInstructor ai;
    string lastAnswer;
    bool movedToAssembly;
    readonly float[] samples = new float[256];
    Quaternion headLook = Quaternion.identity;
    float nod;

    void Awake()
    {
        try { Build(); }
        catch (System.Exception e) { Debug.LogWarning("SafetyOfficer: not built: " + e.Message); enabled = false; }
    }

    void Start()
    {
        if (Camera.main != null) viewer = Camera.main.transform;
        waveUntil = Time.time + 4f;
        var panel = GameObject.Find("UI_AIPanel");
        if (panel != null)
        {
            var inst = panel.GetComponentInChildren<AIInstructor>(true);
            if (inst == null) inst = FindAnyObjectByType<AIInstructor>();
            if (inst != null) { aiAnswer = inst.answerText; this.ai = inst; }
            foreach (var t in panel.GetComponentsInChildren<TMP_Text>(true))
                if (t.text.Trim() == "Ask the Instructor") t.text = "Ask Salem";
        }
        if (aiAnswer != null) lastAnswer = aiAnswer.text;
        AddRepeatZone();
    }

    // A pointing zone is a solid collider (the controller ray needs that), so tell physics it must not touch
    // the extinguishers: otherwise a zone placed close to the wall can knock one onto the floor.
    public static void IgnoreExtinguishers(Collider zone)
    {
        if (zone == null) return;
        foreach (var e in FindObjectsByType<Extinguisher>(FindObjectsSortMode.None))
            foreach (var c in e.GetComponentsInChildren<Collider>(true))
                Physics.IgnoreCollision(zone, c, true);
    }

    // Point at Salem and press Grip: he says his last sentence again (for anyone who missed it).
    void AddRepeatZone()
    {
        var zg = new GameObject("Salem_RepeatZone");
        zg.SetActive(false);                       // the interactable must see its collider when it wakes up
        zg.transform.SetParent(transform, false);
        var zone = zg.AddComponent<CapsuleCollider>();
        zone.center = new Vector3(0f, 0.95f, 0f);
        zone.height = 1.9f;
        zone.radius = 0.28f;
        IgnoreExtinguishers(zone);   // his pointing zone must never push an extinguisher off the wall
        var it = zg.AddComponent<XRSimpleInteractable>();
        it.colliders.Clear();
        it.colliders.Add(zone);
        it.selectEntered.AddListener(args =>
        {
            VoiceGuide.RepeatLast();
            var hand = args.interactorObject as XRBaseInputInteractor;
            if (hand != null) hand.SendHapticImpulse(0.3f, 0.06f);
        });
        zg.SetActive(true);
    }

    // ---------- Building ----------
    void Build()
    {
        Material baseMat = FindLitMaterial();
        Material skin = Tint(baseMat, new Color(0.78f, 0.58f, 0.43f));
        Material dark = Tint(baseMat, new Color(0.10f, 0.09f, 0.09f));
        Material navy = Tint(baseMat, new Color(0.13f, 0.17f, 0.27f));
        Material shirt = Tint(baseMat, new Color(0.62f, 0.70f, 0.80f));
        Material vest = Tint(baseMat, new Color(1.00f, 0.45f, 0.05f));
        Material strip = Tint(baseMat, new Color(0.85f, 0.87f, 0.88f));
        Material helmet = Tint(baseMat, new Color(0.96f, 0.96f, 0.94f));
        Material hair = Tint(baseMat, new Color(0.12f, 0.09f, 0.07f));

        var root = transform;
        body = new GameObject("Body").transform;
        body.SetParent(root, false);

        // shoes and legs
        // Each leg hangs from a hip pivot, so he can walk.
        foreach (float x in new[] { -0.1f, 0.1f })
        {
            var hip = new GameObject(x < 0f ? "Hip_L" : "Hip_R").transform;
            hip.SetParent(body, false);
            hip.localPosition = new Vector3(x, 0.93f, 0f);
            P(PrimitiveType.Cube, hip, "Shoe", new Vector3(0f, -0.895f, 0.03f), new Vector3(0.11f, 0.07f, 0.26f), dark);
            P(PrimitiveType.Capsule, hip, "Leg", new Vector3(0f, -0.43f, 0f), new Vector3(0.15f, 0.43f, 0.15f), navy);
            if (x < 0f) legL = hip; else legR = hip;
        }
        // torso: shirt, hi-vis vest with reflective strips, badge
        P(PrimitiveType.Capsule, body, "Torso", new Vector3(0f, 1.22f, 0f), new Vector3(0.40f, 0.33f, 0.25f), shirt);
        P(PrimitiveType.Capsule, body, "Vest", new Vector3(0f, 1.20f, 0f), new Vector3(0.43f, 0.29f, 0.275f), vest);
        P(PrimitiveType.Cylinder, body, "Strip_1", new Vector3(0f, 1.10f, 0f), new Vector3(0.435f, 0.018f, 0.28f), strip);
        P(PrimitiveType.Cylinder, body, "Strip_2", new Vector3(0f, 1.27f, 0f), new Vector3(0.435f, 0.018f, 0.28f), strip);
        // Badge sits flat on the left chest and turns with the curve of the vest (17 degrees at this spot).
        const float badgeYaw = 17f;
        var badgeCard = P(PrimitiveType.Cube, body, "Badge", new Vector3(0.094f, 1.34f, 0.130f), new Vector3(0.13f, 0.06f, 0.01f), strip);   // light grey badge
        if (badgeCard != null) badgeCard.transform.localRotation = Quaternion.Euler(0f, badgeYaw, 0f);
        var badge = Label(body, "BadgeText", "Salem", new Vector3(0.096f, 1.34f, 0.136f), 0.45f, Color.black);
        badge.transform.localRotation = Quaternion.Euler(0f, 180f + badgeYaw, 0f);   // readable from the front (it was mirrored)
        badge.rectTransform.sizeDelta = new Vector2(0.12f, 0.05f);
        badge.fontStyle = FontStyles.Bold;
        badge.fontMaterial.SetFloat(ShaderUtilities.ID_FaceDilate, 0.25f);   // thicker letters: clearly bold at badge size
        badge.enableAutoSizing = true; badge.fontSizeMin = 0.1f; badge.fontSizeMax = 0.45f;

        // arms (pivot at the shoulder, hanging down)
        armL = Arm(body, "Arm_L", new Vector3(-0.255f, 1.47f, 0f), shirt, vest, skin);
        armR = Arm(body, "Arm_R", new Vector3(0.255f, 1.47f, 0f), shirt, vest, skin);

        // neck, head, face
        P(PrimitiveType.Cylinder, body, "Neck", new Vector3(0f, 1.57f, 0f), new Vector3(0.09f, 0.05f, 0.09f), skin);
        head = new GameObject("Head").transform;
        head.SetParent(body, false);
        head.localPosition = new Vector3(0f, 1.62f, 0f);
        P(PrimitiveType.Sphere, head, "Face", new Vector3(0f, 0.11f, 0f), new Vector3(0.21f, 0.25f, 0.23f), skin);
        // Clean-shaven with a neat dark mustache (a full beard made of simple shapes looked like a mask).
        Material beardMat = Tint(baseMat, new Color(0.15f, 0.11f, 0.08f));
        P(PrimitiveType.Sphere, head, "Beard", new Vector3(0f, 0.027f, 0.074f), new Vector3(0.11f, 0.08f, 0.055f), beardMat);   // chin beard, up to just under the mouth
        P(PrimitiveType.Cube, head, "Mustache", new Vector3(0f, 0.081f, 0.111f), new Vector3(0.07f, 0.015f, 0.014f), beardMat);
        eyeL = P(PrimitiveType.Sphere, head, "Eye_L", new Vector3(-0.045f, 0.14f, 0.103f), Vector3.one * 0.028f, dark).transform;
        eyeR = P(PrimitiveType.Sphere, head, "Eye_R", new Vector3(0.045f, 0.14f, 0.103f), Vector3.one * 0.028f, dark).transform;
        P(PrimitiveType.Cube, head, "Brow_L", new Vector3(-0.045f, 0.17f, 0.104f), new Vector3(0.045f, 0.008f, 0.01f), hair);
        P(PrimitiveType.Cube, head, "Brow_R", new Vector3(0.045f, 0.17f, 0.104f), new Vector3(0.045f, 0.008f, 0.01f), hair);
        mouth = P(PrimitiveType.Cube, head, "Mouth", new Vector3(0f, 0.065f, 0.112f), new Vector3(0.05f, 0.008f, 0.012f), dark).transform;
        mouthScale = mouth.localScale;
        // hard hat
        P(PrimitiveType.Sphere, head, "Helmet", new Vector3(0f, 0.20f, -0.005f), new Vector3(0.25f, 0.17f, 0.27f), helmet);
        P(PrimitiveType.Cylinder, head, "Helmet_Brim", new Vector3(0f, 0.185f, 0.02f), new Vector3(0.29f, 0.006f, 0.32f), helmet);

        // name tag above the head (turns to face the trainee)
        var tag = Label(root, "NameTag", "Safety Officer", new Vector3(0f, 2.03f, 0f), 0.7f, Color.white);   // just above the hard hat
        tag.rectTransform.sizeDelta = new Vector2(1.2f, 0.25f);
        tag.outlineWidth = 0.08f;                         // thin outline: the letters stay clearly white
        tag.outlineColor = new Color32(0, 0, 0, 160);
        tag.fontStyle = FontStyles.Bold;
        nameTag = tag.transform;

        Head = head;
        // The AI panel and the trash can are placed by hand in the scene now. Set this to true to let the code
        // move the panel to the trash can's wall and the trash can next to the kettle desk instead.
        if (AutoMoveAiCorner)
        {
            try { MoveAiCornerToTrashSpot(); }
            catch (System.Exception e) { Debug.LogWarning("SafetyOfficer: panel not moved: " + e.Message); }
        }
        Place();
        baseYaw = transform.eulerAngles.y;
        blinkAt = Time.time + 2f;
    }

    Transform Arm(Transform parent, string name, Vector3 shoulder, Material sleeve, Material vestMat, Material skin)
    {
        var pivot = new GameObject(name).transform;
        pivot.SetParent(parent, false);
        pivot.localPosition = shoulder;
        P(PrimitiveType.Sphere, pivot, "Shoulder", Vector3.zero, Vector3.one * 0.13f, vestMat);
        P(PrimitiveType.Capsule, pivot, "Upper", new Vector3(0f, -0.17f, 0f), new Vector3(0.10f, 0.16f, 0.10f), sleeve);
        P(PrimitiveType.Capsule, pivot, "Lower", new Vector3(0f, -0.43f, 0f), new Vector3(0.09f, 0.14f, 0.09f), skin);
        P(PrimitiveType.Sphere, pivot, "Hand", new Vector3(0f, -0.60f, 0f), new Vector3(0.09f, 0.10f, 0.06f), skin);
        return pivot;
    }

    internal static GameObject P(PrimitiveType type, Transform parent, string name, Vector3 pos, Vector3 scale, Material mat)
    {
        var go = GameObject.CreatePrimitive(type);
        go.name = name;
        var col = go.GetComponent<Collider>();
        if (col != null) Destroy(col);   // he must never block teleporting, pointing or the spray
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        go.transform.localScale = scale;
        var r = go.GetComponent<Renderer>();
        if (mat != null) r.sharedMaterial = mat;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;   // cheaper on the Quest
        return go;
    }

    static TextMeshPro Label(Transform parent, string name, string text, Vector3 pos, float size, Color color)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        var t = go.AddComponent<TextMeshPro>();
        t.text = text;
        t.fontSize = size;
        t.color = color;
        t.alignment = TextAlignmentOptions.Center;
        t.textWrappingMode = TextWrappingModes.NoWrap;
        return t;
    }

    internal static Material FindLitMaterial()
    {
        foreach (var r in FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
        {
            var m = r.sharedMaterial;
            if (m != null && m.shader != null && m.shader.name.Contains("Universal Render Pipeline/Lit")) return m;
        }
        var sh = Shader.Find("Universal Render Pipeline/Lit");
        return sh != null ? new Material(sh) : null;
    }

    internal static Material Tint(Material source, Color c)
    {
        if (source == null) return null;
        var m = new Material(source);
        m.color = c;
        if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", null);
        if (m.HasProperty("_MainTex")) m.SetTexture("_MainTex", null);
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
        if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.25f);
        // Plain matte colour: drop anything copied from the source material that darkens it.
        if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", 0f);
        foreach (var t in new[] { "_MetallicGlossMap", "_SpecGlossMap", "_BumpMap", "_OcclusionMap", "_EmissionMap", "_DetailAlbedoMap", "_ParallaxMap" })
            if (m.HasProperty(t)) m.SetTexture(t, null);
        foreach (var k in new[] { "_METALLICSPECGLOSSMAP", "_SPECGLOSSMAP", "_NORMALMAP", "_OCCLUSIONMAP", "_EMISSION", "_PARALLAXMAP", "_DETAIL_MULX2" })
            m.DisableKeyword(k);
        if (m.HasProperty("_EmissionColor")) m.SetColor("_EmissionColor", Color.black);
        return m;
    }

    // ---------- Room layout ----------
    // The AI panel (and Salem with it) goes on the wall where the trash can was,
    // and the trash can moves next to the kettle's desk.
    void MoveAiCornerToTrashSpot()
    {
        var trash = GameObject.Find("TrashCan_2");
        var ai = GameObject.Find("UI_AIPanel");
        if (trash == null || ai == null) return;
        Vector3 spot = trash.transform.position;

        // The wall behind the trash can: cast from the middle of the room toward it.
        Vector3 from = new Vector3(0f, 1.5f, 0f);
        Vector3 dir = new Vector3(spot.x, 1.5f, spot.z) - from;
        RaycastHit wall = default;
        bool found = false;
        foreach (var h in Physics.RaycastAll(from, dir.normalized, 12f, ~0, QueryTriggerInteraction.Ignore))
        {
            if (!h.collider.name.Contains("Wall")) continue;
            if (!found || h.distance < wall.distance) { wall = h; found = true; }
        }
        if (!found) return;

        var p = ai.transform;
        Vector3 n = wall.normal; n.y = 0f; n.Normalize();
        Vector3 pos = wall.point + n * 0.04f;
        pos.y = p.position.y;   // same height as before
        p.SetPositionAndRotation(pos, Quaternion.LookRotation(-n, Vector3.up));   // readable from the room

        MoveTrashNextToKettleDesk(trash.transform);
    }

    static void MoveTrashNextToKettleDesk(Transform trash)
    {
        var kettle = GameObject.Find("Hazard_Kettle");
        if (kettle == null) return;
        Vector3 k = kettle.transform.position;

        // The desk the kettle stands on.
        Bounds desk = default;
        bool haveDesk = false;
        float best = float.MaxValue;
        foreach (var name in new[] { "Desk_1", "Desk_2", "Desk_Corner" })
        {
            var d = GameObject.Find(name);
            if (d == null) continue;
            Bounds b = RenderBounds(d);
            if (b.size == Vector3.zero) continue;
            Vector3 c = b.ClosestPoint(new Vector3(k.x, b.center.y, k.z));
            float dist = Vector2.Distance(new Vector2(c.x, c.z), new Vector2(k.x, k.z));
            if (dist < best) { best = dist; desk = b; haveDesk = true; }
        }
        if (!haveDesk) return;

        float tz = Mathf.Clamp(k.z, desk.min.z + 0.2f, desk.max.z - 0.2f);
        bool kettleOnRight = k.x > desk.center.x;
        Vector3[] options =
        {
            new Vector3(kettleOnRight ? desk.max.x + 0.28f : desk.min.x - 0.28f, 0f, tz),   // beside the desk, kettle side
            new Vector3(kettleOnRight ? desk.min.x - 0.28f : desk.max.x + 0.28f, 0f, tz),   // other side
        };
        Vector3 room = new Vector3(3.7f, 0f, 2.7f);   // stay inside the 8 m x 6 m office
        foreach (var o in options)
        {
            Vector3 q = new Vector3(Mathf.Clamp(o.x, -room.x, room.x), 0f, Mathf.Clamp(o.z, -room.z, room.z));
            q.y = FloorAt(q);
            // Free spot? (nothing solid there, like the power strip or a chair)
            bool blocked = false;
            foreach (var c in Physics.OverlapSphere(q + Vector3.up * 0.45f, 0.22f, ~0, QueryTriggerInteraction.Ignore))
                if (!c.transform.IsChildOf(trash)) { blocked = true; break; }
            if (blocked) continue;
            Vector3 offset = trash.position - RenderBounds(trash.gameObject).center;
            offset.y = 0f;
            trash.position = new Vector3(q.x + offset.x, q.y + (trash.position.y - FloorAt(trash.position)), q.z + offset.z);
            return;
        }
        // Both sides taken: put it on the kettle side anyway, so it is not left under the AI panel.
        Vector3 f = options[0];
        f.y = FloorAt(f);
        trash.position = new Vector3(f.x, f.y + (trash.position.y - FloorAt(trash.position)), f.z);
    }

    static Bounds RenderBounds(GameObject go)
    {
        var rs = go.GetComponentsInChildren<Renderer>();
        if (rs.Length == 0) return default;
        Bounds b = rs[0].bounds;
        foreach (var r in rs) b.Encapsulate(r.bounds);
        return b;
    }

    // Next to the AI panel, on the side with more free space, a little in front of it.
    void Place()
    {
        // Placed by hand: a SalemSpot in the scene (CS732 > Add Salem Spot).
        var spot = FindAnyObjectByType<SalemSpot>();
        if (spot != null)
        {
            Vector3 f = spot.transform.forward; f.y = 0f;
            if (f.sqrMagnitude < 0.001f) f = Vector3.forward;
            transform.SetPositionAndRotation(spot.transform.position, Quaternion.LookRotation(f.normalized, Vector3.up));
            return;
        }

        var ai = GameObject.Find("UI_AIPanel");
        Vector3 pos;
        Vector3 front;
        if (ai != null)
        {
            var p = ai.transform;
            front = -p.forward;   // a world-space canvas is read from its -forward side
            front.y = 0f;
            if (front.sqrMagnitude < 0.01f) front = Vector3.forward;
            front.Normalize();
            Vector3 right = Vector3.Cross(Vector3.up, front).normalized;
            float half = 0.5f;
            var rt = ai.GetComponent<RectTransform>();
            if (rt != null) half = rt.rect.width * p.lossyScale.x * 0.5f;
            Vector3 center = p.position;
            // Pick the side of the panel that is away from the extinguishers and the alarm (he must never
            // stand in front of them), and that has room (not inside a wall).
            Vector3 a1 = center + right * (half + 0.55f) + front * 0.35f;
            Vector3 a2 = center - right * (half + 0.55f) + front * 0.35f;
            pos = Score(a1, right, center) >= Score(a2, -right, center) ? a1 : a2;
        }
        else
        {
            pos = new Vector3(0f, 0f, 0f);
            front = Vector3.forward;
        }
        pos.y = FloorAt(pos);
        transform.SetPositionAndRotation(pos, Quaternion.LookRotation(front, Vector3.up));
    }

    static float Score(Vector3 spot, Vector3 dir, Vector3 panelCenter)
    {
        float score = 0f;
        foreach (var n in new[] { "ExtinguisherStation", "Extinguisher_CO2", "Extinguisher_Powder", "Extinguisher_Water", "FireAlarm_CallPoint" })
        {
            var go = GameObject.Find(n);
            if (go == null) continue;
            Vector3 d = go.transform.position - spot; d.y = 0f;
            score += Mathf.Min(d.magnitude, 3f);   // farther from these = better
        }
        if (FreeSpace(panelCenter, dir) < 0.9f) score -= 100f;   // a wall right there
        return score;
    }

    static float FreeSpace(Vector3 from, Vector3 dir)
    {
        from.y = 1.0f;
        return Physics.Raycast(from, dir, out var hit, 2f, ~0, QueryTriggerInteraction.Ignore) ? hit.distance : 2f;
    }

    // The lowest surface under this point (the floor, not a desk top).
    static float FloorAt(Vector3 p)
    {
        var start = new Vector3(p.x, 2.5f, p.z);
        float y = float.MaxValue;
        foreach (var hit in Physics.RaycastAll(start, Vector3.down, 5f, ~0, QueryTriggerInteraction.Ignore))
            if (hit.point.y < y && hit.point.y > -1f) y = hit.point.y;
        return y == float.MaxValue ? 0f : y;
    }

    // ---------- Behaviour ----------
    void Update()
    {
        if (body == null) return;
        if (viewer == null && Camera.main != null) viewer = Camera.main.transform;
        var tm = TrainingManager.Instance;
        float t = Time.time;

        if (tm != null && tm.CurrentStep != lastStep)
        {
            lastStep = tm.CurrentStep;
            if (lastStep == TrainingStep.RaiseAlarm) Point("FireAlarm_CallPoint", 6f);
            else if (lastStep == TrainingStep.ChooseExtinguisher) Point("ExtinguisherStation", 6f);
            else if (lastStep == TrainingStep.Evacuate) StartCoroutine(GoToAssembly());
            else if (lastStep == TrainingStep.Report) waveUntil = t + 4f;
        }

        // The AI panel showed a new answer: Salem reads it out (his mouth then follows the real voice).
        if (aiAnswer != null && aiAnswer.text != lastAnswer)
        {
            lastAnswer = aiAnswer.text;
            string a = VoiceGuide.CleanKey(lastAnswer);
            if (a != "Thinking..." && a.Length > 0)
            {
                Debug.Log($"Salem reads the answer aloud ({a.Length} characters).");
                VoiceGuide.SayAnswer(a, ai != null ? ai.backendUrl : null);
            }
        }

        // Turn toward the trainee (the body slowly, the head faster, within limits). Not while he walks out.
        if (viewer != null && !walking)
        {
            Vector3 d = viewer.position - transform.position; d.y = 0f;
            if (d.sqrMagnitude > 0.01f)
            {
                float want = Quaternion.LookRotation(d).eulerAngles.y;
                float bodyYaw = Mathf.MoveTowardsAngle(transform.eulerAngles.y, ClampAround(want, baseYaw, 70f), 60f * Time.deltaTime);
                transform.rotation = Quaternion.Euler(0f, bodyYaw, 0f);
                float headYaw = Mathf.Clamp(Mathf.DeltaAngle(bodyYaw, want), -45f, 45f);
                Vector3 toEye = viewer.position - head.position;
                float pitch = -Mathf.Atan2(toEye.y, new Vector2(toEye.x, toEye.z).magnitude) * Mathf.Rad2Deg;
                headLook = Quaternion.Slerp(headLook, Quaternion.Euler(Mathf.Clamp(pitch, -8f, 8f), headYaw, 0f), 3f * Time.deltaTime);
                nameTag.rotation = Quaternion.LookRotation(nameTag.position - viewer.position);
            }
        }

        // Breathing.
        body.localScale = new Vector3(1f, 1f + Mathf.Sin(t * 1.6f) * 0.006f, 1f);

        // Blinking.
        bool blink = t > blinkAt && t < blinkAt + 0.12f;
        if (t > blinkAt + 0.12f) blinkAt = t + Random.Range(2.5f, 5f);
        float eyeY = blink ? 0.005f : 0.028f;
        eyeL.localScale = eyeR.localScale = new Vector3(0.028f, eyeY, 0.028f);

        // Mouth: follows the real voice, or moves while an AI answer is "spoken".
        float open = VoiceLevel();
        mouth.localScale = new Vector3(mouthScale.x, mouthScale.y + Mathf.Clamp01(open) * 0.03f, mouthScale.z);
        // Small, slow nods while talking, added on top of where he looks (never built up frame after frame).
        nod = Mathf.MoveTowards(nod, open > 0.05f ? 1f : 0f, 2f * Time.deltaTime);
        head.localRotation = headLook * Quaternion.Euler(Mathf.Sin(t * 2.2f) * 1.2f * nod, 0f, 0f);

        // Walking out: legs and arms swing; nothing else.
        if (walking)
        {
            float sw = Mathf.Sin(walkPhase);
            legL.localRotation = Quaternion.Euler(sw * 24f, 0f, 0f);
            legR.localRotation = Quaternion.Euler(-sw * 24f, 0f, 0f);
            armL.localRotation = Quaternion.Euler(-sw * 20f, 0f, -6f);
            armR.localRotation = Quaternion.Euler(sw * 20f, 0f, 6f);
            body.localPosition = new Vector3(0f, Mathf.Abs(Mathf.Cos(walkPhase)) * 0.02f, 0f);
            return;
        }
        if (legL != null) { legL.localRotation = Quaternion.identity; legR.localRotation = Quaternion.identity; }

        // Arms: wave, point, gesture while talking, or rest.
        armL.localRotation = Quaternion.Slerp(armL.localRotation, Quaternion.Euler(0f, 0f, -6f + (open > 0.05f ? Mathf.Sin(t * 3f) * 6f : 0f)), 5f * Time.deltaTime);
        Quaternion right;
        if (t < waveUntil) right = Quaternion.Euler(0f, 0f, 150f + Mathf.Sin(t * 9f) * 18f);
        else if (t < pointUntil && pointTarget != null) right = PointRotation(pointTarget.position);
        else if (open > 0.05f) right = Quaternion.Euler(-25f + Mathf.Sin(t * 2.5f) * 10f, 0f, 12f);
        else right = Quaternion.Euler(0f, 0f, 6f);
        armR.localRotation = Quaternion.Slerp(armR.localRotation, right, 6f * Time.deltaTime);
    }

    static float ClampAround(float yaw, float center, float range)
        => center + Mathf.Clamp(Mathf.DeltaAngle(center, yaw), -range, range);

    void Point(string targetName, float seconds)
    {
        var go = GameObject.Find(targetName);
        if (go == null) return;
        pointTarget = go.transform;
        pointUntil = Time.time + seconds;
    }

    // The arm hangs along -y; rotate it so it points at the target.
    Quaternion PointRotation(Vector3 target)
    {
        Vector3 dirWorld = (target - armR.position).normalized;
        Vector3 dirLocal = body.InverseTransformDirection(dirWorld);
        return Quaternion.FromToRotation(Vector3.down, dirLocal);
    }

    float VoiceLevel()
    {
        var src = VoiceGuide.source;
        if (src == null || !src.isPlaying) return 0f;
        src.GetOutputData(samples, 0);
        float sum = 0f;
        for (int i = 0; i < samples.Length; i++) sum += samples[i] * samples[i];
        return Mathf.Sqrt(sum / samples.Length) * 8f;
    }

    // During evacuation Salem waits at the assembly point, so the trainee is "met" there.
    IEnumerator GoToAssembly()
    {
        if (movedToAssembly) yield break;
        yield return new WaitForSeconds(1.5f);
        var sign = GameObject.Find("AssemblySign");
        if (sign == null) yield break;
        movedToAssembly = true;
        Vector3 s = sign.transform.position;
        Vector3 toRoom = -s; toRoom.y = 0f;   // the office is around the origin
        if (toRoom.sqrMagnitude < 0.01f) toRoom = Vector3.forward;
        toRoom.Normalize();
        Vector3 side = Vector3.Cross(Vector3.up, toRoom);
        Vector3 pos = s + side * 1.3f + toRoom * 0.8f;   // beside the sign, not in front of the report
        pos.y = FloorAt(pos);

        // He walks out through Exit A like everyone else (leading the way), around the desks.
        var path = Coworker.RouteOut(transform.position, pos);
        walking = true;
        float y = transform.position.y;
        foreach (var wp in path)
        {
            Vector3 target = new Vector3(wp.x, y, wp.z);
            while ((target - transform.position).sqrMagnitude > 0.0025f)
            {
                Vector3 d = target - transform.position;
                transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(new Vector3(d.x, 0f, d.z)), 360f * Time.deltaTime);
                transform.position = Vector3.MoveTowards(transform.position, target, 1.35f * Time.deltaTime);
                walkPhase += Time.deltaTime * 7f;
                yield return null;
            }
            if (Mathf.Abs(wp.x - pos.x) < 0.01f && Mathf.Abs(wp.z - pos.z) < 0.01f) y = pos.y;
        }
        walking = false;
        body.localPosition = Vector3.zero;
        transform.SetPositionAndRotation(pos, Quaternion.LookRotation(toRoom));
        baseYaw = transform.eulerAngles.y;
    }
}
