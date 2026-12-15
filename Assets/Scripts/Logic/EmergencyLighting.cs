using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// Emergency lighting (feature/realism branch). When the evacuation starts, the fire has cut the power:
// the main lights flicker and go out, dim emergency lights come on, and the green EXIT sign glows through the smoke.
// Outside the room (past Exit A) it is daylight again.
//
// The room's lights are baked into lightmaps, so they cannot simply be switched off. Instead, at the start we make
// darker copies of the lightmaps and light probes and swap them in. If anything fails, the training still works:
// only the emergency lights and the exit sign glow are added.
public class EmergencyLighting : MonoBehaviour
{
    public static float DarkLevel = 0.14f;   // how much of the normal light stays (14 %)

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Install()
    {
        AddToScene();
        UnityEngine.SceneManagement.SceneManager.sceneLoaded += (scene, mode) => AddToScene();
    }

    static void AddToScene()
    {
        if (FindAnyObjectByType<EmergencyLighting>() == null)
            new GameObject("EmergencyLighting").AddComponent<EmergencyLighting>();
    }

    LightmapData[] brightMaps, darkMaps;
    UnityEngine.Rendering.SphericalHarmonicsL2[] brightProbes, darkProbes;
    readonly List<Texture2D> made = new List<Texture2D>();
    readonly List<Light> emergency = new List<Light>();
    readonly List<Renderer> panels = new List<Renderer>();
    Renderer[] exitSign;
    Color fogNormal;
    bool dark;          // power is out (evacuation)
    bool showingDark;   // the dark lighting is in use right now
    bool flickering;
    Transform head;
    TrainingStep lastStep;

    IEnumerator Start()
    {
        if (Camera.main != null) head = Camera.main.transform;
        yield return new WaitForSeconds(1.5f);   // let the app start smoothly first
        try { MakeDarkProbes(); } catch (System.Exception e) { Debug.LogWarning("EmergencyLighting: probes skipped: " + e.Message); }
        var maps = LightmapSettings.lightmaps;
        if (maps != null && maps.Length > 0)
        {
            brightMaps = maps;
            var dm = new LightmapData[maps.Length];
            bool ok = true;
            for (int i = 0; i < maps.Length && ok; i++)
            {
                try { dm[i] = DarkCopy(maps[i]); }
                catch (System.Exception e) { Debug.LogWarning("EmergencyLighting: lightmaps skipped: " + e.Message); ok = false; }
                yield return null;   // one per frame
            }
            if (ok) darkMaps = dm;
        }
        try { BuildEmergencyLights(); } catch (System.Exception e) { Debug.LogWarning("EmergencyLighting: lights skipped: " + e.Message); }
    }

    // A copy of one lightmap with the light scaled down. Scaling the colour channels scales the light the same way
    // for every lightmap encoding (RGBM, dLDR and HDR), so it looks the same in the editor and on the Quest.
    LightmapData DarkCopy(LightmapData src)
    {
        var tex = src.lightmapColor;
        if (tex == null) return src;
        int w = tex.width, h = tex.height;
        // HDR lightmaps need a float copy; the usual ones (RGBM, dLDR on the Quest) fit in 8 bits, which is
        // 4x less memory and fast to change in place (no big Color[] arrays, which froze the Quest at start).
        string f = tex.format.ToString();
        bool hdr = f.Contains("BC6H") || f.Contains("Half") || f.Contains("Float") || f.Contains("HDR");
        var rt = RenderTexture.GetTemporary(w, h, 0, hdr ? RenderTextureFormat.ARGBHalf : RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear);
        Graphics.Blit(tex, rt);
        var prev = RenderTexture.active;
        RenderTexture.active = rt;
        var copy = new Texture2D(w, h, hdr ? TextureFormat.RGBAHalf : TextureFormat.RGBA32, false, true);
        copy.ReadPixels(new Rect(0, 0, w, h), 0, 0, false);
        RenderTexture.active = prev;
        RenderTexture.ReleaseTemporary(rt);
        if (hdr)
        {
            var px = copy.GetPixels();
            for (int i = 0; i < px.Length; i++) { px[i].r *= DarkLevel; px[i].g *= DarkLevel; px[i].b *= DarkLevel; }
            copy.SetPixels(px);
        }
        else
        {
            var raw = copy.GetRawTextureData<byte>();   // r, g, b, a per pixel, no copy
            int k = Mathf.RoundToInt(DarkLevel * 256f);
            for (int i = 0; i < raw.Length; i += 4)
            {
                raw[i] = (byte)(raw[i] * k >> 8);
                raw[i + 1] = (byte)(raw[i + 1] * k >> 8);
                raw[i + 2] = (byte)(raw[i + 2] * k >> 8);
            }
        }
        copy.wrapMode = tex.wrapMode;
        copy.filterMode = tex.filterMode;
        copy.Apply(false, true);   // no longer readable: frees the CPU copy
        made.Add(copy);
        return new LightmapData { lightmapColor = copy, lightmapDir = src.lightmapDir, shadowMask = src.shadowMask };
    }

