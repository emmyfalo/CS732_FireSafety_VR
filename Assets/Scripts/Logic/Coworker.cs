using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using TMPro;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

// A coworker who sits at his desk with headphones on and does NOT hear the alarm (feature/realism branch).
// "Alert others" becomes a scored step: point at him and press Grip to warn him. He then takes off his
// headphones, stands up and walks out through Exit A to the assembly point (finding his own way around the desks).
// If the trainee reaches the assembly point without warning him, it is a mistake in the report.
public class Coworker : MonoBehaviour
{
    public static bool Present { get; private set; }
    public static bool Warned { get; private set; }
    static float warnedAfter = -1f;
    TextMeshPro marker;
    float helpHintAt = -1f;

    public const string WarnedMessage = "Good! Your coworker had headphones on and could not hear the alarm. He is leaving now.";
    public const string RemindMessage = "Your coworker is still at his desk with his headphones on. He did not hear the alarm.";
    public const string HelpOthersHint = "Not everyone may have heard the alarm. If it is safe, help others get out too.";
    public const string MissedMistake = "Did not warn the coworker with headphones";

    public static string ReportResult => Warned ? $"Warned ({warnedAfter:0} s after the fire started)" : "Not warned";

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Install()
    {
        AddToScene();
        UnityEngine.SceneManagement.SceneManager.sceneLoaded += (scene, mode) => AddToScene();
    }

    static void AddToScene()
    {
        Present = false; Warned = false; warnedAfter = -1f;
        if (FindAnyObjectByType<Coworker>() == null)
            new GameObject("Coworker").AddComponent<Coworker>();
    }

    // ---------- Body ----------
    Transform pelvis, head, headphones, chair;
    Transform thighL, thighR, kneeL, kneeR, shoulderL, shoulderR, elbowL, elbowR;
    CapsuleCollider zone;
    Transform viewer;
    float fireStart = -1f;
    bool reminded, leaving, standing, walking;
    TrainingStep lastStep;

    const float SeatHip = 0.76f, StandHip = 0.93f;

    void Start()
    {
        try { Build(); }
        catch (System.Exception e) { Debug.LogWarning("Coworker: not built: " + e.Message); enabled = false; }
    }

