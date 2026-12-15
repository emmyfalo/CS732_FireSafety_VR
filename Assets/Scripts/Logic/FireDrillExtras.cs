using UnityEngine;
using TMPro;

// Extra realism for the fire drill. It adds itself to the scene automatically when the game starts
// (no Inspector setup needed), finds the objects by their names, and:
//  1. puts more papers right next to the kettle and its cable, starts the fire there, and chars the papers,
//  2. puts an invisible wall in Exit B so nobody can walk or teleport through it,
//  3. during Evacuate: turns the Exit B sign red ("DO NOT USE"), fills the room with smoke,
//     shows WARNING messages if the trainee is slow, and rewards staying low (crouching) under the smoke.
public class FireDrillExtras : MonoBehaviour
{
    [Header("Smoke during Evacuate")]
    public Color smokeColor = new Color(0.22f, 0.22f, 0.22f);
    public float maxSmokeDensity = 0.6f;      // fog density when the room is full of smoke
    public float secondsToFill = 45f;         // time for the room to fill
    public float lowHeadHeight = 1.2f;        // metres: below this the trainee is "staying low"
    public float lowSmokeFactor = 0.35f;      // less smoke near the floor
    public int maxSmokeClouds = 220;          // visible smoke clouds near the ceiling at the end
    public float endSmokeBoost = 1.35f;       // extra fog after the last warning

    [Header("Warnings during Evacuate (seconds)")]
    public float warning1 = 12f;
    public float warning2 = 24f;
    public float warning3 = 36f;

    // Room limits (the office is 8 m x 6 m around the origin). Outside it there is almost no smoke.
    static readonly Bounds RoomArea = new Bounds(new Vector3(0f, 1.5f, 0f), new Vector3(8f, 3.2f, 6f));

    [Header("Burnt papers")]
    public Color burntColor = new Color(0.08f, 0.06f, 0.05f);

    [Header("Instruction box (HUD)")]
    public float hudHeight = 0.22f;           // metres above eye level, 1.5 m in front (was 0.35)

    [Header("Typing keyboard")]
    public float keyboardTilt = 10f;           // degrees: the top of the keyboard leans away, like a laptop keyboard

    [Header("Instruction box near the AI panel")]
    public float aiPanelDistance = 5f;        // when the trainee is this close to the AI panel and looks at it,
    public float hudFadedAlpha = 0.5f;        // the floating instruction box fades out so it does not cover it

    TrainingStep lastStep;
    Renderer[] papers;
    Color[] paperColors;
    FireController fireCtrl;
    float burn;
    Transform aiPanel;
    CanvasGroup[] hudGroups;
    float evacuateStart = -1f;
    int warningsShown;
    bool praisedLow;
    float currentDensity;
    float lastDanger;
    bool exitBWarned = true;
    // Outside the building during the evacuation: no instruction panel, no smoke warnings, Salem quiet.
    // One short message points to the assembly point. Back inside, everything comes back.
    public const string OutsideMessage = "You are out of the building. Now walk to the ASSEMBLY POINT (the green circle).";
    bool wasOutside;
    float outsideMsgUntil = -1f;
    float lastExitBNear = -100f;
    Vector3? exitBPos;
    float standingHead;
    bool isLow;
    Transform head;
    ParticleSystem roomSmoke;
    Material smokeMat;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Install()
    {
        AddToScene();
        // Restart reloads the scene, which removes this object: add it again after every load.
        UnityEngine.SceneManagement.SceneManager.sceneLoaded += (scene, mode) => AddToScene();
    }

    static void AddToScene()
    {
        if (FindAnyObjectByType<FireDrillExtras>() == null)
            new GameObject("FireDrillExtras").AddComponent<FireDrillExtras>();
    }

    void Start()
    {
        if (Camera.main != null) head = Camera.main.transform;
        var fireSmoke = GameObject.Find("SmokeEffect");   // remember its material now, while it is active
        if (fireSmoke != null)
        {
            var pr = fireSmoke.GetComponentInChildren<ParticleSystemRenderer>(true);
            if (pr != null) smokeMat = pr.sharedMaterial;
        }
        // Each step runs on its own, so one problem cannot stop the others.
        Safe(SetUpPapers); Safe(MoveFireToKettle); Safe(BlockExitB); Safe(MovePowerStripOut);
        Safe(MakeSpraysBigger); Safe(BuildPrinter); Safe(AddButtonClicks); Safe(SetKeyboardOffset);
        Safe(RaiseDisclaimer);         Safe(RememberExtinguisherHomes); Safe(MakeHighlightOutlines); Safe(StrongerAlarmLights);
        if (fireCtrl != null)
        {
            // A bit more forgiving: the fire grows slower and the right extinguisher works a bit faster,
            // so switching from an empty CO2 to powder can still win if the trainee is quick.
            fireCtrl.growPerSecond = 0.008f;
            fireCtrl.baseHitPower = 0.05f;    // about 15-20 s of spraying in total: CO2 (8 s) then some powder
        }
        var ai = GameObject.Find("UI_AIPanel");
        if (ai != null) aiPanel = ai.transform;
        var hud = GameObject.Find("HUD");
        if (hud != null)
        {
            var list = new System.Collections.Generic.List<CanvasGroup>();
            foreach (var c in hud.GetComponentsInChildren<Canvas>(true))
            {
                var g = c.GetComponent<CanvasGroup>();
                if (g == null) g = c.gameObject.AddComponent<CanvasGroup>();
                list.Add(g);
            }
            hudGroups = list.ToArray();
            // The floating instruction box sat 35 cm above eye level (you had to look up). Bring it down.
            foreach (var mb in hud.GetComponents<MonoBehaviour>())
            {
                if (mb.GetType().Name != "LazyFollow") continue;
                var prop = mb.GetType().GetProperty("targetOffset");
                if (prop != null) prop.SetValue(mb, new Vector3(0f, hudHeight, 1.5f));
            }
        }

        RenderSettings.fog = false;
        RenderSettings.fogMode = FogMode.ExponentialSquared;
        RenderSettings.fogColor = smokeColor;
        RenderSettings.fogDensity = 0f;
    }