    void MakeDarkProbes()
    {
        var lp = LightmapSettings.lightProbes;
        if (lp == null) return;
        brightProbes = lp.bakedProbes;
        if (brightProbes == null || brightProbes.Length == 0) { brightProbes = null; return; }
        darkProbes = new UnityEngine.Rendering.SphericalHarmonicsL2[brightProbes.Length];
        for (int i = 0; i < brightProbes.Length; i++) darkProbes[i] = brightProbes[i] * DarkLevel;
    }

    void BuildEmergencyLights()
    {
        // Two dim, slightly warm emergency lights (battery units on the ceiling) and a green glow at the EXIT sign.
        AddLight("Emergency_Light_Room", new Vector3(-0.5f, 2.7f, 0f), new Color(1f, 0.93f, 0.8f), 0.9f, 5.5f);
        AddLight("Emergency_Light_ExitA", new Vector3(3.3f, 2.6f, -1.5f), new Color(1f, 0.93f, 0.8f), 0.9f, 4f);
        var signA = GameObject.Find("ExitSign_A");
        if (signA != null)
        {
            AddLight("ExitSign_Glow", signA.transform.position + new Vector3(-0.35f, -0.1f, 0f), new Color(0.2f, 1f, 0.35f), 1.6f, 3f);
            exitSign = signA.GetComponentsInChildren<Renderer>();
        }
        // The glowing ceiling panels go dark with the power.
        var lights = GameObject.Find("Lights");
        foreach (var r in FindObjectsByType<Renderer>(FindObjectsSortMode.None))
        {
            var m = r.sharedMaterial;
            if (m == null || !m.HasProperty("_EmissionColor")) continue;
            bool panel = m.name.StartsWith("M_LightPanel") || (lights != null && r.transform.IsChildOf(lights.transform));
            if (panel) panels.Add(r);
        }
    }

    void AddLight(string name, Vector3 pos, Color c, float intensity, float range)
    {
        var go = new GameObject(name);
        go.transform.position = pos;
        var l = go.AddComponent<Light>();
        l.type = LightType.Point;
        l.color = c;
        l.intensity = intensity;
        l.range = range;
        l.shadows = LightShadows.None;
        l.enabled = false;
        emergency.Add(l);
    }

    void Update()
    {
        var tm = TrainingManager.Instance;
        if (tm == null) return;
        if (tm.CurrentStep != lastStep)
        {
            lastStep = tm.CurrentStep;
            if (lastStep == TrainingStep.Evacuate && !dark) StartCoroutine(PowerCut());
            if (lastStep == TrainingStep.Report) { dark = false; ShowDark(false); }
        }
        if (!dark || flickering) return;
        // Past Exit A (outside the building) it is daylight.
        bool outside = head != null && head.position.x > 4.3f;
        ShowDark(!outside);
    }

    IEnumerator PowerCut()
    {
        dark = true;
        flickering = true;
        fogNormal = RenderSettings.fogColor;
        float[] steps = { 0.08f, 0.12f, 0.06f, 0.25f, 0.07f };
        bool on = true;
        foreach (float s in steps)
        {
            on = !on;
            ShowDark(on);
            yield return new WaitForSeconds(s);
        }
        ShowDark(true);
        yield return new WaitForSeconds(0.6f);
        foreach (var l in emergency) if (l != null) l.enabled = true;   // the battery lights come on a moment later
        flickering = false;
    }

    void ShowDark(bool d)
    {
        if (d == showingDark) return;
        showingDark = d;
        try
        {
            if (darkMaps != null) LightmapSettings.lightmaps = d ? darkMaps : brightMaps;
            if (darkProbes != null && LightmapSettings.lightProbes != null) LightmapSettings.lightProbes.bakedProbes = d ? darkProbes : brightProbes;
        }
        catch (System.Exception e) { Debug.LogWarning("EmergencyLighting: " + e.Message); darkMaps = null; darkProbes = null; }

        // Grey smoke would look lit up in a dark room: darken it too.
        if (dark) RenderSettings.fogColor = d ? fogNormal * 0.45f : fogNormal;

        foreach (var r in panels)
        {
            if (r == null) continue;
            var block = new MaterialPropertyBlock();
            r.GetPropertyBlock(block);
            if (d) block.SetColor("_EmissionColor", Color.black); else block.Clear();
            r.SetPropertyBlock(block);
        }
        if (exitSign != null)
            foreach (var r in exitSign)
            {
                if (r == null) continue;
                var block = new MaterialPropertyBlock();
                r.GetPropertyBlock(block);
                if (d) block.SetColor("_EmissionColor", new Color(0.1f, 0.9f, 0.25f) * 1.5f); else block.Clear();
                r.SetPropertyBlock(block);
            }
    }

    void OnDestroy()
    {
        // Put everything back (the lighting data belongs to the scene asset; never leave it dark).
        try
        {
            if (brightMaps != null && showingDark) LightmapSettings.lightmaps = brightMaps;
            if (brightProbes != null && LightmapSettings.lightProbes != null) LightmapSettings.lightProbes.bakedProbes = brightProbes;
        }
        catch { }
        if (dark) RenderSettings.fogColor = fogNormal;
        foreach (var t in made) if (t != null) Destroy(t);
    }
}