    void Build()
    {
        // His desk: the one with the second laptop (or any laptop).
        Transform laptop = null;
        var named = GameObject.Find("Laptop_Desk2");
        if (named != null) laptop = named.transform;
        if (laptop == null)
            foreach (var t in FindObjectsByType<Transform>(FindObjectsSortMode.None))
                if (t.name.StartsWith("Laptop")) { laptop = t; break; }
        if (laptop == null) { enabled = false; return; }

        // He sits on the empty office chair in the middle (Chair_2), facing the desks.
        // Without that chair: behind the laptop, on the side toward the nearest wall, on a chair of his own.
        var officeChair = GameObject.Find("Chair_2");
        bool ownChair = officeChair == null;
        if (!ownChair)
        {
            // Sit on the scene's chair: the centre of its shape (its pivot is at a corner), facing the desk.
            Bounds cb = new Bounds(officeChair.transform.position, Vector3.zero);
            bool first = true;
            foreach (var r in officeChair.GetComponentsInChildren<Renderer>())
            {
                if (first) { cb = r.bounds; first = false; } else cb.Encapsulate(r.bounds);
            }
            transform.position = new Vector3(cb.center.x, 0f, cb.center.z - 0.05f);
            transform.rotation = Quaternion.LookRotation(Vector3.back);
        }
        else
        {
            Vector3 L = laptop.position; L.y = 0f;
            float north = 3f - L.z, south = L.z + 3f, east = 4f - L.x, west = L.x + 4f;
            float m = Mathf.Min(north, south, east, west);
            Vector3 toWall = m == north ? Vector3.forward : m == south ? Vector3.back : m == east ? Vector3.right : Vector3.left;
            transform.position = L + toWall * 0.6f;
            transform.rotation = Quaternion.LookRotation(-toWall);
        }

        Material lit = SafetyOfficer.FindLitMaterial();
        Material skin = SafetyOfficer.Tint(lit, new Color(0.86f, 0.68f, 0.52f));
        Material shirt = SafetyOfficer.Tint(lit, new Color(0.55f, 0.72f, 0.88f));
        Material pants = SafetyOfficer.Tint(lit, new Color(0.22f, 0.23f, 0.27f));
        Material hair = SafetyOfficer.Tint(lit, new Color(0.12f, 0.09f, 0.07f));
        Material black = SafetyOfficer.Tint(lit, new Color(0.06f, 0.06f, 0.07f));
        Material red = SafetyOfficer.Tint(lit, new Color(0.85f, 0.12f, 0.12f));
        Material chairMat = SafetyOfficer.Tint(lit, new Color(0.15f, 0.15f, 0.17f));

        // Office chair of his own (no colliders), only when the scene's chair was not found.
        chair = new GameObject("Coworker_Chair").transform;
        chair.gameObject.SetActive(ownChair);
        chair.SetParent(transform, false);
        SafetyOfficer.P(PrimitiveType.Cube, chair, "Seat", new Vector3(0f, 0.62f, 0.02f), new Vector3(0.46f, 0.07f, 0.44f), chairMat);
        SafetyOfficer.P(PrimitiveType.Cube, chair, "Back", new Vector3(0f, 0.9f, -0.22f), new Vector3(0.44f, 0.55f, 0.05f), chairMat);
        SafetyOfficer.P(PrimitiveType.Cylinder, chair, "Pole", new Vector3(0f, 0.28f, 0f), new Vector3(0.05f, 0.24f, 0.05f), chairMat);
        SafetyOfficer.P(PrimitiveType.Cylinder, chair, "Base", new Vector3(0f, 0.04f, 0f), new Vector3(0.5f, 0.02f, 0.5f), chairMat);

        pelvis = new GameObject("Pelvis").transform;
        pelvis.SetParent(transform, false);
        pelvis.localPosition = new Vector3(0f, SeatHip, 0f);

        SafetyOfficer.P(PrimitiveType.Capsule, pelvis, "Hips", new Vector3(0f, 0.02f, 0f), new Vector3(0.34f, 0.1f, 0.22f), pants);
        SafetyOfficer.P(PrimitiveType.Capsule, pelvis, "Torso", new Vector3(0f, 0.28f, 0f), new Vector3(0.36f, 0.27f, 0.22f), shirt);
        SafetyOfficer.P(PrimitiveType.Cylinder, pelvis, "Neck", new Vector3(0f, 0.57f, 0f), new Vector3(0.08f, 0.05f, 0.08f), skin);

        head = new GameObject("Head").transform;
        head.SetParent(pelvis, false);
        head.localPosition = new Vector3(0f, 0.6f, 0f);
        SafetyOfficer.P(PrimitiveType.Sphere, head, "Face", new Vector3(0f, 0.11f, 0f), new Vector3(0.2f, 0.24f, 0.22f), skin);
        SafetyOfficer.P(PrimitiveType.Sphere, head, "Hair", new Vector3(0f, 0.15f, -0.015f), new Vector3(0.21f, 0.19f, 0.22f), hair);
        SafetyOfficer.P(PrimitiveType.Sphere, head, "Eye_L", new Vector3(-0.04f, 0.13f, 0.1f), Vector3.one * 0.022f, black);
        SafetyOfficer.P(PrimitiveType.Sphere, head, "Eye_R", new Vector3(0.04f, 0.13f, 0.1f), Vector3.one * 0.022f, black);

        // A pulsing yellow "!" above his head from the alarm until he is warned: something is wrong with him.
        // (It does not say what to do; the trainee works it out. See the Evacuate step text.)
        var mk = new GameObject("WarnMarker");
        mk.transform.SetParent(transform, false);
        marker = mk.AddComponent<TextMeshPro>();
        marker.text = "!";
        marker.fontSize = 3f;
        marker.fontStyle = FontStyles.Bold;
        marker.color = new Color(1f, 0.82f, 0.1f);
        marker.alignment = TextAlignmentOptions.Center;
        marker.textWrappingMode = TextWrappingModes.NoWrap;
        marker.outlineWidth = 0.2f;
        marker.outlineColor = new Color32(0, 0, 0, 200);
        marker.rectTransform.sizeDelta = new Vector2(0.4f, 0.5f);
        mk.SetActive(false);

        headphones = new GameObject("Headphones").transform;
        headphones.SetParent(head, false);
        SafetyOfficer.P(PrimitiveType.Cube, headphones, "Band", new Vector3(0f, 0.245f, 0f), new Vector3(0.2f, 0.02f, 0.04f), black);
        foreach (float sx in new[] { -1f, 1f })
        {
            SafetyOfficer.P(PrimitiveType.Cube, headphones, "Side", new Vector3(sx * 0.11f, 0.19f, 0f), new Vector3(0.02f, 0.1f, 0.035f), black);
            var cup = SafetyOfficer.P(PrimitiveType.Cylinder, headphones, "Cup", new Vector3(sx * 0.115f, 0.115f, 0f), new Vector3(0.085f, 0.02f, 0.085f), black);
            cup.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
            var ring = SafetyOfficer.P(PrimitiveType.Cylinder, headphones, "Ring", new Vector3(sx * 0.128f, 0.115f, 0f), new Vector3(0.06f, 0.006f, 0.06f), red);
            ring.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
        }

        // Arms (pivots at the shoulders and elbows), legs (pivots at the hips and knees).
        shoulderL = Limb(pelvis, "Shoulder_L", new Vector3(-0.21f, 0.48f, 0f), 0.14f, 0.09f, shirt, out elbowL, 0.13f, 0.08f, skin, true);
        shoulderR = Limb(pelvis, "Shoulder_R", new Vector3(0.21f, 0.48f, 0f), 0.14f, 0.09f, shirt, out elbowR, 0.13f, 0.08f, skin, true);
        thighL = Limb(pelvis, "Hip_L", new Vector3(-0.09f, 0f, 0f), 0.22f, 0.14f, pants, out kneeL, 0.22f, 0.12f, pants, false);
        thighR = Limb(pelvis, "Hip_R", new Vector3(0.09f, 0f, 0f), 0.22f, 0.14f, pants, out kneeR, 0.22f, 0.12f, pants, false);
        foreach (var k in new[] { kneeL, kneeR })
            SafetyOfficer.P(PrimitiveType.Cube, k, "Shoe", new Vector3(0f, -0.46f, 0.05f), new Vector3(0.1f, 0.06f, 0.22f), black);

        // The part you point at (a separate object, so the warning works only on him).
        var zg = new GameObject("Coworker_WarnZone");
        zg.SetActive(false);
        zg.transform.SetParent(transform, false);
        zone = zg.AddComponent<CapsuleCollider>();
        zone.center = new Vector3(0f, 0.8f, 0.05f);
        zone.height = 1.3f;
        zone.radius = 0.3f;
        SafetyOfficer.IgnoreExtinguishers(zone);   // walking out, he must not knock an extinguisher over
        var it = zg.AddComponent<XRSimpleInteractable>();
        it.colliders.Clear();
        it.colliders.Add(zone);
        it.selectEntered.AddListener(args =>
        {
            var hand = args.interactorObject as XRBaseInputInteractor;
            if (TryWarn() && hand != null) hand.SendHapticImpulse(0.5f, 0.1f);
        });
        zg.SetActive(true);

        SitPose(1f);
        if (Camera.main != null) viewer = Camera.main.transform;
        Present = true;
    }

