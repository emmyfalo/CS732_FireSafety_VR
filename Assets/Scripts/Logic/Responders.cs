using System.Collections.Generic;
using UnityEngine;

// Outside, near the assembly point (feature/realism branch): a fire truck with flashing lights and a few
// people who already left the building (one in a thobe and shemagh, one on the phone, one pointing at the
// building) plus a firefighter next to the truck. All built from simple shapes at runtime, no colliders.
// They appear when the evacuation starts (before that the trainee is inside and they would not be there yet).
public class Responders : MonoBehaviour
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Install()
    {
        AddToScene();
        UnityEngine.SceneManagement.SceneManager.sceneLoaded += (scene, mode) => AddToScene();
    }

    static void AddToScene()
    {
        if (FindAnyObjectByType<Responders>() == null && GameObject.Find("AssemblyPoint") != null)
            new GameObject("Responders").AddComponent<Responders>();
    }

    Transform root;
    Material baseMat;
    readonly List<Renderer> redLights = new List<Renderer>(), blueLights = new List<Renderer>();
    Material redOn, redOff, blueOn, blueOff;
    readonly List<Person> people = new List<Person>();

    class Person
    {
        public Transform body, armR, head;
        public float phase;
        public string pose;   // "idle", "phone", "point", "fire"
    }

    void Start()
    {
        var ap = GameObject.Find("AssemblyPoint");
        baseMat = SafetyOfficer.FindLitMaterial();
        if (ap == null || baseMat == null) { enabled = false; return; }
        Vector3 a = ap.transform.position; a.y = 0f;

        root = new GameObject("Responders_Visual").transform;
        root.SetParent(transform, false);

        // The truck stands on the plaza, to the side of the assembly point, its side facing the trainee.
        FireTruck(a + new Vector3(5.5f, 0f, -2.6f), Quaternion.Euler(0f, 180f, 0f));   // long side facing the trainee

        // Bystanders (looking back at the office) and a firefighter by the truck.
        var thobe = Mat(new Color(0.95f, 0.95f, 0.93f));
        AddPerson(a + new Vector3(-1.2f, 0f, 2.1f), "idle", Mat(new Color(0.20f, 0.35f, 0.60f)), Mat(new Color(0.18f, 0.18f, 0.22f)), new Color(0.72f, 0.53f, 0.40f), false);
        AddPerson(a + new Vector3(-0.5f, 0f, 2.7f), "phone", thobe, thobe, new Color(0.62f, 0.45f, 0.33f), true);
        AddPerson(a + new Vector3(1.7f, 0f, 2.4f), "point", Mat(new Color(0.55f, 0.20f, 0.25f)), Mat(new Color(0.25f, 0.22f, 0.20f)), new Color(0.80f, 0.62f, 0.48f), false);
        AddPerson(a + new Vector3(2.3f, 0f, -0.2f), "idle", Mat(new Color(0.30f, 0.50f, 0.35f)), Mat(new Color(0.20f, 0.20f, 0.24f)), new Color(0.55f, 0.40f, 0.30f), false);
        AddPerson(a + new Vector3(3.4f, 0f, -1.0f), "fire", Mat(new Color(0.55f, 0.47f, 0.30f)), Mat(new Color(0.55f, 0.47f, 0.30f)), new Color(0.70f, 0.52f, 0.40f), false);

        root.gameObject.SetActive(false);
    }

    void Update()
    {
        var tm = TrainingManager.Instance;
        bool show = tm != null && tm.CurrentStep >= TrainingStep.Evacuate;
        if (root.gameObject.activeSelf != show) root.gameObject.SetActive(show);
        if (!show) return;

        // Red and blue lights take turns, three quick flashes each.
        float t = Time.time * 6f;
        bool redPhase = Mathf.FloorToInt(t / 3f) % 2 == 0;
        bool flash = Mathf.FloorToInt(t) % 3 != 2 && (t % 1f) < 0.6f;
        foreach (var r in redLights) r.sharedMaterial = redPhase && flash ? redOn : redOff;
        foreach (var r in blueLights) r.sharedMaterial = !redPhase && flash ? blueOn : blueOff;

        // People: a little sway, the phone hand up, the pointing arm out, the firefighter turning his head.
        var cam = Camera.main;
        foreach (var p in people)
        {
            float s = Mathf.Sin(Time.time * 1.3f + p.phase);
            p.body.localRotation = Quaternion.Euler(0f, 0f, s * 1.5f);
            if (p.pose == "fire") p.head.localRotation = Quaternion.Euler(0f, Mathf.Sin(Time.time * 0.5f + p.phase) * 35f, 0f);
            else if (cam != null && p.pose == "idle")
            {
                // glance at the trainee now and then
                float look = Mathf.Clamp01(Mathf.Sin(Time.time * 0.4f + p.phase) * 2f);
                Vector3 d = p.head.InverseTransformPoint(cam.transform.position); d.y = 0f;
                float yaw = Mathf.Clamp(Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg, -60f, 60f);
                p.head.localRotation = Quaternion.Euler(0f, yaw * look, 0f);
            }
        }
    }

    // ---------- Fire truck (about 8 m long) ----------
    void FireTruck(Vector3 pos, Quaternion rot)
    {
        var truck = new GameObject("FireTruck").transform;
        truck.SetParent(root, false);
        truck.position = pos; truck.rotation = rot;

        var red = Mat(new Color(0.75f, 0.08f, 0.07f));
        var white = Mat(new Color(0.92f, 0.92f, 0.90f));
        var dark = Mat(new Color(0.10f, 0.10f, 0.11f));
        var chrome = Mat(new Color(0.70f, 0.72f, 0.74f));
        var glass = Mat(new Color(0.15f, 0.22f, 0.30f));
        var yellow = Mat(new Color(0.95f, 0.75f, 0.10f));

        // z = forward (the cab is at +z)
        P(PrimitiveType.Cube, truck, "Body", new Vector3(0f, 1.55f, -0.9f), new Vector3(2.4f, 2.1f, 5.6f), red);
        P(PrimitiveType.Cube, truck, "Cab", new Vector3(0f, 1.45f, 2.75f), new Vector3(2.4f, 1.9f, 1.9f), red);
        P(PrimitiveType.Cube, truck, "Cab_Roof", new Vector3(0f, 2.43f, 2.65f), new Vector3(2.3f, 0.08f, 1.7f), white);
        P(PrimitiveType.Cube, truck, "Windshield", new Vector3(0f, 1.9f, 3.71f), new Vector3(2.1f, 0.8f, 0.02f), glass);
        P(PrimitiveType.Cube, truck, "Win_L", new Vector3(-1.21f, 1.9f, 2.9f), new Vector3(0.02f, 0.7f, 1.1f), glass);
        P(PrimitiveType.Cube, truck, "Win_R", new Vector3(1.21f, 1.9f, 2.9f), new Vector3(0.02f, 0.7f, 1.1f), glass);
        P(PrimitiveType.Cube, truck, "Bumper", new Vector3(0f, 0.55f, 3.75f), new Vector3(2.45f, 0.3f, 0.15f), chrome);
        P(PrimitiveType.Cube, truck, "Grille", new Vector3(0f, 0.95f, 3.71f), new Vector3(1.2f, 0.45f, 0.02f), chrome);
        P(PrimitiveType.Cube, truck, "Headlight_L", new Vector3(-0.85f, 0.95f, 3.72f), new Vector3(0.3f, 0.2f, 0.02f), yellow);
        P(PrimitiveType.Cube, truck, "Headlight_R", new Vector3(0.85f, 0.95f, 3.72f), new Vector3(0.3f, 0.2f, 0.02f), yellow);
        P(PrimitiveType.Cube, truck, "Chassis", new Vector3(0f, 0.55f, 0.2f), new Vector3(2.2f, 0.35f, 7.6f), dark);

        // white stripes and roller doors along both sides
        foreach (float x in new[] { -1.21f, 1.21f })
        {
            P(PrimitiveType.Cube, truck, "Stripe", new Vector3(x, 1.05f, 0.4f), new Vector3(0.02f, 0.12f, 8.0f), white);
            for (int i = 0; i < 3; i++)
                P(PrimitiveType.Cube, truck, "Locker", new Vector3(x * 1.005f, 1.8f, -2.9f + i * 1.65f), new Vector3(0.02f, 1.1f, 1.45f), Mat(new Color(0.80f, 0.80f, 0.82f)));
        }

        // ladder on the roof
        for (int s = -1; s <= 1; s += 2)
            P(PrimitiveType.Cube, truck, "Ladder_Rail", new Vector3(s * 0.4f, 2.72f, -0.6f), new Vector3(0.06f, 0.08f, 6.2f), chrome);
        for (int i = 0; i < 12; i++)
            P(PrimitiveType.Cube, truck, "Ladder_Rung", new Vector3(0f, 2.72f, -3.5f + i * 0.52f), new Vector3(0.8f, 0.04f, 0.04f), chrome);
        P(PrimitiveType.Cube, truck, "Ladder_Base", new Vector3(0f, 2.66f, -3.4f), new Vector3(0.9f, 0.12f, 0.4f), dark);

        // hose reel at the back
        P(PrimitiveType.Cylinder, truck, "HoseReel", new Vector3(0f, 1.3f, -3.75f), new Vector3(0.9f, 0.08f, 0.9f), yellow).transform.localRotation = Quaternion.Euler(90f, 0f, 0f);

        // wheels
        foreach (float z in new[] { 2.6f, -1.2f, -2.6f })
            foreach (float x in new[] { -1.15f, 1.15f })
            {
                var w = P(PrimitiveType.Cylinder, truck, "Wheel", new Vector3(x, 0.5f, z), new Vector3(1.0f, 0.18f, 1.0f), dark);
                w.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
                var hub = P(PrimitiveType.Cylinder, truck, "Hub", new Vector3(x * 1.09f, 0.5f, z), new Vector3(0.45f, 0.02f, 0.45f), chrome);
                hub.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
            }

        // light bar on the cab roof + flashers at the corners (red and blue take turns)
        redOff = Mat(new Color(0.35f, 0.05f, 0.05f)); blueOff = Mat(new Color(0.05f, 0.08f, 0.35f));
        redOn = Glow(new Color(1f, 0.1f, 0.08f)); blueOn = Glow(new Color(0.15f, 0.35f, 1f));
        P(PrimitiveType.Cube, truck, "LightBar_Base", new Vector3(0f, 2.5f, 2.9f), new Vector3(1.9f, 0.06f, 0.35f), dark);
        for (int i = 0; i < 4; i++)
        {
            var l = P(PrimitiveType.Cube, truck, "LightBar", new Vector3(-0.72f + i * 0.48f, 2.62f, 2.9f), new Vector3(0.42f, 0.16f, 0.3f), i < 2 ? redOff : blueOff);
            (i < 2 ? redLights : blueLights).Add(l.GetComponent<Renderer>());
        }
        foreach (var c in new[] { new Vector3(-1.1f, 2.68f, -3.6f), new Vector3(1.1f, 2.68f, -3.6f), new Vector3(-1.1f, 1.0f, 3.76f), new Vector3(1.1f, 1.0f, 3.76f) })
        {
            bool isRed = c.x < 0f;
            var l = P(PrimitiveType.Sphere, truck, "Flasher", c, Vector3.one * 0.22f, isRed ? redOff : blueOff);
            (isRed ? redLights : blueLights).Add(l.GetComponent<Renderer>());
        }

        // "998" and the Civil Defense colours on the doors
        foreach (float x in new[] { -1.225f, 1.225f })
        {
            var label = new GameObject("DoorLabel");
            label.transform.SetParent(truck, false);
            label.transform.localPosition = new Vector3(x, 1.25f, 2.75f);
            label.transform.localRotation = Quaternion.Euler(0f, x < 0f ? 90f : -90f, 0f);
            var t = label.AddComponent<TMPro.TextMeshPro>();
            t.text = "998";
            t.fontSize = 4f;
            t.fontStyle = TMPro.FontStyles.Bold;
            t.color = Color.white;
            t.alignment = TMPro.TextAlignmentOptions.Center;
            t.textWrappingMode = TMPro.TextWrappingModes.NoWrap;
            t.rectTransform.sizeDelta = new Vector2(1.4f, 0.5f);
        }
    }

    // ---------- People ----------
    void AddPerson(Vector3 pos, string pose, Material top, Material legs, Color skinColor, bool thobe)
    {
        var skin = Mat(skinColor);
        var hair = Mat(new Color(0.10f, 0.08f, 0.07f));
        var p = new Person { pose = pose, phase = pos.x * 1.7f + pos.z };

        var go = new GameObject("Person_" + pose);
        go.transform.SetParent(root, false);
        go.transform.position = pos;
        // face the office (the firefighter faces it too)
        Vector3 toOffice = new Vector3(-pos.x, 0f, -pos.z);
        go.transform.rotation = Quaternion.LookRotation(toOffice.normalized) * Quaternion.Euler(0f, Random.Range(-20f, 20f), 0f);

        p.body = new GameObject("Body").transform;
        p.body.SetParent(go.transform, false);

        if (thobe)
            P(PrimitiveType.Cylinder, p.body, "Thobe", new Vector3(0f, 0.72f, 0f), new Vector3(0.36f, 0.72f, 0.3f), top);
        else
        {
            P(PrimitiveType.Capsule, p.body, "Leg_L", new Vector3(-0.09f, 0.42f, 0f), new Vector3(0.13f, 0.42f, 0.13f), legs);
            P(PrimitiveType.Capsule, p.body, "Leg_R", new Vector3(0.09f, 0.42f, 0f), new Vector3(0.13f, 0.42f, 0.13f), legs);
        }
        P(PrimitiveType.Capsule, p.body, "Torso", new Vector3(0f, 1.18f, 0f), new Vector3(0.38f, 0.33f, 0.24f), top);

        if (pose == "fire")
        {
            var reflect = Mat(new Color(0.85f, 0.85f, 0.2f));
            P(PrimitiveType.Cube, p.body, "Reflect_1", new Vector3(0f, 1.05f, 0f), new Vector3(0.39f, 0.05f, 0.25f), reflect);
            P(PrimitiveType.Cube, p.body, "Reflect_2", new Vector3(0f, 0.55f, 0f), new Vector3(0.3f, 0.05f, 0.18f), reflect);
        }

        // arms
        var armL = Arm(p.body, new Vector3(-0.23f, 1.42f, 0f), top, skin);
        p.armR = Arm(p.body, new Vector3(0.23f, 1.42f, 0f), top, skin);
        if (pose == "phone") p.armR.localRotation = Quaternion.Euler(-150f, 0f, 25f);       // phone at the ear
        else if (pose == "point") p.armR.localRotation = Quaternion.Euler(-85f, -10f, 0f);  // pointing at the building
        else armL.localRotation = Quaternion.Euler(0f, 0f, -5f);

        // head
        P(PrimitiveType.Cylinder, p.body, "Neck", new Vector3(0f, 1.52f, 0f), new Vector3(0.08f, 0.05f, 0.08f), skin);
        p.head = new GameObject("Head").transform;
        p.head.SetParent(p.body, false);
        p.head.localPosition = new Vector3(0f, 1.56f, 0f);
        P(PrimitiveType.Sphere, p.head, "Face", new Vector3(0f, 0.11f, 0f), new Vector3(0.2f, 0.24f, 0.22f), skin);
        P(PrimitiveType.Sphere, p.head, "Eye_L", new Vector3(-0.04f, 0.13f, 0.1f), Vector3.one * 0.022f, hair);
        P(PrimitiveType.Sphere, p.head, "Eye_R", new Vector3(0.04f, 0.13f, 0.1f), Vector3.one * 0.022f, hair);

        if (thobe)
        {
            // shemagh (red and white) with the black agal
            var shemagh = Mat(new Color(0.85f, 0.22f, 0.22f));
            P(PrimitiveType.Sphere, p.head, "Shemagh", new Vector3(0f, 0.15f, -0.02f), new Vector3(0.23f, 0.21f, 0.24f), shemagh);
            P(PrimitiveType.Cube, p.head, "Shemagh_Back", new Vector3(0f, 0.0f, -0.08f), new Vector3(0.3f, 0.3f, 0.06f), shemagh);
            P(PrimitiveType.Cylinder, p.head, "Agal", new Vector3(0f, 0.22f, -0.01f), new Vector3(0.22f, 0.015f, 0.23f), hair);
        }
        else if (pose == "fire")
        {
            var helmet = Mat(new Color(0.95f, 0.80f, 0.15f));
            P(PrimitiveType.Sphere, p.head, "Helmet", new Vector3(0f, 0.19f, -0.01f), new Vector3(0.25f, 0.17f, 0.27f), helmet);
            P(PrimitiveType.Cylinder, p.head, "Helmet_Brim", new Vector3(0f, 0.17f, -0.03f), new Vector3(0.3f, 0.006f, 0.34f), helmet);
        }
        else
            P(PrimitiveType.Sphere, p.head, "Hair", new Vector3(0f, 0.15f, -0.015f), new Vector3(0.21f, 0.19f, 0.22f), hair);

        if (pose == "phone")
            P(PrimitiveType.Cube, p.armR, "Phone", new Vector3(0f, -0.58f, 0.04f), new Vector3(0.05f, 0.1f, 0.012f), hair);

        people.Add(p);
    }

    Transform Arm(Transform body, Vector3 shoulder, Material sleeve, Material skin)
    {
        var pivot = new GameObject("Arm").transform;
        pivot.SetParent(body, false);
        pivot.localPosition = shoulder;
        P(PrimitiveType.Capsule, pivot, "Upper", new Vector3(0f, -0.2f, 0f), new Vector3(0.1f, 0.2f, 0.1f), sleeve);
        P(PrimitiveType.Capsule, pivot, "Lower", new Vector3(0f, -0.44f, 0f), new Vector3(0.085f, 0.13f, 0.085f), skin);
        return pivot;
    }

    // ---------- helpers ----------
    static GameObject P(PrimitiveType type, Transform parent, string name, Vector3 pos, Vector3 scale, Material mat)
        => SafetyOfficer.P(type, parent, name, pos, scale, mat);

    readonly Dictionary<Color, Material> mats = new Dictionary<Color, Material>();
    Material Mat(Color c)
    {
        if (mats.TryGetValue(c, out var m)) return m;
        m = SafetyOfficer.Tint(baseMat, c);
        mats[c] = m;
        return m;
    }

    Material Glow(Color c)
    {
        var m = SafetyOfficer.Tint(baseMat, c);
        if (m != null && m.HasProperty("_EmissionColor"))
        {
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", c * 3f);
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
        }
        return m;
    }
}