    // Start panel: move the "This is a training aid only..." line up a little.
    void RaiseDisclaimer()
    {
        var start = GameObject.Find("UI_Start");
        if (start == null) return;
        foreach (var t in start.GetComponentsInChildren<TMP_Text>(true))
            if (t.text.Contains("training aid"))
                t.text = t.text.Replace("\n\n", "\n<size=40%>\n</size>");   // smaller gap above it
    }

    static void Safe(System.Action step)
    {
        try { step(); } catch (System.Exception e) { Debug.LogException(e); }
    }

    // ---------- 1. Realistic fire start ----------
    // Papers piled against the hot kettle and lying over its power cable: the kettle boils dry,
    // overheats, and the paper touching it catches fire.
    void SetUpPapers()
    {
        var kettle = GameObject.Find("Hazard_Kettle");
        if (kettle == null) return;
        Transform k = kettle.transform;
        var template = k.Find("Paper_1");
        if (template == null) return;

        // local position (x, y, z) and turn (degrees around Y), plus a tilt for the paper leaning on the kettle
        var spots = new (Vector3 pos, float turn, float tilt)[]
        {
            // The kettle stands at x 2.707 (its base is 17 cm wide, so its edge is at x 2.62).
            // The pile touches the kettle, and the top sheets slide under its edge.
            (new Vector3(2.59f, 0.021f, -0.02f),   5f, 0f),   // under the kettle's edge
            (new Vector3(2.58f, 0.024f,  0.03f),  -8f, 0f),   // under the kettle's edge (top of the pile)
            (new Vector3(2.55f, 0.010f,  0.05f), -15f, 0f),
            (new Vector3(2.54f, 0.006f, -0.07f),  20f, 0f),
            (new Vector3(2.70f, 0.012f, -0.24f),  88f, 0f),   // lying right on the kettle's power cable
            (new Vector3(2.64f, 0.016f, -0.16f),  60f, 0f),   // between the kettle and its cable
            (new Vector3(2.53f, 0.014f,  0.10f), -30f, 0f),
            (new Vector3(2.61f, 0.090f,  0.00f),   0f, 70f),  // leaning against the kettle
        };

        // Move the existing papers, then add copies until every spot is filled.
        var list = new System.Collections.Generic.List<Transform>();
        foreach (Transform child in k) if (child.name.StartsWith("Paper")) list.Add(child);
        while (list.Count < spots.Length)
        {
            var copy = Instantiate(template.gameObject, k);
            copy.name = "Paper_Extra_" + list.Count;
            list.Add(copy.transform);
        }
        for (int i = 0; i < list.Count; i++)
        {
            var spot = spots[Mathf.Min(i, spots.Length - 1)];
            list[i].localPosition = spot.pos;
            list[i].localRotation = Quaternion.Euler(0f, spot.turn, spot.tilt);
        }

        papers = new Renderer[list.Count];
        paperColors = new Color[list.Count];
        for (int i = 0; i < list.Count; i++)
        {
            papers[i] = list[i].GetComponent<Renderer>();
            if (papers[i] != null) paperColors[i] = papers[i].material.color;
        }
    }

    void MoveFireToKettle()
    {
        var fire = GameObject.Find("Fire_Source");
        var kettle = GameObject.Find("Hazard_Kettle");
        var tableTop = GameObject.Find("Kettle_Base");
        if (fire == null || kettle == null) return;
        fireCtrl = fire.GetComponent<FireController>();

        Vector3 p = kettle.transform.TransformPoint(new Vector3(2.58f, 0f, -0.02f)); // on the paper pile, touching the kettle
        p.y = tableTop != null ? tableTop.transform.position.y - 0.01f : kettle.transform.position.y;
        fire.transform.position = p;
    }

    // Paper burns in stages: white -> yellow scorch -> brown -> dark char -> grey ash at the edges.
    // Sheets closest to the fire burn first; far ones only scorch. They also shrink a little as they burn away.
    static readonly Color[] BurnStages =
    {
        new Color(0.78f, 0.70f, 0.58f),   // light scorch (beige, not yellow)
        new Color(0.45f, 0.33f, 0.24f),   // brown
        new Color(0.22f, 0.15f, 0.10f),   // dark char
        new Color(0.30f, 0.29f, 0.28f),   // grey ash
    };
    float[] paperSpeed;
    Vector3[] paperScale;

    void BurnPapers()
    {
        if (papers == null || fireCtrl == null) return;
        if (RealismPlus.FireAtPowerStrip || DrillScenario.Kind != FireKind.Electrical) return;   // this run the fire is not by the papers
        var tm = TrainingManager.Instance;
        if (tm == null || tm.CurrentStep == TrainingStep.Welcome || tm.CurrentStep == TrainingStep.Inspection) return;

        if (paperSpeed == null)
        {
            paperSpeed = new float[papers.Length];
            paperScale = new Vector3[papers.Length];
            Vector3 f = fireCtrl.transform.position;
            for (int i = 0; i < papers.Length; i++)
            {
                if (papers[i] == null) continue;
                float d = Vector3.Distance(papers[i].transform.position, f);
                paperSpeed[i] = Mathf.Lerp(1.3f, 0.45f, Mathf.InverseLerp(0.05f, 0.3f, d)) * Random.Range(0.85f, 1.15f);
                paperScale[i] = papers[i].transform.localScale;
            }
        }

        // about 45 s of fire to go from white to ash for the closest sheets
        if (fireCtrl.gameObject.activeInHierarchy && fireCtrl.Intensity > 0.05f)
            burn += Time.deltaTime * (0.008f + 0.03f * fireCtrl.Intensity);

        for (int i = 0; i < papers.Length; i++)
        {
            if (papers[i] == null) continue;
            float b = Mathf.Clamp01(burn * paperSpeed[i]);
            papers[i].material.color = BurnColor(paperColors[i], b);
            papers[i].transform.localScale = new Vector3(paperScale[i].x * (1f - 0.18f * b), paperScale[i].y, paperScale[i].z * (1f - 0.12f * b));
        }
    }

