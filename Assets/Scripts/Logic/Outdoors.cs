using System.Collections.Generic;
using UnityEngine;

// The world outside the office, built from simple shapes at runtime (same low-poly style as the room):
//  - the office becomes a 3-storey building from outside: upper floors, window bands, roof edge, a canopy over Exit A,
//  - a grass ground, roads, office buildings around the site, and trees around the assembly point.
// Nothing here has a collider, so it never blocks teleporting or pointing, and everything is combined into a few
// draw calls (static batching), so it is cheap on the Quest.
public class Outdoors : MonoBehaviour
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Install()
    {
        AddToScene();
        UnityEngine.SceneManagement.SceneManager.sceneLoaded += (scene, mode) => AddToScene();
    }

    static void AddToScene()
    {
        if (FindAnyObjectByType<Outdoors>() == null)
            new GameObject("Outdoors").AddComponent<Outdoors>();
    }

    Transform root;
    Material baseMat;
    readonly Dictionary<Color, Material> mats = new Dictionary<Color, Material>();

    static readonly Color Concrete = new Color(0.80f, 0.78f, 0.74f);
    static readonly Color Sand = new Color(0.86f, 0.80f, 0.68f);
    static readonly Color Grey = new Color(0.62f, 0.64f, 0.66f);
    static readonly Color Glass = new Color(0.20f, 0.30f, 0.40f);
    static readonly Color Dark = new Color(0.22f, 0.22f, 0.24f);
    static readonly Color Grass = new Color(0.38f, 0.48f, 0.30f);
    static readonly Color Asphalt = new Color(0.25f, 0.25f, 0.27f);
    static readonly Color Paving = new Color(0.70f, 0.68f, 0.64f);
    static readonly Color Bark = new Color(0.40f, 0.28f, 0.18f);
    static readonly Color Leaves = new Color(0.25f, 0.50f, 0.22f);

    void Start()
    {
        if (GameObject.Find("Exit_A") == null) return;   // not the fire drill scene
        baseMat = FindLitMaterial();
        root = new GameObject("Outdoors_Static").transform;
        try
        {
            Ground();
            OfficeExterior();
            Surroundings();
            Trees();
            StaticBatchingUtility.Combine(root.gameObject);   // a few draw calls instead of hundreds
        }
        catch (System.Exception e) { Debug.LogWarning("Outdoors: " + e.Message); }
    }

    // ---------- Ground ----------
    void Ground()
    {
        Box("Grass", new Vector3(5f, -0.06f, 0f), new Vector3(300f, 0.05f, 300f), Grass);
        Box("Road_North", new Vector3(5f, -0.03f, 22f), new Vector3(120f, 0.02f, 7f), Asphalt);
        Box("Road_South", new Vector3(5f, -0.03f, -22f), new Vector3(120f, 0.02f, 7f), Asphalt);
        Box("Road_East", new Vector3(32f, -0.03f, 0f), new Vector3(7f, 0.02f, 37f), Asphalt);
        Box("Plaza", new Vector3(13f, -0.01f, -1.5f), new Vector3(12f, 0.01f, 12f), Paving);   // around the assembly point, just under the path
    }

    // ---------- The office from outside ----------
    // The room is 8 m x 6 m (x -4..4, z -3..3), 3 m high. Exit A is on the east wall (z -1.5), Exit B on the west wall (z 1.5).
    void OfficeExterior()
    {
        // two more floors on top, so it looks like an office building
        Box("Office_Upper", new Vector3(0f, 6.08f, 0f), new Vector3(8.3f, 6.0f, 6.3f), Concrete);
        Box("Office_RoofEdge", new Vector3(0f, 9.15f, 0f), new Vector3(8.6f, 0.18f, 6.6f), Grey);
        // a line between the floors, only on the outside (a full slab would show inside the room)
        Box("FloorLine_E", new Vector3(4.13f, 3.05f, 0f), new Vector3(0.16f, 0.14f, 6.42f), Grey);
        Box("FloorLine_W", new Vector3(-4.13f, 3.05f, 0f), new Vector3(0.16f, 0.14f, 6.42f), Grey);
        Box("FloorLine_N", new Vector3(0f, 3.05f, 3.13f), new Vector3(8.42f, 0.14f, 0.16f), Grey);
        Box("FloorLine_S", new Vector3(0f, 3.05f, -3.13f), new Vector3(8.42f, 0.14f, 0.16f), Grey);

        // window bands: two upper floors, all four sides
        foreach (float y in new[] { 4.65f, 7.65f })
        {
            Box("Win_E", new Vector3(4.16f, y, 0f), new Vector3(0.02f, 1.3f, 5.6f), Glass);
            Box("Win_W", new Vector3(-4.16f, y, 0f), new Vector3(0.02f, 1.3f, 5.6f), Glass);
            Box("Win_N", new Vector3(0f, y, 3.16f), new Vector3(7.6f, 1.3f, 0.02f), Glass);
            Box("Win_S", new Vector3(0f, y, -3.16f), new Vector3(7.6f, 1.3f, 0.02f), Glass);
        }
        // ground floor, on the outside of the walls only (clear of both exits)
        Box("Win_G_N", new Vector3(0f, 1.6f, 3.07f), new Vector3(7.0f, 1.1f, 0.02f), Glass);
        Box("Win_G_S", new Vector3(0f, 1.6f, -3.07f), new Vector3(7.0f, 1.1f, 0.02f), Glass);
        Box("Win_G_W", new Vector3(-4.07f, 1.6f, -1.0f), new Vector3(0.02f, 1.1f, 3.2f), Glass);
        Box("Win_G_E", new Vector3(4.07f, 1.6f, 1.2f), new Vector3(0.02f, 1.1f, 2.6f), Glass);

        // canopy over Exit A
        Box("Canopy_ExitA", new Vector3(4.75f, 2.55f, -1.5f), new Vector3(1.4f, 0.08f, 1.8f), Dark);
    }

    // ---------- Buildings around the site ----------
    void Surroundings()
    {
        // x, z, width (x), depth (z), height
        float[,] b =
        {
            { -14f,  29f, 12f,  8f, 15f },
            {   4f,  30f, 10f,  8f,  9f },
            {  20f,  29f, 12f,  8f, 21f },
            { -14f, -29f, 10f,  9f, 12f },
            {   6f, -30f, 14f,  8f, 18f },
            {  22f, -29f, 10f,  8f,  9f },
            {  43f,   8f, 10f, 14f, 24f },
            {  43f, -12f, 10f, 10f, 12f },
            { -30f,   0f, 10f, 16f, 15f },
        };
        Color[] colors = { Concrete, Sand, Grey };
        // Real building models (Kenney City Kit, CC0) if they were added to Assets/Resources/Buildings;
        // otherwise simple boxes with window bands.
        // Only the full buildings (not the awnings, parasols or low-detail copies): skyscrapers for the tall plots.
        var tall = new System.Collections.Generic.List<GameObject>();
        var low = new System.Collections.Generic.List<GameObject>();
        foreach (var g in Resources.LoadAll<GameObject>("Buildings"))
        {
            if (g.name.StartsWith("building-skyscraper")) tall.Add(g);
            else if (g.name.StartsWith("building-")) low.Add(g);
        }
        if (tall.Count == 0) tall = low;
        if (low.Count == 0) low = tall;
        Transform modelRoot = null;
        for (int i = 0; i < b.GetLength(0); i++)
        {
            var pos = new Vector3(b[i, 0], 0f, b[i, 1]);
            var pool = b[i, 4] >= 15f ? tall : low;
            if (pool.Count > 0)
            {
                if (modelRoot == null) modelRoot = new GameObject("Outdoors_Buildings").transform;
                if (PlaceModel(pool[(i * 3) % pool.Count], modelRoot, pos, b[i, 2], b[i, 3])) continue;
            }
            Building(pos, b[i, 2], b[i, 3], b[i, 4], colors[i % colors.Length]);
        }
    }

    // One imported building, scaled so its footprint fills the plot, standing on the ground, facing the office.
    bool PlaceModel(GameObject prefab, Transform parent, Vector3 pos, float w, float d)
    {
        var go = Instantiate(prefab, parent);
        go.name = "Building_" + prefab.name;
        go.transform.position = Vector3.zero;
        go.transform.rotation = Quaternion.identity;
        go.transform.localScale = Vector3.one;
        var rends = go.GetComponentsInChildren<Renderer>();
        if (rends.Length == 0) { Destroy(go); return false; }
        Bounds bb = rends[0].bounds;
        foreach (var r in rends) bb.Encapsulate(r.bounds);
        if (bb.size.x < 0.01f || bb.size.z < 0.01f) { Destroy(go); return false; }
        float s = Mathf.Min(w / bb.size.x, d / bb.size.z);
        go.transform.localScale = Vector3.one * s;
        Vector3 toOffice = -pos; toOffice.y = 0f;
        if (toOffice.sqrMagnitude > 0.01f) go.transform.rotation = Quaternion.LookRotation(toOffice);
        // put the centre of the footprint on the plot and the bottom on the ground
        Bounds nb = new Bounds(go.transform.position, Vector3.zero);
        foreach (var r in rends) nb.Encapsulate(r.bounds);
        go.transform.position += new Vector3(pos.x - nb.center.x, -nb.min.y, pos.z - nb.center.z);
        foreach (var c in go.GetComponentsInChildren<Collider>()) Destroy(c);
        foreach (var r in rends)
        {
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            // A model imported with the old built-in shader shows pink in URP: give it a URP Lit copy with its texture.
            var mats = r.sharedMaterials;
            bool changed = false;
            for (int k = 0; k < mats.Length; k++)
            {
                var m = mats[k];
                if (m == null || baseMat == null) continue;
                if (m.shader != null && m.shader.isSupported && !m.shader.name.StartsWith("Standard") && !m.shader.name.Contains("Error")) continue;
                var nm = new Material(baseMat);
                if (m.HasProperty("_MainTex") && m.mainTexture != null) { nm.SetTexture("_BaseMap", m.mainTexture); nm.color = Color.white; }
                else { nm.SetTexture("_BaseMap", null); nm.color = m.HasProperty("_Color") ? m.color : Color.white; }
                if (nm.HasProperty("_Metallic")) nm.SetFloat("_Metallic", 0f);
                mats[k] = nm;
                changed = true;
            }
            if (changed) r.sharedMaterials = mats;
        }
        return true;
    }

    void Building(Vector3 pos, float w, float d, float h, Color c)
    {
        Box("Building", pos + Vector3.up * (h * 0.5f), new Vector3(w, h, d), c);
        Box("Building_Roof", pos + Vector3.up * (h + 0.1f), new Vector3(w + 0.3f, 0.2f, d + 0.3f), Grey);
        // one window band per floor (3 m), on all four sides
        for (float y = 1.8f; y < h - 0.8f; y += 3f)
        {
            Box("Win", pos + new Vector3(w * 0.5f + 0.01f, y, 0f), new Vector3(0.02f, 1.3f, d - 1.2f), Glass);
            Box("Win", pos + new Vector3(-w * 0.5f - 0.01f, y, 0f), new Vector3(0.02f, 1.3f, d - 1.2f), Glass);
            Box("Win", pos + new Vector3(0f, y, d * 0.5f + 0.01f), new Vector3(w - 1.2f, 1.3f, 0.02f), Glass);
            Box("Win", pos + new Vector3(0f, y, -d * 0.5f - 0.01f), new Vector3(w - 1.2f, 1.3f, 0.02f), Glass);
        }
    }

    // ---------- Trees around the assembly point ----------
    void Trees()
    {
        Vector3[] spots =
        {
            new Vector3(13f, 0f, 6f), new Vector3(17f, 0f, 4.5f), new Vector3(19f, 0f, -1.5f), new Vector3(17f, 0f, -7.5f),
            new Vector3(12f, 0f, -9f), new Vector3(8f, 0f, 6.5f), new Vector3(-8f, 0f, 9f), new Vector3(-9f, 0f, -9f),
        };
        foreach (var p in spots)
        {
            Prim(PrimitiveType.Cylinder, "Trunk", p + Vector3.up * 1.1f, new Vector3(0.3f, 1.1f, 0.3f), Bark);
            Prim(PrimitiveType.Sphere, "Crown", p + Vector3.up * 3.1f, new Vector3(2.4f, 2.6f, 2.4f), Leaves);
        }
    }

    // ---------- Helpers ----------
    void Box(string name, Vector3 pos, Vector3 size, Color c) => Prim(PrimitiveType.Cube, name, pos, size, c);

    void Prim(PrimitiveType type, string name, Vector3 pos, Vector3 size, Color c)
    {
        var go = GameObject.CreatePrimitive(type);
        go.name = name;
        var col = go.GetComponent<Collider>();
        if (col != null) Destroy(col);
        go.transform.SetParent(root, false);
        go.transform.position = pos;
        go.transform.localScale = size;
        var r = go.GetComponent<Renderer>();
        r.sharedMaterial = Mat(c);
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.receiveShadows = false;
        go.isStatic = true;
    }

    Material Mat(Color c)
    {
        if (mats.TryGetValue(c, out var m)) return m;
        if (baseMat == null) return null;
        m = new Material(baseMat) { color = c };
        if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", null);
        if (m.HasProperty("_MainTex")) m.SetTexture("_MainTex", null);
        if (m.HasProperty("_BumpMap")) m.SetTexture("_BumpMap", null);
        if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", 0f);
        foreach (var t in new[] { "_MetallicGlossMap", "_OcclusionMap", "_EmissionMap" })
            if (m.HasProperty(t)) m.SetTexture(t, null);
        m.DisableKeyword("_METALLICSPECGLOSSMAP"); m.DisableKeyword("_NORMALMAP"); m.DisableKeyword("_OCCLUSIONMAP"); m.DisableKeyword("_EMISSION");
        if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", c == Glass ? 0.7f : 0.15f);
        m.enableInstancing = true;
        mats[c] = m;
        return m;
    }

    static Material FindLitMaterial()
    {
        foreach (var r in FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
        {
            var m = r.sharedMaterial;
            if (m != null && m.shader != null && m.shader.name.Contains("Universal Render Pipeline/Lit")) return m;
        }
        var sh = Shader.Find("Universal Render Pipeline/Lit");
        return sh != null ? new Material(sh) : null;
    }
}