    Transform Limb(Transform parent, string name, Vector3 pos, float upperHalf, float upperW, Material upperMat,
                   out Transform lowerPivot, float lowerHalf, float lowerW, Material lowerMat, bool hand)
    {
        var pivot = new GameObject(name).transform;
        pivot.SetParent(parent, false);
        pivot.localPosition = pos;
        SafetyOfficer.P(PrimitiveType.Capsule, pivot, "Upper", new Vector3(0f, -upperHalf, 0f), new Vector3(upperW, upperHalf, upperW), upperMat);
        lowerPivot = new GameObject(name + "_Lower").transform;
        lowerPivot.SetParent(pivot, false);
        lowerPivot.localPosition = new Vector3(0f, -upperHalf * 2f, 0f);
        SafetyOfficer.P(PrimitiveType.Capsule, lowerPivot, "Lower", new Vector3(0f, -lowerHalf, 0f), new Vector3(lowerW, lowerHalf, lowerW), lowerMat);
        if (hand) SafetyOfficer.P(PrimitiveType.Sphere, lowerPivot, "Hand", new Vector3(0f, -lowerHalf * 2f - 0.02f, 0f), new Vector3(0.08f, 0.09f, 0.06f), lowerMat);
        return pivot;
    }

    // s = 1: seated and typing, s = 0: standing.
    void SitPose(float s)
    {
        pelvis.localPosition = new Vector3(0f, Mathf.Lerp(StandHip, SeatHip, s), Mathf.Lerp(0f, 0.04f, s));
        // Seated: thighs slope down a little from the higher seat, shins straight down, feet on the floor.
        thighL.localRotation = thighR.localRotation = Quaternion.Euler(-58f * s, 0f, 0f);
        kneeL.localRotation = kneeR.localRotation = Quaternion.Euler(58f * s, 0f, 0f);
        shoulderL.localRotation = shoulderR.localRotation = Quaternion.Euler(-35f * s, 0f, 0f);
        elbowL.localRotation = elbowR.localRotation = Quaternion.Euler(-65f * s, 0f, 0f);
    }