    static Color BurnColor(Color white, float b)
    {
        // 0 = clean, 1 = ash; four stages after the clean paper
        float t = b * BurnStages.Length;
        int k = Mathf.FloorToInt(t);
        if (k <= 0) return Color.Lerp(white, BurnStages[0], t);
        if (k >= BurnStages.Length) return BurnStages[BurnStages.Length - 1];
        return Color.Lerp(BurnStages[k - 1], BurnStages[k], t - k);
    }

    void FadeHudNearAIPanel()
    {
        if (hudGroups == null || aiPanel == null || head == null) return;
        Vector3 toPanel = aiPanel.position - head.position;
        bool looking = toPanel.magnitude < aiPanelDistance && Vector3.Dot(head.forward, toPanel.normalized) > 0.8f;
        bool typing = keyboardT != null && keyboardT.gameObject.activeInHierarchy;
        float a = typing ? 0.15f : (PointingAtAIPanel() ? hudFadedAlpha : 1f);   // almost hidden while typing, half while pointing at the AI panel
        foreach (var g in hudGroups) if (g != null) g.alpha = Mathf.MoveTowards(g.alpha, a, 3f * Time.deltaTime);
    }

    // True when either controller's ray points at the AI panel (from any distance).
    UnityEngine.XR.Interaction.Toolkit.Interactors.XRBaseInteractor[] hands;
    float nextHandSearch;
    bool PointingAtAIPanel()
    {
        var rt = aiPanel as RectTransform;
        if (rt == null) return false;
        if (hands == null || Time.time > nextHandSearch)
        {
            hands = FindObjectsByType<UnityEngine.XR.Interaction.Toolkit.Interactors.XRBaseInteractor>(FindObjectsSortMode.None);
            nextHandSearch = Time.time + 5f;
        }
        var plane = new Plane(rt.forward, rt.position);
        foreach (var h in hands)
        {
            if (h == null || !h.isActiveAndEnabled) continue;
            var ray = new Ray(h.transform.position, h.transform.forward);
            if (plane.Raycast(ray, out float d) && d < 15f)
            {
                Vector3 local = rt.InverseTransformPoint(ray.GetPoint(d));
                if (rt.rect.Contains(new Vector2(local.x, local.y))) return true;
            }
        }
        return false;
    }

