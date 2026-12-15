using UnityEngine;

// Fire exit doors in the two doorways (feature/realism branch). Adds itself to the scene like the other extras.
//  - Exit A: a fire door that opens outward on its own when someone comes close (the trainee or the coworker)
//    and closes again behind them, like a real self-closing fire door.
//  - Exit B: a closed door (the exit is blocked in this drill).
// The doors have no colliders: they never block walking, teleporting or pointing.
public class Doors : MonoBehaviour
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Install()
    {
        AddToScene();
        UnityEngine.SceneManagement.SceneManager.sceneLoaded += (scene, mode) => AddToScene();
    }

    static void AddToScene()
    {
        if (GameObject.Find("Exit_A") == null) return;   // not the fire drill scene
        if (FindAnyObjectByType<Doors>() == null)
            new GameObject("Doors").AddComponent<Doors>();
    }

    // Doorways in the room walls (x = +-4, 1.2 m wide, 2.2 m high).
    const float Wall = 4f, Width = 1.2f, Height = 2.2f;
    static readonly Vector3 ExitA = new Vector3(Wall, 0f, -1.5f);
    static readonly Vector3 ExitB = new Vector3(-Wall, 0f, 1.5f);

    Transform hingeA;
    float angleA;
    Transform head, coworker, salem;

    void Start()
    {
        try
        {
            Material lit = SafetyOfficer.FindLitMaterial();
            Material leaf = SafetyOfficer.Tint(lit, new Color(0.62f, 0.64f, 0.66f));    // grey metal fire door
            Material frame = SafetyOfficer.Tint(lit, new Color(0.25f, 0.26f, 0.28f));
            Material glass = SafetyOfficer.Tint(lit, new Color(0.55f, 0.7f, 0.8f));
            if (glass != null && glass.HasProperty("_Smoothness")) glass.SetFloat("_Smoothness", 0.85f);
            Material bar = SafetyOfficer.Tint(lit, new Color(0.75f, 0.1f, 0.08f));       // red push bar
            Material sign = SafetyOfficer.Tint(lit, new Color(0.05f, 0.6f, 0.25f));

            // Exit A: hinge on the south side of the doorway, opens outward (+x).
            hingeA = Door("Door_ExitA", ExitA, +1f, leaf, frame, glass, bar, sign);
            // Exit B: hinge on the north side, opens outward (-x), stays closed.
            Door("Door_ExitB", ExitB, -1f, leaf, frame, glass, bar, sign);
        }
        catch (System.Exception e) { Debug.LogWarning("Doors: not built: " + e.Message); enabled = false; return; }
        if (Camera.main != null) head = Camera.main.transform;
    }

    // outward = +1 for the east wall (outside is +x), -1 for the west wall (outside is -x).
    Transform Door(string name, Vector3 doorway, float outward, Material leafMat, Material frameMat, Material glassMat, Material barMat, Material signMat)
    {
        var root = new GameObject(name).transform;
        root.position = doorway;
        // Local axes: z along the wall, x = outward.
        root.rotation = outward > 0f ? Quaternion.identity : Quaternion.Euler(0f, 180f, 0f);

        // Frame around the opening (slightly proud of the wall on both faces).
        SafetyOfficer.P(PrimitiveType.Cube, root, "Jamb_1", new Vector3(0f, Height * 0.5f, -Width * 0.5f + 0.03f), new Vector3(0.14f, Height, 0.06f), frameMat);
        SafetyOfficer.P(PrimitiveType.Cube, root, "Jamb_2", new Vector3(0f, Height * 0.5f, Width * 0.5f - 0.03f), new Vector3(0.14f, Height, 0.06f), frameMat);
        SafetyOfficer.P(PrimitiveType.Cube, root, "Head", new Vector3(0f, Height - 0.03f, 0f), new Vector3(0.14f, 0.06f, Width), frameMat);

        // The leaf hangs on a hinge at one jamb.
        float leafW = Width - 0.12f, leafH = Height - 0.08f;
        var hinge = new GameObject(name + "_Hinge").transform;
        hinge.SetParent(root, false);
        hinge.localPosition = new Vector3(0.02f, 0f, -Width * 0.5f + 0.06f);
        var leaf = new GameObject("Leaf").transform;
        leaf.SetParent(hinge, false);
        leaf.localPosition = new Vector3(0f, 0f, leafW * 0.5f);
        SafetyOfficer.P(PrimitiveType.Cube, leaf, "Panel", new Vector3(0f, leafH * 0.5f + 0.01f, 0f), new Vector3(0.05f, leafH, leafW), leafMat);
        SafetyOfficer.P(PrimitiveType.Cube, leaf, "Window", new Vector3(0f, 1.55f, leafW * 0.2f), new Vector3(0.055f, 0.6f, 0.16f), glassMat);
        // Push bar on the inside face (inside is -x locally).
        SafetyOfficer.P(PrimitiveType.Cube, leaf, "PushBar", new Vector3(-0.07f, 1.0f, 0.02f), new Vector3(0.04f, 0.05f, leafW * 0.75f), barMat);
        SafetyOfficer.P(PrimitiveType.Cube, leaf, "PushBar_End1", new Vector3(-0.045f, 1.0f, -leafW * 0.36f), new Vector3(0.05f, 0.08f, 0.04f), barMat);
        SafetyOfficer.P(PrimitiveType.Cube, leaf, "PushBar_End2", new Vector3(-0.045f, 1.0f, leafW * 0.38f), new Vector3(0.05f, 0.08f, 0.04f), barMat);
        // Small green "running man" plate above the bar, both faces.
        SafetyOfficer.P(PrimitiveType.Cube, leaf, "Plate_In", new Vector3(-0.03f, 1.3f, 0.02f), new Vector3(0.01f, 0.12f, 0.24f), signMat);
        SafetyOfficer.P(PrimitiveType.Cube, leaf, "Plate_Out", new Vector3(0.03f, 1.3f, 0.02f), new Vector3(0.01f, 0.12f, 0.24f), signMat);
        return hinge;
    }

    void Update()
    {
        if (hingeA == null) return;
        if (coworker == null)
        {
            var c = FindAnyObjectByType<Coworker>();
            if (c != null) coworker = c.transform;
        }
        // Opens when someone is within 1.6 m of the doorway, closes about 2 s after they are through.
        if (salem == null)
        {
            var so = FindAnyObjectByType<SafetyOfficer>();
            if (so != null) salem = so.transform;
        }
        bool near = Near(head) || Near(coworker) || Near(salem);
        float target = near ? 100f : 0f;
        float speed = near ? 160f : 60f;   // opens quickly, closes slowly (door closer)
        angleA = Mathf.MoveTowards(angleA, target, speed * Time.deltaTime);
        // +y rotation swings the leaf from along the wall (z) to outward (+x).
        hingeA.localRotation = Quaternion.Euler(0f, angleA, 0f);
    }

    static bool Near(Transform t)
    {
        if (t == null) return false;
        Vector3 d = t.position - ExitA;
        d.y = 0f;
        return d.magnitude < 1.6f;
    }
}