    // ---------- Warning ----------
    bool TryWarn()
    {
        var tm = TrainingManager.Instance;
        if (Warned || tm == null || tm.CurrentStep < TrainingStep.RaiseAlarm || tm.CurrentStep >= TrainingStep.Report) return false;
        Warned = true;
        warnedAfter = fireStart > 0f ? Time.time - fireStart : 0f;
        if (tm.ui != null) tm.ui.ShowFeedback(true, WarnedMessage);
        StartCoroutine(Leave());
        return true;
    }

    void Update()
    {
        var tm = TrainingManager.Instance;
        if (tm == null || pelvis == null) return;
        if (tm.CurrentStep != lastStep)
        {
            lastStep = tm.CurrentStep;
            if (lastStep == TrainingStep.RaiseAlarm) fireStart = Time.time;
            if (lastStep == TrainingStep.ChooseExtinguisher) helpHintAt = Time.time + 6f;   // the alarm was just pressed
        }

        // Before he is warned: typing, nodding a little to his music.
        if (!leaving)
        {
            float t = Time.time;
            elbowL.localRotation = Quaternion.Euler(-65f + Mathf.Sin(t * 13f) * 4f, 0f, 0f);
            elbowR.localRotation = Quaternion.Euler(-65f + Mathf.Sin(t * 11f + 1.3f) * 4f, 0f, 0f);
            head.localRotation = Quaternion.Euler(8f + Mathf.Sin(t * 5.2f) * 3f, 0f, 0f);   // looking down at the laptop
        }

        // The "!" marker: from the alarm until he is warned (or the drill ends).
        if (marker != null)
        {
            bool show = !Warned && tm.CurrentStep >= TrainingStep.RaiseAlarm && tm.CurrentStep < TrainingStep.Report;
            if (marker.gameObject.activeSelf != show) marker.gameObject.SetActive(show);
            if (show)
            {
                var mt = marker.transform;
                mt.position = head.position + Vector3.up * (0.42f + Mathf.Sin(Time.time * 3f) * 0.025f);
                mt.localScale = Vector3.one * (1f + Mathf.Sin(Time.time * 6f) * 0.12f);
                var cam = Camera.main;
                if (cam != null)
                {
                    Vector3 d = mt.position - cam.transform.position; d.y = 0f;
                    if (d.sqrMagnitude > 0.0001f) mt.rotation = Quaternion.LookRotation(d);
                }
            }
        }

        // Right after the alarm: a general reminder to help others (it does not say how).
        if (helpHintAt > 0f && Time.time >= helpHintAt)
        {
            helpHintAt = -1f;
            if (!Warned && tm.CurrentStep < TrainingStep.Report) tm.ShowHint(HelpOthersHint, true);
        }

        // During the evacuation, a reminder if he is still sitting there.
        if (!Warned && !reminded && tm.CurrentStep == TrainingStep.Evacuate && Time.time - tm.StepStartTime > 1.5f)
        {
            reminded = true;
            tm.ShowHint(RemindMessage, true);
        }
    }