    // Thicker, easier-to-see sprays: a big expanding white cloud for CO2 and powder,
    // and a dense, bright blue jet of drops for water.
    void MakeSpraysBigger()
    {
        foreach (var ext in FindObjectsByType<Extinguisher>(FindObjectsSortMode.None))
        {
            var ps = ext.sprayEffect;
            if (ps == null) continue;
            string n = ext.gameObject.name.ToLower();
            bool water = n.Contains("water");
            bool powder = n.Contains("powder");

            var main = ps.main;
            main.maxParticles = 3000;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.6f, 0.9f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(water ? 5.5f : 4.5f, water ? 7f : 6.5f);
            main.startSize = water ? new ParticleSystem.MinMaxCurve(0.10f, 0.22f) : new ParticleSystem.MinMaxCurve(0.25f, 0.45f);
            main.gravityModifier = water ? 0.35f : 0f;
            main.startColor = water
                ? new ParticleSystem.MinMaxGradient(new Color(0.10f, 0.45f, 1f, 1f), new Color(0.55f, 0.80f, 1f, 1f))
                : powder
                    ? new ParticleSystem.MinMaxGradient(new Color(1f, 0.97f, 0.85f, 0.95f), new Color(0.95f, 0.9f, 0.75f, 0.95f))
                    : new ParticleSystem.MinMaxGradient(new Color(1f, 1f, 1f, 0.9f), new Color(0.85f, 0.9f, 0.95f, 0.9f));

            var em = ps.emission;
            em.rateOverTime = water ? 900f : 700f;

            var sh = ps.shape;
            sh.angle = water ? 8f : 16f;

            // CO2 and powder spread into a big cloud; water drops stay small.
            var sol = ps.sizeOverLifetime;
            sol.enabled = true;
            sol.size = new ParticleSystem.MinMaxCurve(1f,
                water ? AnimationCurve.Linear(0f, 1f, 1f, 1.3f) : AnimationCurve.Linear(0f, 0.6f, 1f, 3f));

            var col = ps.colorOverLifetime;
            col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                      new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.8f, 0.6f), new GradientAlphaKey(0f, 1f) });
            col.color = g;
        }
    }

    // A short "click" when pressing Start Training, Restart, and other buttons on the start/report panels.
    // Kept across scene reloads, so the click still plays when Restart reloads the scene.
    static AudioSource clickSource;
    void AddButtonClicks()
    {
        if (clickSource == null)
        {
            var go = new GameObject("UIClickSound");
            DontDestroyOnLoad(go);
            clickSource = go.AddComponent<AudioSource>();
            clickSource.playOnAwake = false;
            clickSource.spatialBlend = 0f;
            clickSource.volume = 1f;
            int rate = 44100, n = rate / 8;
            var data = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / rate;
                float f = t < 0.04f ? 1200f : 1800f;               // two quick tones: "tick-ting"
                data[i] = Mathf.Sin(2f * Mathf.PI * f * t) * Mathf.Exp(-t * 25f) * 0.8f;
            }
            var clip = AudioClip.Create("UIClick", n, 1, rate, false);
            clip.SetData(data, 0);
            clickSource.clip = clip;
        }
        // Prefer the training's own "correct" ding, which we know plays in the headset.
        var tmx = TrainingManager.Instance;
        if (tmx != null && tmx.ui != null && tmx.ui.correctClip != null) clickSource.clip = tmx.ui.correctClip;
        int hooked = 0;

        foreach (var b in FindObjectsByType<UnityEngine.UI.Button>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            string root = b.transform.root.name;
            if (root == "UI_Start" || root == "UI_Report" || b.name.StartsWith("Btn_"))
            {
                b.onClick.AddListener(() => { if (clickSource != null) clickSource.PlayOneShot(clickSource.clip); });
                hooked++;
            }
        }
        Debug.Log("FireDrillExtras: click sound added to " + hooked + " buttons.");
    }

    // The keyboard opens a bit higher and further away (it was very low and close), so it is easier to point at.
    void SetKeyboardOffset()
    {
        // Keep the typed question in the input box after sending it; clear it only when typing a new one.
        foreach (var mb in FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (mb.GetType().Name != "XRKeyboardDisplay") continue;
            mb.GetType().GetProperty("clearTextOnSubmit")?.SetValue(mb, false);
            mb.GetType().GetProperty("clearTextOnOpen")?.SetValue(mb, true);
        }

        foreach (var mb in FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (mb.GetType().Name != "GlobalNonNativeKeyboard") continue;
            var prop = mb.GetType().GetProperty("keyboardOffset");
            if (prop != null) prop.SetValue(mb, new Vector3(0f, -0.42f, 0.40f));   // low enough not to hide the AI panel
        }
    }

    // The printer was one grey box. Build a real-looking office printer in its place:
    // body, paper drawer with handle, scanner lid, output slot with printed pages,
    // an angled control panel with a screen and buttons, and a paper rack at the back.
    void BuildPrinter()
    {
        var old = GameObject.Find("Printer");
        if (old == null) return;
        var oldR = old.GetComponent<Renderer>();
        if (oldR == null) return;
        Material baseMat = oldR.sharedMaterial;
        Bounds ob = oldR.bounds;
        oldR.enabled = false;   // keep its collider; only hide the box

        var root = new GameObject("Printer_Model").transform;
        root.position = new Vector3(ob.center.x, ob.min.y, ob.center.z);   // bottom centre; front faces the room (+z)

        Material body = Tinted(baseMat, new Color(0.88f, 0.88f, 0.86f));
        Material grey = Tinted(baseMat, new Color(0.62f, 0.63f, 0.64f));
        Material dark = Tinted(baseMat, new Color(0.16f, 0.16f, 0.18f));
        Material paper = Tinted(baseMat, new Color(0.97f, 0.97f, 0.95f));
        Material screen = Tinted(baseMat, new Color(0.25f, 0.55f, 0.85f));
        Material green = Tinted(baseMat, new Color(0.15f, 0.75f, 0.30f));
        Material red = Tinted(baseMat, new Color(0.85f, 0.20f, 0.15f));

        // body and paper drawer
        Part(root, "Body", new Vector3(0f, 0.15f, 0f), new Vector3(0.60f, 0.30f, 0.48f), body, Quaternion.identity);
        Part(root, "Drawer", new Vector3(0f, 0.065f, 0.245f), new Vector3(0.56f, 0.10f, 0.015f), grey, Quaternion.identity);
        Part(root, "Drawer_Handle", new Vector3(0f, 0.09f, 0.254f), new Vector3(0.18f, 0.015f, 0.008f), dark, Quaternion.identity);
        Part(root, "Paper_Level", new Vector3(0.23f, 0.065f, 0.254f), new Vector3(0.05f, 0.03f, 0.004f), dark, Quaternion.identity);

        // output slot with printed pages sticking out
        Part(root, "Output_Slot", new Vector3(-0.03f, 0.255f, 0.243f), new Vector3(0.40f, 0.03f, 0.01f), dark, Quaternion.identity);
        Part(root, "Output_Pages", new Vector3(-0.03f, 0.252f, 0.28f), new Vector3(0.21f, 0.006f, 0.08f), paper, Quaternion.Euler(8f, 0f, 0f));

        // scanner lid on top
        Part(root, "Scanner_Lid", new Vector3(-0.03f, 0.325f, -0.01f), new Vector3(0.54f, 0.05f, 0.46f), grey, Quaternion.identity);
        Part(root, "Lid_Grip", new Vector3(-0.03f, 0.33f, 0.222f), new Vector3(0.20f, 0.02f, 0.012f), dark, Quaternion.identity);

        // control panel, tilted toward the user
        var panel = new GameObject("Control_Panel").transform;
        panel.SetParent(root, false);
        panel.localPosition = new Vector3(0.24f, 0.33f, 0.18f);
        panel.localRotation = Quaternion.Euler(25f, 0f, 0f);   // faces the user
        Part(panel, "Panel", Vector3.zero, new Vector3(0.12f, 0.03f, 0.10f), dark, Quaternion.identity);
        Part(panel, "Screen", new Vector3(-0.015f, 0.016f, 0.012f), new Vector3(0.07f, 0.003f, 0.045f), screen, Quaternion.identity);
        Part(panel, "Button_Start", new Vector3(0.04f, 0.018f, 0.02f), new Vector3(0.018f, 0.008f, 0.018f), green, Quaternion.identity);
        Part(panel, "Button_Stop", new Vector3(0.04f, 0.018f, -0.01f), new Vector3(0.018f, 0.008f, 0.018f), red, Quaternion.identity);
        for (int i = 0; i < 3; i++)
            Part(panel, "Button_" + i, new Vector3(-0.035f + 0.025f * i, 0.018f, -0.032f), new Vector3(0.016f, 0.006f, 0.012f), grey, Quaternion.identity);

        // paper rack at the back, leaning back, with a stack of sheets
        var rack = new GameObject("Paper_Rack").transform;
        rack.SetParent(root, false);
        rack.localPosition = new Vector3(-0.03f, 0.36f, -0.20f);
        rack.localRotation = Quaternion.Euler(60f, 0f, 0f);    // leans back
        Part(rack, "Rack", new Vector3(0f, 0f, -0.10f), new Vector3(0.30f, 0.008f, 0.22f), grey, Quaternion.identity);
        Part(rack, "Rack_Paper", new Vector3(0f, 0.008f, -0.10f), new Vector3(0.215f, 0.008f, 0.20f), paper, Quaternion.identity);
        Part(rack, "Rack_Guide_L", new Vector3(-0.115f, 0.015f, -0.10f), new Vector3(0.008f, 0.025f, 0.20f), dark, Quaternion.identity);
        Part(rack, "Rack_Guide_R", new Vector3(0.115f, 0.015f, -0.10f), new Vector3(0.008f, 0.025f, 0.20f), dark, Quaternion.identity);
    }

    // Extinguishers put back near their wall bracket snap onto it and stay (instead of falling).
    Extinguisher[] exts;
    Vector3[] homePos;
    Quaternion[] homeRot;
    UnityEngine.XR.Interaction.Toolkit.Interactables.XRGrabInteractable[] grabs;
    public float snapDistance = 0.35f;

    void RememberExtinguisherHomes()
    {
        exts = FindObjectsByType<Extinguisher>(FindObjectsSortMode.None);
        homePos = new Vector3[exts.Length];
        homeRot = new Quaternion[exts.Length];
        grabs = new UnityEngine.XR.Interaction.Toolkit.Interactables.XRGrabInteractable[exts.Length];
        for (int i = 0; i < exts.Length; i++)
        {
            homePos[i] = exts[i].transform.position;
            homeRot[i] = exts[i].transform.rotation;
            grabs[i] = exts[i].GetComponent<UnityEngine.XR.Interaction.Toolkit.Interactables.XRGrabInteractable>();
        }
    }

    // If CO2 and powder are both empty and the fire still burns, move on to evacuation (after 3 s).
    float allEmptySince = -1f;
    void CheckOutOfExtinguishers()
    {
        var tm = TrainingManager.Instance;
        if (exts == null || fireCtrl == null || tm == null) return;
        if (tm.CurrentStep != TrainingStep.Extinguish && tm.CurrentStep != TrainingStep.ChooseExtinguisher) { allEmptySince = -1f; return; }
        bool allEmpty = true;
        foreach (var e in exts)
            if (e != null && DrillScenario.IsSuitable(e.type) && !e.IsEmpty) { allEmpty = false; break; }
        if (!allEmpty || fireCtrl.Intensity <= 0f) { allEmptySince = -1f; return; }
        if (allEmptySince < 0f) allEmptySince = Time.time;
        else if (Time.time - allEmptySince > 3f) { allEmptySince = -1f; tm.OutOfExtinguishers(); }
    }

    // The typed question stays in the box while you read the answer, then clears after 20 s.
    TMP_InputField questionField;
    string lastQuestion = "";
    float questionShownAt;
    public float clearQuestionAfter = 20f;
    void ClearOldQuestion()
    {
        if (questionField == null)
        {
            if (aiPanel == null) return;
            questionField = aiPanel.GetComponentInChildren<TMP_InputField>(true);
            if (questionField == null) return;
        }
        bool typing = keyboardT != null && keyboardT.gameObject.activeInHierarchy;
        string q = questionField.text;
        if (q != lastQuestion) { lastQuestion = q; questionShownAt = Time.time; }
        if (!typing && !string.IsNullOrEmpty(q) && Time.time - questionShownAt > clearQuestionAfter)
        {
            questionField.text = "";
            lastQuestion = "";
        }
    }

    void SnapExtinguishersHome()
    {
        if (exts == null) return;
        for (int i = 0; i < exts.Length; i++)
        {
            var e = exts[i];
            if (e == null || grabs[i] == null || grabs[i].isSelected) continue;
            var rb = e.GetComponent<Rigidbody>();
            if (rb == null || rb.isKinematic) continue;
            bool neverGrabbed = rb.constraints != RigidbodyConstraints.None;   // Extinguisher.OnGrabbed clears them
            float away = Vector3.Distance(e.transform.position, homePos[i]);
            // Not touched yet but off its bracket (something bumped it): put it straight back on the wall.
            if (neverGrabbed && away > 0.03f) away = 0f;
            if (away > snapDistance) continue;
            rb.linearVelocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;
            rb.isKinematic = true;
            e.transform.SetPositionAndRotation(homePos[i], homeRot[i]);
        }
    }

    // The power strip stays in its first place (same depth, same direction) but slides a little
    // to the right, just past Desk_1's right side, so all its plugs can be seen.
    void MovePowerStripOut()
    {
        var strip = GameObject.Find("Hazard_PowerStrip");
        var d1 = GameObject.Find("Desk_1");
        if (strip == null || d1 == null) return;
        Bounds b1 = BoundsOf(d1);
        if (b1.size == Vector3.zero) return;
        strip.transform.localScale = Vector3.one * 0.85f;

        float x = b1.max.x + 0.17f;                            // all 4 plugs just outside the desk
        var d2 = GameObject.Find("Desk_2");
        if (d2 != null)
        {
            Bounds b2 = BoundsOf(d2);
            if (b2.size != Vector3.zero) x = Mathf.Min(x, (b1.max.x + b2.min.x) * 0.5f);   // stay out of Desk_2
        }
        Vector3 p = strip.transform.position;
        p.x = x;
        strip.transform.position = p;
        AddFloorSocket(strip.transform);
    }

    // Replace the two short cables (they ended in the air) with one cord going into a floor socket,
    // like the floor boxes in real offices.
    void AddFloorSocket(Transform strip)
    {
        Material cordMat = null, boxMat = null;
        foreach (var n in new[] { "Cable_1", "Cable_2" })
        {
            var c = strip.Find(n);
            if (c == null) continue;
            var r = c.GetComponent<Renderer>();
            if (r != null && cordMat == null) cordMat = r.sharedMaterial;
            c.gameObject.SetActive(false);
        }
        var body = strip.Find("Strip_Body");
        if (body != null && body.GetComponent<Renderer>() != null) boxMat = body.GetComponent<Renderer>().sharedMaterial;

        Material plateMat = Tinted(boxMat, new Color(0.55f, 0.56f, 0.58f));   // brushed-metal grey
        Material darkMat = Tinted(boxMat, new Color(0.12f, 0.12f, 0.13f));    // socket holes and plug
        Material coverMat = Tinted(boxMat, new Color(0.80f, 0.80f, 0.78f));   // off-white cover

        // Floor box behind the strip (toward the wall), with its lid flipped OPEN so the socket shows:
        // a metal plate, a dark open socket area with two holes, the strip's plug pushed in,
        // and the off-white lid standing up at the back.
        Vector3 S = new Vector3(0.10f, 0f, 0.32f);   // strip's local space
        Part(strip, "FloorSocket_Plate", S + new Vector3(0f, 0.003f, 0f), new Vector3(0.13f, 0.006f, 0.13f), plateMat, Quaternion.identity);
        Part(strip, "FloorSocket_Opening", S + new Vector3(0f, 0.0065f, -0.005f), new Vector3(0.09f, 0.002f, 0.08f), darkMat, Quaternion.identity);
        Part(strip, "FloorSocket_Face", S + new Vector3(0.022f, 0.009f, -0.005f), new Vector3(0.036f, 0.004f, 0.036f), coverMat, Quaternion.identity);
        Part(strip, "FloorSocket_Hole1", S + new Vector3(0.015f, 0.0112f, -0.005f), new Vector3(0.006f, 0.001f, 0.006f), darkMat, Quaternion.identity);
        Part(strip, "FloorSocket_Hole2", S + new Vector3(0.029f, 0.0112f, -0.005f), new Vector3(0.006f, 0.001f, 0.006f), darkMat, Quaternion.identity);
        Part(strip, "FloorSocket_Plug", S + new Vector3(-0.022f, 0.016f, -0.005f), new Vector3(0.028f, 0.02f, 0.028f), darkMat, Quaternion.identity);
        // the lid: hinged at the back edge, tilted open 75 degrees
        Part(strip, "FloorSocket_Lid", S + new Vector3(0f, 0.04f, 0.052f), new Vector3(0.12f, 0.005f, 0.075f), coverMat,
             Quaternion.Euler(-75f, 0f, 0f));

        // The cord leaves the end of the strip, bends once on the floor, and goes into the plug.
        Vector3 A = new Vector3(0.20f, 0.006f, 0f);
        Vector3 B = new Vector3(0.17f, 0.006f, 0.15f);
        Vector3 C = S + new Vector3(-0.022f, 0.012f, -0.02f);
        Cord(strip, "Cord_1", A, B, cordMat);
        Cord(strip, "Cord_2", B, C, cordMat);
    }

    static Material Tinted(Material source, Color c)
    {
        if (source == null) return null;
        var m = new Material(source);
        m.color = c;
        return m;
    }

    static void Cord(Transform parent, string name, Vector3 from, Vector3 to, Material mat)
    {
        Vector3 d = to - from;
        // a little longer than the gap so the two pieces overlap at the bend
        Part(parent, name, (from + to) * 0.5f, new Vector3(0.011f, 0.011f, d.magnitude + 0.01f), mat,
             Quaternion.LookRotation(d.normalized, Vector3.up));
    }

    static GameObject Part(Transform parent, string name, Vector3 localPos, Vector3 size, Material mat, Quaternion localRot)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = name;
        Destroy(go.GetComponent<Collider>());   // keep pointing at the hazard working as before
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        go.transform.localRotation = localRot;
        go.transform.localScale = size;
        if (mat != null) go.GetComponent<Renderer>().sharedMaterial = mat;
        return go;
    }

    static Bounds BoundsOf(GameObject go)
    {
        var rends = go.GetComponentsInChildren<Renderer>();
        if (rends.Length == 0) return new Bounds();
        Bounds b = rends[0].bounds;
        foreach (var r in rends) b.Encapsulate(r.bounds);
        return b;
    }

    // The typing keyboard always faces the trainee, tilted back so it is easier to type on.
    Transform keyboardT;
    float nextKeyboardSearch;
    void TiltKeyboard()
    {
        if (head == null) return;
        if (keyboardT == null && Time.time > nextKeyboardSearch)
        {
            nextKeyboardSearch = Time.time + 2f;
            foreach (var mb in FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (mb.GetType().Name == "XRKeyboard") { keyboardT = mb.transform; break; }
        }
        if (keyboardT == null || !keyboardT.gameObject.activeInHierarchy) return;
        Vector3 f = keyboardT.position - head.position;
        f.y = 0f;
        if (f.sqrMagnitude < 0.0001f) return;
        keyboardT.rotation = Quaternion.LookRotation(f.normalized, Vector3.up) * Quaternion.Euler(keyboardTilt + 15f, 0f, 0f);
    }

    // ---------- 2. Exit B cannot be used ----------
    void BlockExitB()
    {
        var exitB = GameObject.Find("Exit_B");
        if (exitB == null) return;
        exitBPos = exitB.transform.position;
        var wall = new GameObject("ExitB_Blocker");
        wall.transform.SetParent(exitB.transform, false);
        wall.transform.localPosition = new Vector3(0f, 1.3f, 0f);
        var box = wall.AddComponent<BoxCollider>();
        box.size = new Vector3(1.6f, 2.6f, 0.3f);   // across the whole doorway
    }

    // The green EXIT sign above Exit B stays as it is. A separate red "DO NOT USE" board
    // appears across the doorway (at eye height) when the evacuation starts.
    GameObject doNotUse;
    void BuildDoNotUseSign()
    {
        var exitB = GameObject.Find("Exit_B");
        if (exitB == null) return;
        doNotUse = new GameObject("DoNotUse_Sign");
        doNotUse.transform.SetParent(exitB.transform, false);
        doNotUse.transform.localPosition = new Vector3(0f, 1.55f, -0.15f);   // local -z faces into the room

        Material baseMat = null;
        var sr = GameObject.Find("ExitSign_B");
        if (sr != null && sr.GetComponentInChildren<MeshRenderer>() != null) baseMat = sr.GetComponentInChildren<MeshRenderer>().sharedMaterial;
        Part(doNotUse.transform, "Board", Vector3.zero, new Vector3(1.0f, 0.30f, 0.02f), Tinted(baseMat, new Color(0.85f, 0.06f, 0.05f)), Quaternion.identity);
        Part(doNotUse.transform, "Border", new Vector3(0f, 0f, 0.004f), new Vector3(1.06f, 0.36f, 0.02f), Tinted(baseMat, Color.white), Quaternion.identity);

        var textGo = new GameObject("Text");
        textGo.transform.SetParent(doNotUse.transform, false);
        textGo.transform.localPosition = new Vector3(0f, 0f, -0.012f);
        var t = textGo.AddComponent<TextMeshPro>();
        t.rectTransform.sizeDelta = new Vector2(0.95f, 0.26f);
        t.text = "<b>DO NOT USE</b>";
        t.enableAutoSizing = true;
        t.fontSizeMin = 0.1f;
        t.fontSizeMax = 3f;
        t.alignment = TextAlignmentOptions.Center;
        t.color = Color.white;
        doNotUse.SetActive(false);
    }

    void MakeExitBSignRed()
    {
        if (doNotUse != null) doNotUse.SetActive(true);
    }

    // The alarm's two flashing lights: deeper, stronger red so the flashing is easy to see.
    void StrongerAlarmLights()
    {
        foreach (var n in new[] { "AlarmLight_1", "AlarmLight_2" })
            foreach (var t in FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (t.name != n) continue;
                var l = t.GetComponent<Light>();
                if (l == null) continue;
                l.range *= 1.5f;   // same red and brightness as before, reaches further
            }
    }

    // (not used) A red glow on the wall around the fire alarm call point, blinking while the trainee must press it.
    GameObject alarmGlow;
    Light alarmLight;
    Renderer alarmGlowR;
    void BuildAlarmGlow()
    {
        var cp = GameObject.Find("FireAlarm_CallPoint");
        var body = GameObject.Find("Alarm_Body");
        if (cp == null || body == null) return;
        var mat = body.GetComponent<Renderer>() != null ? body.GetComponent<Renderer>().sharedMaterial : null;
        alarmGlow = new GameObject("Alarm_Glow");
        alarmGlow.transform.SetParent(cp.transform, false);
        alarmGlowR = Part(alarmGlow.transform, "Glow_Plate", new Vector3(0.02f, 0f, 0f), new Vector3(0.01f, 0.40f, 0.40f),
                          Tinted(mat, new Color(1f, 0.1f, 0.05f)), Quaternion.identity).GetComponent<Renderer>();
        var lg = new GameObject("Glow_Light");
        lg.transform.SetParent(alarmGlow.transform, false);
        lg.transform.localPosition = new Vector3(-0.25f, 0f, 0f);   // in front of the wall
        alarmLight = lg.AddComponent<Light>();
        alarmLight.type = LightType.Point;
        alarmLight.color = new Color(1f, 0.1f, 0.05f);
        alarmLight.range = 1.2f;
        alarmGlow.SetActive(false);
    }

    void UpdateAlarmGlow()
    {
        if (alarmGlow == null) return;
        var tm = TrainingManager.Instance;
        bool on = tm != null && tm.CurrentStep == TrainingStep.RaiseAlarm;
        if (alarmGlow.activeSelf != on) alarmGlow.SetActive(on);
        if (!on) return;
        float pulse = 0.5f + 0.5f * Mathf.Sin(Time.time * 7f);        // about 1 blink per second
        if (alarmGlowR != null) alarmGlowR.material.color = Color.Lerp(new Color(0.35f, 0f, 0f), new Color(1f, 0.15f, 0.05f), pulse);
        if (alarmLight != null) alarmLight.intensity = Mathf.Lerp(0.3f, 3f, pulse);
    }

    // The green highlight discs were solid and covered the hazards (the power outlet).
    // Replace each with a thin green outline ring, so the hazard inside stays visible.
    void MakeHighlightOutlines()
    {
        foreach (var t in FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (t.name != "HighlightRing") continue;
            var rr = t.GetComponent<Renderer>();
            if (rr == null || !rr.enabled) continue;
            Material m = rr.sharedMaterial;
            rr.enabled = false;
            const int n = 28;
            float seg = 2f * Mathf.PI * 0.5f / n * 1.08f;
            for (int i = 0; i < n; i++)
            {
                float ang = i * 360f / n;
                Vector3 pos = Quaternion.Euler(0f, ang, 0f) * new Vector3(0f, 0f, 0.5f);
                Part(t, "Outline_" + i, pos, new Vector3(seg, 1f, 0.045f), m, Quaternion.Euler(0f, ang, 0f));
            }
        }
    }

    // ---------- 3. Smoke, warnings, staying low ----------
    void Update()
    {
        var tm = TrainingManager.Instance;
        if (tm == null) return;

        FadeHudNearAIPanel();
        TiltKeyboard();
        ClearOldQuestion();
        CheckOutOfExtinguishers();
        SnapExtinguishersHome();
        BurnPapers();

        if (tm.CurrentStep != lastStep)
        {
            lastStep = tm.CurrentStep;
            if (lastStep == TrainingStep.RaiseAlarm)
            {
                // Inspection is over: the kettle's hazard box must not stop the spray from reaching the fire.
                var kettle = GameObject.Find("Hazard_Kettle");
                if (kettle != null)
                    foreach (var c in kettle.GetComponents<Collider>()) c.enabled = false;
                    // Smoke starts collecting under the ceiling as soon as the fire starts (light haze at first).
                    StartRoomSmoke();
                    RenderSettings.fog = true;
                    currentDensity = 0.06f;
                    RenderSettings.fogDensity = currentDensity;
            }
            if (lastStep == TrainingStep.Evacuate)
            {
                evacuateStart = Time.time;
                warningsShown = 0;
                praisedLow = false;
                RenderSettings.fog = true;
                exitBWarned = false;
                wasOutside = false;
                outsideMsgUntil = -1f;
                StartRoomSmoke();
            }
            else if (lastStep == TrainingStep.Report)
            {
                RenderSettings.fog = false;
                if (roomSmoke != null) roomSmoke.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            }
        }

        if (tm.CurrentStep != TrainingStep.Evacuate || evacuateStart < 0f) return;
        if (tm.AtAssembly) { RenderSettings.fogDensity = 0f; return; }   // safe at the assembly point (the quiz is open): no more smoke warnings
        float t = Time.time - evacuateStart;

        // Smoke grows over time inside the room, is thinner near the floor, and almost gone outside.
        float fill = Mathf.Clamp01(t / secondsToFill);
        float target = maxSmokeDensity * fill;
        if (t > warning3) target *= endSmokeBoost;   // the end: the room is really thick
        if (roomSmoke != null)
        {
            var em = roomSmoke.emission;
            em.rateOverTime = 2f + 22f * fill;
            var sh = roomSmoke.shape;                  // the smoke layer comes down from the ceiling
            float thick = Mathf.Lerp(0.4f, 1.8f, fill);
            sh.scale = new Vector3(7.4f, thick, 5.4f);
            sh.position = new Vector3(0f, 3.0f - thick * 0.5f, 0f);
        }
        if (head != null)
        {
            bool inRoom = RoomArea.Contains(head.position);
            standingHead = Mathf.Max(standingHead, head.position.y);
            // "Low" = clearly lower than the trainee's own standing height (works for short and tall people).
            bool low = head.position.y < lowHeadHeight || head.position.y < standingHead * 0.75f;
            isLow = inRoom && low;
            if (!inRoom) target = 0.02f;
            else if (low) target *= lowSmokeFactor;

            // Praise in a green box with the ding: it replaces any red warning on screen.
            // Can praise again if the trainee stands up and goes low again later.
            if (isLow && !praisedLow && t > 3f)
            {
                praisedLow = true;
                lastDanger = t;   // no "still in the smoke" reminder right after the praise
                tm.ui.ShowFeedback(true, "Good job staying low! The air is cleaner near the floor. Now keep low and get out through Exit A.");
            }
            if (!low && praisedLow && head.position.y > standingHead * 0.9f) praisedLow = false;
        }
        currentDensity = Mathf.MoveTowards(currentDensity, target, 0.2f * Time.deltaTime);
        RenderSettings.fogDensity = currentDensity;

        // Outside (past Exit A, same line as the daylight in EmergencyLighting) or back inside?
        bool outside = head != null && head.position.x > 4.3f;
        if (outside != wasOutside)
        {
            wasOutside = outside;
            if (tm.ui.instructionsPanel != null) tm.ui.instructionsPanel.SetActive(!outside);
            if (outside)
            {
                VoiceGuide.StopAll();                       // no more smoke warnings in the ear
                tm.ui.ShowFeedback(true, OutsideMessage);   // the green box; it hides itself after a few seconds
                VoiceGuide.SayLine(OutsideMessage, true);
                outsideMsgUntil = Time.time + 7f;
            }
            else
            {
                outsideMsgUntil = -1f;
                if (tm.ui.feedbackPanel != null) tm.ui.feedbackPanel.SetActive(false);
            }
        }
        if (outsideMsgUntil > 0f && Time.time > outsideMsgUntil)
        {
            outsideMsgUntil = -1f;
            if (outside && tm.ui.feedbackPanel != null) tm.ui.feedbackPanel.SetActive(false);
        }
        if (outside) return;   // safe from the smoke: the warnings below wait until the trainee goes back in

        // After 4 s (so the "fire is out" message can be read first): Exit B warning.
        if (!exitBWarned && t > 4f)
        {
            exitBWarned = true;
            tm.ui.ShowWarning("Boxes are blocking Exit B: DO NOT USE it. Leave through Exit A and stay low under the smoke.");
        }

        // Only if the trainee walks toward Exit B: remind them it is blocked (at most every 8 s).
        if (exitBWarned && head != null && exitBPos.HasValue && t - lastExitBNear > 8f)
        {
            Vector3 d = head.position - exitBPos.Value; d.y = 0f;
            if (d.magnitude < 2f)
            {
                lastExitBNear = t;
                tm.ui.ShowWarning("Boxes are blocking Exit B. Turn around and leave through Exit A.");
            }
        }

        // Warnings if the trainee is slow.
        if (warningsShown == 0 && t > warning1)
        {
            warningsShown = 1;
            tm.ui.ShowWarning("Smoke is filling the room. Get out NOW through Exit A!");
        }
        else if (warningsShown == 1 && t > warning2)
        {
            warningsShown = 2;
            tm.ui.ShowWarning("The smoke is getting thick. Stay low and leave now, or you could pass out!");
        }
        else if (warningsShown == 2 && t > warning3)
        {
            warningsShown = 3;
            lastDanger = t;
            tm.RecordMistake("Took too long to evacuate");
            tm.ui.ShowWarning("DANGER! You stayed too long. Smoke this thick can kill you in minutes. GET OUT NOW through Exit A!");
        }
        else if (warningsShown == 3 && t - lastDanger > 10f && !isLow && head != null && RoomArea.Contains(head.position))
        {
            lastDanger = t;   // keep reminding every 10 s while still inside the smoky room
            tm.ui.ShowWarning("You are still in the smoke! Smoke can kill you in minutes. Stay low and GET OUT through Exit A!");
        }
    }

    // Grey smoke clouds that build up under the ceiling and slowly come down.
    void StartRoomSmoke()
    {
        if (roomSmoke != null) { roomSmoke.Play(); return; }
        var go = new GameObject("RoomSmoke");
        go.transform.position = Vector3.zero;
        roomSmoke = go.AddComponent<ParticleSystem>();
        roomSmoke.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var main = roomSmoke.main;
        main.loop = true;
        main.duration = 10f;
        main.startLifetime = new ParticleSystem.MinMaxCurve(10f, 16f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.02f, 0.08f);
        main.startSize = new ParticleSystem.MinMaxCurve(1.4f, 2.4f);
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        main.startColor = new Color(smokeColor.r, smokeColor.g, smokeColor.b, 0.35f);
        main.maxParticles = maxSmokeClouds;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.gravityModifier = -0.002f;

        var em = roomSmoke.emission;
        em.rateOverTime = 2f;

        var sh = roomSmoke.shape;
        sh.shapeType = ParticleSystemShapeType.Box;
        sh.scale = new Vector3(7.4f, 0.4f, 5.4f);
        sh.position = new Vector3(0f, 2.8f, 0f);

        var col = roomSmoke.colorOverLifetime;   // fade in and out softly
        col.enabled = true;
        var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                  new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.25f),
                          new GradientAlphaKey(1f, 0.8f), new GradientAlphaKey(0f, 1f) });
        col.color = g;

        var rot = roomSmoke.rotationOverLifetime;
        rot.enabled = true;
        rot.z = new ParticleSystem.MinMaxCurve(-0.15f, 0.15f);

        // Use the same material as the fire's smoke so it works in the headset build.
        var rend = go.GetComponent<ParticleSystemRenderer>();
        Material mat = smokeMat;
        if (mat == null)
        {
            var sh2 = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (sh2 != null) mat = new Material(sh2);
        }
        if (mat != null) rend.sharedMaterial = mat;
        rend.sortingFudge = 10f;
        roomSmoke.Play();
    }

    void OnDestroy()
    {
        RenderSettings.fog = false;
    }
}
