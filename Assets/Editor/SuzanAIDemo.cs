#if UNITY_EDITOR
using System.IO;
using UnityEditor;
using UnityEngine;

// AI demo without a server or API key: uses the offline answers from TrainingContent.json.
// Menu: CS732 > AI Demo (offline, no key)
// It enters Play mode, stands the player in front of UI_AIPanel, asks each question,
// and saves a Game view screenshot of every answer to <project>/Demo/.
// Nothing is changed permanently: Play mode changes are undone when Play stops.
[InitializeOnLoad]
public static class SuzanAIDemo
{
    const string Key = "CS732_AIDemo_Pending";
    static readonly string[] Questions =
    {
        "Which extinguisher is best for an electrical fire?",
        "What does PASS mean?",
        "When should I not fight a fire?",
        "Why can't I use water on electrical fires?",
        "What do I do after I leave the building?",
        "What should I do now?",
        "Can I throw water on the laptop fire?",
    };

    static AIInstructor ai;
    static int step;
    static double nextTime;
    static bool shotPending;
    static string folder;
    static bool framed;
    static GameObject panelGO, rigGO;

    static SuzanAIDemo() { EditorApplication.playModeStateChanged += OnPlayMode; }

    [MenuItem("CS732/AI Demo (offline, no key)")]
    public static void Run()
    {
        if (EditorApplication.isPlaying) { Begin(); return; }
        SessionState.SetBool(Key, true);
        EditorApplication.isPlaying = true;
    }

    static void OnPlayMode(PlayModeStateChange s)
    {
        if (s == PlayModeStateChange.EnteredPlayMode && SessionState.GetBool(Key, false))
        {
            SessionState.SetBool(Key, false);
            Begin();
        }
        if (s == PlayModeStateChange.ExitingPlayMode) EditorApplication.update -= Tick;
    }

    static void Begin()
    {
        var panel = GameObject.Find("UI_AIPanel");
        ai = panel != null ? panel.GetComponent<AIInstructor>() : null;
        if (ai == null) { Debug.LogError("[AI Demo] AIInstructor not found on UI_AIPanel."); return; }

        ai.backendUrl = ""; // offline answers only, for this Play session

        // Stand the player in front of the panel, looking at it.
        var rig = GameObject.Find("XR Origin (XR Rig)");
        if (rig != null)
        {
            Vector3 fwd = panel.transform.forward; fwd.y = 0; fwd.Normalize();
            Vector3 pos = panel.transform.position - fwd * 1.4f;
            pos.y = rig.transform.position.y;
            rig.transform.SetPositionAndRotation(pos, Quaternion.LookRotation(fwd, Vector3.up));
        }

        panelGO = panel; rigGO = rig; framed = false;
        folder = Path.Combine(Path.GetDirectoryName(Application.dataPath), "Demo");
        Directory.CreateDirectory(folder);
        step = 0;
        shotPending = false;
        nextTime = EditorApplication.timeSinceStartup + 3.0; // let the scene settle
        EditorApplication.update -= Tick;
        EditorApplication.update += Tick;
        Debug.Log("[AI Demo] Started. Screenshots go to " + folder);
    }

    // Demo framing (Play mode only, undone when Play stops):
    // bring the panel 1.1 m in front of the camera at eye level, and hide anything close to the camera.
    static void Frame()
    {
        var cam = Camera.main;
        if (cam == null || panelGO == null) return;
        Vector3 eye = cam.transform.position;
        Vector3 fwd = cam.transform.forward; fwd.y = 0;
        if (fwd.sqrMagnitude < 0.001f) fwd = Vector3.forward;
        fwd.Normalize();
        panelGO.transform.SetPositionAndRotation(eye + fwd * 1.1f, Quaternion.LookRotation(fwd, Vector3.up));

        var panelBounds = new Bounds(panelGO.transform.position, Vector3.one * 0.01f);
        foreach (var r in Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None))
        {
            Transform t = r.transform;
            if (t.IsChildOf(panelGO.transform) || (rigGO != null && t.IsChildOf(rigGO.transform))) continue;
            if (r.bounds.max.y < eye.y - 0.5f) continue; // keep the floor and low furniture
            // anything between the camera and the panel, or right next to the camera
            Vector3 c = r.bounds.ClosestPoint(eye);
            float along = Vector3.Dot(r.bounds.center - eye, fwd);
            if (Vector3.Distance(c, eye) < 1.0f || (along > 0f && along < 1.15f && r.bounds.SqrDistance(eye + fwd * along) < 0.5f))
                r.enabled = false;
        }
    }

    static void Tick()
    {
        if (!EditorApplication.isPlaying || ai == null) { EditorApplication.update -= Tick; return; }
        if (EditorApplication.timeSinceStartup < nextTime) return;
        if (!framed) { Frame(); framed = true; nextTime = EditorApplication.timeSinceStartup + 1.0; return; }

        if (shotPending)
        {
            string file = Path.Combine(folder, $"AI_Demo_{step}.png");
            ScreenCapture.CaptureScreenshot(file);
            Debug.Log($"[AI Demo] Q{step}: {Questions[step - 1]}\n  A: {ai.answerText.text}\n  Saved {file}");
            shotPending = false;
            nextTime = EditorApplication.timeSinceStartup + 1.0;
            return;
        }

        if (step >= Questions.Length)
        {
            Debug.Log("[AI Demo] Done. " + Questions.Length + " answers saved in " + folder);
            EditorApplication.update -= Tick;
            return;
        }

        ai.Ask(Questions[step]);
        step++;
        shotPending = true;
        nextTime = EditorApplication.timeSinceStartup + 2.0; // time to read and render
    }
}
#endif