    IEnumerator Leave()
    {
        leaving = true;
        // Looks up, takes off the headphones.
        Quaternion h0 = head.localRotation;
        for (float t = 0f; t < 1f; t += Time.deltaTime / 0.6f)
        {
            head.localRotation = Quaternion.Slerp(h0, LookAtViewer(), t);
            yield return null;
        }
        headphones.gameObject.SetActive(false);
        if (chair != null) chair.SetParent(null, true);   // the chair stays at the desk
        yield return new WaitForSeconds(0.4f);

        // Stands up.
        for (float t = 0f; t < 1f; t += Time.deltaTime / 0.9f)
        {
            SitPose(1f - Mathf.SmoothStep(0f, 1f, t));
            head.localRotation = Quaternion.Slerp(head.localRotation, Quaternion.identity, Time.deltaTime * 4f);
            yield return null;
        }
        SitPose(0f);
        standing = true;
        zone.center = new Vector3(0f, 0.9f, 0f);
        zone.height = 1.8f;
        zone.radius = 0.25f;

        // Walks out to the assembly point.
        Vector3 goal = GoalSpot();
        zone.enabled = false;
        List<Vector3> path = RouteOut(transform.position, goal);
        zone.enabled = true;
        walking = true;
        float phase = 0f;
        foreach (var wp in path)
        {
            Vector3 target = new Vector3(wp.x, transform.position.y, wp.z);
            while ((target - transform.position).sqrMagnitude > 0.0025f)
            {
                Vector3 d = target - transform.position;
                Quaternion want = Quaternion.LookRotation(new Vector3(d.x, 0f, d.z));
                transform.rotation = Quaternion.RotateTowards(transform.rotation, want, 360f * Time.deltaTime);
                transform.position = Vector3.MoveTowards(transform.position, target, 1.25f * Time.deltaTime);
                phase += Time.deltaTime * 7f;
                float sw = Mathf.Sin(phase);
                thighL.localRotation = Quaternion.Euler(sw * 24f, 0f, 0f);
                thighR.localRotation = Quaternion.Euler(-sw * 24f, 0f, 0f);
                kneeL.localRotation = Quaternion.Euler(Mathf.Max(0f, -sw) * 30f, 0f, 0f);
                kneeR.localRotation = Quaternion.Euler(Mathf.Max(0f, sw) * 30f, 0f, 0f);
                shoulderL.localRotation = Quaternion.Euler(-sw * 20f, 0f, 0f);
                shoulderR.localRotation = Quaternion.Euler(sw * 20f, 0f, 0f);
                elbowL.localRotation = elbowR.localRotation = Quaternion.Euler(-15f, 0f, 0f);
                pelvis.localPosition = new Vector3(0f, StandHip + Mathf.Abs(Mathf.Cos(phase)) * 0.02f, 0f);
                yield return null;
            }
        }
        walking = false;
        SitPose(0f);
        elbowL.localRotation = elbowR.localRotation = Quaternion.Euler(-10f, 0f, 0f);
        // Waits at the assembly point, facing the building.
        Vector3 face = new Vector3(-1f, 0f, 0f);
        for (float t = 0f; t < 1f; t += Time.deltaTime)
        {
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(face), t);
            yield return null;
        }
    }

    Quaternion LookAtViewer()
    {
        if (viewer == null) return Quaternion.identity;
        Vector3 local = pelvis.InverseTransformPoint(viewer.position) - head.localPosition;
        var q = Quaternion.LookRotation(local.sqrMagnitude > 0.01f ? local : Vector3.forward);
        Vector3 e = q.eulerAngles;
        float yaw = Mathf.Clamp(Mathf.DeltaAngle(0f, e.y), -60f, 60f);
        float pitch = Mathf.Clamp(Mathf.DeltaAngle(0f, e.x), -20f, 20f);
        return Quaternion.Euler(pitch, yaw, 0f);
    }

    Vector3 GoalSpot()
    {
        var ap = GameObject.Find("AssemblyPoint");
        // Next to the assembly point, away from Salem (who stands beside the ASSEMBLY POINT sign).
        if (ap != null) return ap.transform.position + new Vector3(-0.4f, 0f, -1.6f);
        var exitA = GameObject.Find("Exit_A");
        return exitA != null ? exitA.transform.position + new Vector3(4f, 0f, 1f) : transform.position;
    }

    // ---------- Finding his way (A* on a 20 cm grid, avoiding desks, chairs and walls) ----------
    const float Cell = 0.2f;
    const float MinX = -3.9f, MaxX = 10.5f, MinZ = -2.9f, MaxZ = 2.9f;

    // The way out (also used by Salem): find the way to just inside Exit A, then walk straight through the middle
    // of the doorway and past the open door leaf (which swings out along the wall), then to the goal.
    internal static List<Vector3> RouteOut(Vector3 from, Vector3 goal)
    {
        var exitA = GameObject.Find("Exit_A");
        if (exitA == null) return FindPath(from, goal);
        Vector3 door = exitA.transform.position; door.y = 0f;
        var path = FindPath(from, door + Vector3.left * 0.7f);
        path.Add(door + Vector3.left * 0.3f);
        path.Add(door + Vector3.right * 0.6f);
        path.Add(door + Vector3.right * 1.7f);   // past the end of the open door
        path.Add(goal);
        return path;
    }

    internal static List<Vector3> FindPath(Vector3 from, Vector3 to)
    {
        int nx = Mathf.CeilToInt((MaxX - MinX) / Cell) + 1, nz = Mathf.CeilToInt((MaxZ - MinZ) / Cell) + 1;
        var state = new sbyte[nx, nz];   // 0 = not checked, 1 = free, -1 = blocked
        // The Kenney desks, chairs and cabinets have no colliders, so also avoid the shapes of the furniture.
        var obstacles = new List<Bounds>();
        foreach (var root in new[] { "Furniture", "Hazards", "ExtinguisherStation" })
        {
            var go = GameObject.Find(root);
            if (go == null) continue;
            foreach (var r in go.GetComponentsInChildren<Renderer>())
            {
                Bounds b = r.bounds;
                if (b.min.y > 1.0f || b.max.y < 0.15f) continue;              // not in the way of his legs and body
                if (b.size.x > 4f || b.size.z > 4f) continue;
                b.Expand(new Vector3(0.36f, 0f, 0.36f));                     // his body is about 35 cm wide
                obstacles.Add(b);
            }
        }
        bool Free(int i, int j)
        {
            if (i < 0 || j < 0 || i >= nx || j >= nz) return false;
            if (state[i, j] == 0)
            {
                Vector3 c = new Vector3(MinX + i * Cell, 0.65f, MinZ + j * Cell);
                bool blocked = Physics.CheckBox(c, new Vector3(0.17f, 0.45f, 0.17f), Quaternion.identity, ~0, QueryTriggerInteraction.Ignore);
                if (!blocked)
                    foreach (var b in obstacles)
                        if (c.x > b.min.x && c.x < b.max.x && c.z > b.min.z && c.z < b.max.z) { blocked = true; break; }
                state[i, j] = (sbyte)(blocked ? -1 : 1);
            }
            return state[i, j] > 0;
        }
        int ToI(float x) => Mathf.Clamp(Mathf.RoundToInt((x - MinX) / Cell), 0, nx - 1);
        int ToJ(float z) => Mathf.Clamp(Mathf.RoundToInt((z - MinZ) / Cell), 0, nz - 1);

        int si = ToI(from.x), sj = ToJ(from.z), gi = ToI(to.x), gj = ToJ(to.z);
        // The goal itself might be taken: use the nearest free cell.
        if (!Free(gi, gj))
        {
            float best = float.MaxValue; int bi = gi, bj = gj;
            for (int di = -5; di <= 5; di++) for (int dj = -5; dj <= 5; dj++)
                    if (Free(gi + di, gj + dj) && di * di + dj * dj < best) { best = di * di + dj * dj; bi = gi + di; bj = gj + dj; }
            gi = bi; gj = bj;
        }

        var g = new float[nx, nz];
        var came = new int[nx, nz];
        var closed = new bool[nx, nz];
        for (int i = 0; i < nx; i++) for (int j = 0; j < nz; j++) { g[i, j] = float.MaxValue; came[i, j] = -1; }
        var open = new List<int>();
        g[si, sj] = 0f;
        open.Add(si * nz + sj);
        bool reached = false;
        int guard = 0;
        while (open.Count > 0 && guard++ < 20000)
        {
            int bestK = 0; float bestF = float.MaxValue;
            for (int k = 0; k < open.Count; k++)
            {
                int ci = open[k] / nz, cj = open[k] % nz;
                float f = g[ci, cj] + Mathf.Sqrt((ci - gi) * (ci - gi) + (cj - gj) * (cj - gj));
                if (f < bestF) { bestF = f; bestK = k; }
            }
            int cur = open[bestK];
            open.RemoveAt(bestK);
            int x = cur / nz, z = cur % nz;
            if (closed[x, z]) continue;
            closed[x, z] = true;
            if (x == gi && z == gj) { reached = true; break; }
            for (int dx = -1; dx <= 1; dx++)
                for (int dz = -1; dz <= 1; dz++)
                {
                    if (dx == 0 && dz == 0) continue;
                    int ni = x + dx, nj = z + dz;
                    if (ni < 0 || nj < 0 || ni >= nx || nj >= nz || closed[ni, nj]) continue;
                    bool startArea = Mathf.Abs(ni - si) <= 3 && Mathf.Abs(nj - sj) <= 3;   // he may squeeze out from his chair
                    if (!startArea && !Free(ni, nj)) continue;
                    if (dx != 0 && dz != 0 && !startArea && (!Free(x + dx, z) || !Free(x, z + dz))) continue;   // no corner cutting
                    float ng = g[x, z] + ((dx != 0 && dz != 0) ? 1.414f : 1f);
                    if (ng < g[ni, nj]) { g[ni, nj] = ng; came[ni, nj] = x * nz + z; open.Add(ni * nz + nj); }
                }
        }

        var path = new List<Vector3>();
        if (!reached)
        {
            Debug.LogWarning("Coworker: no way around the furniture was found; using a simple route.");
            // No way found: a simple route through Exit A.
            var exitA = GameObject.Find("Exit_A");
            Vector3 door = exitA != null ? exitA.transform.position : new Vector3(3.93f, 0f, -1.5f);
            path.Add(new Vector3(from.x, 0f, door.z));
            path.Add(door - Vector3.right * 0.6f);
            path.Add(door + Vector3.right * 0.8f);
            path.Add(to);
            return path;
        }
        for (int k = gi * nz + gj; k >= 0; k = came[k / nz, k % nz])
            path.Add(new Vector3(MinX + (k / nz) * Cell, 0f, MinZ + (k % nz) * Cell));
        path.Reverse();
        // Drop the points in the middle of straight runs.
        var smooth = new List<Vector3>();
        for (int k = 0; k < path.Count; k++)
        {
            if (k > 0 && k < path.Count - 1)
            {
                Vector3 a = path[k] - path[k - 1], b = path[k + 1] - path[k];
                if (Vector3.Angle(a, b) < 1f) continue;
            }
            smooth.Add(path[k]);
        }
        return smooth;
    }
}
