using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

public enum FireKind { Electrical, Paper, Liquid }
public enum AgentVerdict { Best, Ok, Weak, Wrong }

// Fire types and fire spread (feature/realism branch). Adds itself to the scene like RealismPlus.
//  1. Each run picks a fire type, so the right extinguisher changes and the choice is a real decision:
//       Electrical (kettle or power strip)      -> CO2 best, dry powder works, water WRONG
//       Paper in the waste bin (Class A)        -> water best, dry powder works, CO2 does not cool it
//       Burning liquid by the printer (Class B) -> CO2 or dry powder, water WRONG (spreads it)
//  2. Fire spread: if the trainee hesitates, flames jump to the desk / floor next to the fire,
//     and the fire grows faster.
public class DrillScenario : MonoBehaviour
{
    public static bool RandomizeFireType = true;
    public const float SpreadAt = 0.6f;   // fire intensity (0..1) at which it spreads (about 35 s with no action)

    public static FireKind Kind { get; private set; } = FireKind.Electrical;
    public static bool Spread { get; private set; }

    // Called by RealismPlus.Awake at the start of every run, before the fire spot is chosen.
    public static void NewRun()
    {
        Spread = false;
        float r = Random.value;
        Kind = !RandomizeFireType ? FireKind.Electrical
             : r < 0.5f ? FireKind.Electrical
             : r < 0.75f ? FireKind.Paper
             : FireKind.Liquid;
#if UNITY_EDITOR
        // CS732 > Fire Type menu (editor only): force a type for testing or for the demo.
        int forced = UnityEditor.EditorPrefs.GetInt("CS732_FireType", -1);
        if (forced >= 0 && forced <= 2) Kind = (FireKind)forced;
#endif
    }

    // ---------- Rules ----------
    public static AgentVerdict Rate(ExtinguisherType t)
    {
        switch (Kind)
        {
            case FireKind.Paper:
                return t == ExtinguisherType.Water ? AgentVerdict.Best
                     : t == ExtinguisherType.DryPowder ? AgentVerdict.Ok : AgentVerdict.Weak;
            case FireKind.Liquid:
                return t == ExtinguisherType.Water ? AgentVerdict.Wrong : AgentVerdict.Best;
            default:
                return t == ExtinguisherType.CO2 ? AgentVerdict.Best
                     : t == ExtinguisherType.DryPowder ? AgentVerdict.Ok : AgentVerdict.Wrong;
        }
    }

    // Can this one still win the fight? (used when deciding that all suitable extinguishers are empty)
    public static bool IsSuitable(ExtinguisherType t) => Rate(t) == AgentVerdict.Best || Rate(t) == AgentVerdict.Ok;

    // ---------- Texts (every one has an Arabic line in Lang.cs) ----------
    public static string FireStartText
    {
        get
        {
            switch (Kind)
            {
                case FireKind.Paper: return "Fire! A damaged power bank thrown in the waste bin overheated and set the papers on fire.";
                case FireKind.Liquid: return "Fire! A perfume bottle tipped over next to a lit incense burner on the manager's desk and caught fire.";
                default:
                    return RealismPlus.FireAtPowerStrip
                        ? "Fire! The overloaded power strip overheated and caught fire."
                        : "Fire! The kettle overheated and the papers piled next to it caught fire.";
            }
        }
    }

    public static string ChooseText
    {
        get
        {
            switch (Kind)
            {
                case FireKind.Paper: return "The fire is small and Exit A is behind you. Grab the right extinguisher for a paper fire (Class A).";
                case FireKind.Liquid: return "The fire is small and Exit A is behind you. Grab the right extinguisher for a burning liquid (Class B).";
                default: return "The fire is small and Exit A is behind you. Grab the right extinguisher for an electrical fire.";
            }
        }
    }

    public static string PickMessage(ExtinguisherType t)
    {
        switch (Kind)
        {
            case FireKind.Paper:
                if (t == ExtinguisherType.Water) return "Correct. Water is the best choice for burning paper, wood and cloth (Class A). It cools the fire so it does not start again.";
                if (t == ExtinguisherType.DryPowder) return "Dry powder works on paper fires too, but it makes a mess and does not cool like water. Water is better here.";
                return "Not a good choice. CO2 does not cool burning paper, so the fire can start again. Water is the right choice here.";
            case FireKind.Liquid:
                if (t == ExtinguisherType.CO2) return "Correct. CO2 smothers a burning liquid (Class B) and leaves no residue.";
                if (t == ExtinguisherType.DryPowder) return "Correct. Dry powder quickly knocks down a burning liquid (Class B).";
                return "Wrong! Water spreads a burning liquid and makes the fire bigger. Put it down and pick another one.";
            default:
                if (t == ExtinguisherType.CO2) return "Correct. CO2 is the best choice for electrical fires and leaves no residue. Do not hold the horn, it gets very cold.";
                if (t == ExtinguisherType.DryPowder) return "This works on electrical fires, but the powder makes it hard to see and damages computers. CO2 is better here.";
                return "Wrong! Water conducts electricity. Never use water on an electrical fire. Put it down and pick another one.";
        }
    }

    public static string PickMistake(ExtinguisherType t)
    {
        if (Kind == FireKind.Paper) return "Picked CO2 for a paper fire";
        if (Kind == FireKind.Liquid) return "Picked water for a burning liquid";
        return "Picked water for an electrical fire";
    }

    public static string SprayMistake => Kind == FireKind.Liquid ? "Sprayed water on a burning liquid" : "Sprayed water on an electrical fire";

    public static string SprayWrongHint => Kind == FireKind.Liquid
        ? "Water spreads the burning liquid and makes the fire bigger!"
        : "Water on an electrical fire makes it worse and can shock you!";

    public const string SprayWeakHint = "CO2 does not cool burning paper. Water or dry powder works better.";

    // Hint for the Choose step (the AI instructor's stuck hint). null = use the one in TrainingContent.json.
    public static string ChooseHint
    {
        get
        {
            if (Kind == FireKind.Paper) return "This is a paper fire (Class A). Read the labels: which one cools burning paper?";
            if (Kind == FireKind.Liquid) return "This is a burning liquid (Class B). Read the labels: which ones are safe for liquids?";
            return null;
        }
    }

    // For the AI instructor's progress summary.
    public static string AIDescription
    {
        get
        {
            switch (Kind)
            {
                case FireKind.Paper: return "papers in the waste bin, set on fire by a damaged power bank someone threw away (a paper fire, Class A: water is best, dry powder works, CO2 does not cool it)";
                case FireKind.Liquid: return "perfume (mostly alcohol) that spilled next to a lit incense burner on the manager's desk (a burning liquid, Class B: CO2 or dry powder, never water)";
                default:
                    return (RealismPlus.FireAtPowerStrip ? "the overloaded power strip" : "the kettle and the papers next to it")
                           + " (an electrical fire: CO2 is best, dry powder works, never water)";
            }
        }
    }

    public const string SpreadWarning = "The fire is spreading! Act fast, or stop and evacuate.";
    public const string SpreadMistake = "Waited too long: the fire spread";

    // ---------- Install ----------
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Install()
    {
        AddToScene();
        UnityEngine.SceneManagement.SceneManager.sceneLoaded += (scene, mode) => AddToScene();
    }

    static void AddToScene()
    {
        if (FindAnyObjectByType<DrillScenario>() == null)
            new GameObject("DrillScenario").AddComponent<DrillScenario>();
    }

    static void Safe(System.Action step)
    {
        try { step(); }
        catch (System.Exception e) { Debug.LogWarning("DrillScenario: " + step.Method.Name + " skipped: " + e.Message); }
    }

    FireController fire;
    Material baseMat;

    IEnumerator Start()
    {
        // Wait for FireDrillExtras (places the fire at the kettle) and RealismPlus (power strip) to finish.
        yield return null; yield return null; yield return null;
        var tm = TrainingManager.Instance;
        fire = tm != null ? tm.fire : FindAnyObjectByType<FireController>();
        baseMat = SafetyOfficer.FindLitMaterial();
        if (Kind == FireKind.Paper) Safe(PutFireInBin);
        // The incense burner and perfume are on the manager's desk in every run (a 4th hazard to find);
        // only in a liquid-fire run has the perfume tipped over and caught fire.
        Safe(BuildIncenseCorner);
        Debug.Log("DrillScenario: this run's fire is " + Kind + (Kind == FireKind.Electrical && RealismPlus.FireAtPowerStrip ? " (power strip)" : ""));
    }

    // ---------- Fire spots ----------
    void PutFireInBin()
    {
        GameObject bin = GameObject.Find("TrashCan_2");
        if (bin == null)
            foreach (var t in FindObjectsByType<Transform>(FindObjectsSortMode.None))
                if (t.name.StartsWith("TrashCan")) { bin = t.gameObject; break; }
        if (bin == null || fire == null) { Kind = FireKind.Electrical; return; }


        Bounds b = new Bounds(bin.transform.position, Vector3.zero);
        foreach (var r in bin.GetComponentsInChildren<Renderer>()) b.Encapsulate(r.bounds);
        Vector3 top = new Vector3(b.center.x, b.max.y, b.center.z);
        fire.transform.position = top;   // on the rim, so the spray is not stopped by the bin itself

        // The bin's lid is open: a dark opening on top, papers sticking out of it, the power bank on the papers.
        var parent = new GameObject("Bin_Papers").transform;
        parent.position = top;
        float rad = Mathf.Min(b.size.x, b.size.z) * 0.42f;
        // the inside of the bin, seen through the open top: well inside the rim, dark grey (not a black plate)
        SafetyOfficer.P(PrimitiveType.Cylinder, parent, "Bin_Opening", new Vector3(0f, 0.002f, 0f), new Vector3(rad * 1.45f, 0.001f, rad * 1.45f),
            SafetyOfficer.Tint(baseMat, new Color(0.16f, 0.16f, 0.15f)));
        var paper = SafetyOfficer.Tint(baseMat, Color.white);
        var paperGrey = paper;   // all sheets plain white
        // Thin sheets, bent and sticking up at different angles (not thick cubes).
        for (int i = 0; i < 6; i++)
        {
            float a = i * 60f + Random.Range(-15f, 15f);
            Vector3 off = Quaternion.Euler(0f, a, 0f) * Vector3.forward * rad * 0.45f;
            var sh = SafetyOfficer.P(PrimitiveType.Cube, parent, "Paper_Sheet_" + i, off + Vector3.up * 0.025f,
                new Vector3(0.11f, 0.002f, 0.08f), i % 2 == 0 ? paper : paperGrey);
            sh.transform.localRotation = Quaternion.Euler(Random.Range(35f, 70f), a, Random.Range(-20f, 20f));
        }
        // Two small crumpled balls.
        for (int i = 0; i < 2; i++)
        {
            var ball = SafetyOfficer.P(PrimitiveType.Sphere, parent, "Paper_Ball_" + i,
                new Vector3(i == 0 ? -0.04f : 0.05f, 0.02f, i == 0 ? 0.03f : -0.035f), new Vector3(0.05f, 0.04f, 0.045f), paper);
            ball.transform.localRotation = Random.rotation;
        }
        // The cause, easy to see: a black power bank lying on top, with a silver end and a white cable.
        var bank = SafetyOfficer.P(PrimitiveType.Cube, parent, "PowerBank", new Vector3(0.005f, 0.045f, 0f), new Vector3(0.075f, 0.024f, 0.14f),
            SafetyOfficer.Tint(baseMat, new Color(0.1f, 0.1f, 0.12f)));
        bank.transform.localRotation = Quaternion.Euler(12f, 30f, -6f);
        SafetyOfficer.P(PrimitiveType.Cube, bank.transform, "End", new Vector3(0f, 0f, 0.48f), new Vector3(1.02f, 1.05f, 0.06f),
            SafetyOfficer.Tint(baseMat, new Color(0.75f, 0.76f, 0.78f)));
        SafetyOfficer.P(PrimitiveType.Cube, bank.transform, "LED", new Vector3(0.25f, 0.52f, 0.35f), new Vector3(0.12f, 0.06f, 0.05f),
            SafetyOfficer.Tint(baseMat, new Color(0.9f, 0.3f, 0.1f)));
        var cable = SafetyOfficer.P(PrimitiveType.Cylinder, bank.transform, "Cable", new Vector3(0f, 0f, 0.9f), new Vector3(0.08f, 0.4f, 0.08f),
            SafetyOfficer.Tint(baseMat, new Color(0.92f, 0.92f, 0.92f)));
        cable.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
    }

    // A perfume bottle (perfume is mostly alcohol) tipped over next to a lit incense burner (mabkhara)
    // on the manager's corner desk, on the Exit B side of the room.
    void BuildIncenseCorner()
    {
        bool spilled = Kind == FireKind.Liquid;
        if (fire == null) { if (spilled) Kind = FireKind.Electrical; return; }
        var laptop = GameObject.Find("Laptop_Desk3");
        var desk = GameObject.Find("Desk_Corner");
        if (laptop == null && desk == null) { if (spilled) Kind = FireKind.Electrical; return; }
        Vector3 L = laptop != null ? laptop.transform.position : desk.transform.position + Vector3.up * 0.96f;
        float top = laptop != null ? laptop.transform.position.y : 0.96f;

        // Things standing on the desk (laptop, monitor, keyboard, plant...). Many have no collider, so use their shapes.
        var onDesk = new List<Bounds>();
        foreach (var r in FindObjectsByType<Renderer>(FindObjectsSortMode.None))
        {
            Bounds rb = r.bounds;
            if (rb.min.y < top - 0.06f || rb.min.y > top + 0.25f) continue;          // not standing on the desk top
            if (rb.size.x > 1.6f || rb.size.z > 1.6f) continue;                     // the desk itself or a wall
            if (r.GetComponent<ParticleSystemRenderer>() != null) continue;
            rb.Expand(new Vector3(0.12f, 0f, 0.12f));                                // keep a little gap
            onDesk.Add(rb);
        }
        bool OnDesk(Collider c) => desk == null || c.transform.IsChildOf(desk.transform);
        bool Clear(Vector3 p)
        {
            var probe = new Bounds(p + Vector3.up * 0.08f, new Vector3(0.3f, 0.16f, 0.3f));
            foreach (var b in onDesk) if (b.Intersects(probe)) return false;
            return true;
        }

        // Where it goes (the Kenney desks have no colliders, so the desk top cannot be found with a ray):
        //  1. an empty GameObject named "IncenseSpot" in the scene, if you placed one (exact control), or
        //  2. on the desk top between the laptop and the desktop screen, or
        //  3. in the gap between the keyboard and mouse, or just beside the laptop.
        Vector3 spot;
        var marker = GameObject.Find("IncenseSpot");
        var kb = GameObject.Find("Keyboard_Desk3");
        var mouse = GameObject.Find("Mouse_Desk3");
        var screen = GameObject.Find("Screen_Desk3");
        if (marker != null)
        {
            spot = marker.transform.position;
        }
        else if (screen != null && laptop != null && TryBounds(screen, out var sB) && TryBounds(laptop, out var lB))
        {
            // Between the laptop and the desktop screen, in the gap between their edges.
            bool sLeft = sB.center.x < lB.center.x;
            float x = sLeft ? (sB.max.x + lB.min.x) * 0.5f : (lB.max.x + sB.min.x) * 0.5f;
            spot = new Vector3(x, top, (sB.center.z + lB.center.z) * 0.5f);
            // Not on the keyboard or the mouse: move back toward the screen's row until it is clear.
            for (int i = 0; i < 6; i++)
            {
                bool hits = false;
                var probe = new Bounds(spot + Vector3.up * 0.05f, new Vector3(0.22f, 0.1f, 0.22f));
                if (kb != null && TryBounds(kb, out var k2) && k2.Intersects(probe)) hits = true;
                if (mouse != null && TryBounds(mouse, out var m2) && m2.Intersects(probe)) hits = true;
                if (!hits) break;
                spot.z = Mathf.MoveTowards(spot.z, sB.center.z, 0.06f);
            }
        }
        else if (kb != null && mouse != null && TryBounds(kb, out var kbB) && TryBounds(mouse, out var mB))
        {
            bool kbLeft = kbB.center.x < mB.center.x;
            float gapA = kbLeft ? kbB.max.x : mB.max.x, gapB = kbLeft ? mB.min.x : kbB.min.x;
            spot = new Vector3((gapA + gapB) * 0.5f, top, (kbB.center.z + mB.center.z) * 0.5f);
            if (gapB - gapA < 0.28f) spot = new Vector3(L.x, top, L.z) + Vector3.forward * 0.45f;   // no room between them
        }
        else spot = new Vector3(L.x, top, L.z) + Vector3.forward * 0.45f;
        spot.y = marker != null ? spot.y : top;
        Debug.Log("DrillScenario: perfume and incense burner at " + spot);

        var root = new GameObject("Perfume_And_Incense").transform;
        root.position = spot;
        Vector3 toRoom = -spot; toRoom.y = 0f;
        root.rotation = Quaternion.LookRotation(toRoom.sqrMagnitude > 0.01f ? toRoom.normalized : Vector3.forward);

        Material gold = Glossy(new Color(0.83f, 0.66f, 0.28f));
        Material wood = SafetyOfficer.Tint(baseMat, new Color(0.30f, 0.16f, 0.09f));
        Material darkWood = SafetyOfficer.Tint(baseMat, new Color(0.18f, 0.09f, 0.05f));
        Material coal = SafetyOfficer.Tint(baseMat, new Color(1f, 0.35f, 0.08f));
        if (coal != null && coal.HasProperty("_EmissionColor")) { coal.EnableKeyword("_EMISSION"); coal.SetColor("_EmissionColor", new Color(1f, 0.3f, 0.05f) * 2.5f); }
        Material ash = SafetyOfficer.Tint(baseMat, new Color(0.22f, 0.21f, 0.2f));
        Material incense = SafetyOfficer.Tint(baseMat, new Color(0.25f, 0.13f, 0.06f));
        Material glass = Glossy(new Color(0.62f, 0.25f, 0.12f));     // deep amber glass
        Material puddle = Glossy(new Color(0.55f, 0.45f, 0.33f));   // clear perfume: a shiny wet patch a little darker than the desk
        if (puddle != null && puddle.HasProperty("_Smoothness")) puddle.SetFloat("_Smoothness", 0.97f);

        // ---- Incense burner (mabkhara): square wooden base, narrow waist, wide square top bowl, gold trim. ----
        var burner = new GameObject("Mabkhara").transform;
        burner.SetParent(root, false);
        burner.localPosition = new Vector3(-0.13f, 0f, -0.07f);
        burner.localRotation = Quaternion.Euler(0f, 20f, 0f);
        SafetyOfficer.P(PrimitiveType.Cube, burner, "Foot", new Vector3(0f, 0.01f, 0f), new Vector3(0.11f, 0.02f, 0.11f), darkWood);
        SafetyOfficer.P(PrimitiveType.Cube, burner, "Foot_Trim", new Vector3(0f, 0.022f, 0f), new Vector3(0.112f, 0.006f, 0.112f), gold);
        SafetyOfficer.P(PrimitiveType.Cube, burner, "Lower", new Vector3(0f, 0.045f, 0f), new Vector3(0.075f, 0.04f, 0.075f), wood);
        SafetyOfficer.P(PrimitiveType.Cube, burner, "Waist", new Vector3(0f, 0.08f, 0f), new Vector3(0.045f, 0.03f, 0.045f), darkWood);
        SafetyOfficer.P(PrimitiveType.Cube, burner, "Waist_Band", new Vector3(0f, 0.08f, 0f), new Vector3(0.05f, 0.008f, 0.05f), gold);
        SafetyOfficer.P(PrimitiveType.Cube, burner, "Upper", new Vector3(0f, 0.11f, 0f), new Vector3(0.085f, 0.03f, 0.085f), wood);
        SafetyOfficer.P(PrimitiveType.Cube, burner, "Bowl", new Vector3(0f, 0.135f, 0f), new Vector3(0.12f, 0.02f, 0.12f), wood);
        foreach (var e in new[] { new Vector3(0f, 0f, 0.06f), new Vector3(0f, 0f, -0.06f), new Vector3(0.06f, 0f, 0f), new Vector3(-0.06f, 0f, 0f) })
        {
            bool alongX = e.z != 0f;
            SafetyOfficer.P(PrimitiveType.Cube, burner, "Bowl_Trim", new Vector3(e.x, 0.147f, e.z),
                alongX ? new Vector3(0.124f, 0.006f, 0.006f) : new Vector3(0.006f, 0.006f, 0.124f), gold);
        }
        foreach (float sx in new[] { -1f, 1f })
            foreach (float sz in new[] { -1f, 1f })
                SafetyOfficer.P(PrimitiveType.Sphere, burner, "Stud", new Vector3(sx * 0.038f, 0.05f, sz * 0.038f), Vector3.one * 0.012f, gold);
        SafetyOfficer.P(PrimitiveType.Cylinder, burner, "Ash", new Vector3(0f, 0.146f, 0f), new Vector3(0.09f, 0.004f, 0.09f), ash);
        SafetyOfficer.P(PrimitiveType.Sphere, burner, "Coal", new Vector3(0.008f, 0.152f, 0f), new Vector3(0.04f, 0.018f, 0.035f), coal);
        SafetyOfficer.P(PrimitiveType.Cube, burner, "Bakhoor_1", new Vector3(-0.012f, 0.163f, 0.006f), new Vector3(0.014f, 0.006f, 0.01f), incense)
            .transform.localRotation = Quaternion.Euler(0f, 30f, 10f);
        SafetyOfficer.P(PrimitiveType.Cube, burner, "Bakhoor_2", new Vector3(0.016f, 0.162f, -0.008f), new Vector3(0.012f, 0.006f, 0.01f), incense)
            .transform.localRotation = Quaternion.Euler(0f, -20f, -8f);
        var glow = new GameObject("Coal_Glow").AddComponent<Light>();
        glow.transform.SetParent(burner, false);
        glow.transform.localPosition = new Vector3(0f, 0.2f, 0f);
        glow.type = LightType.Point; glow.color = new Color(1f, 0.45f, 0.15f); glow.range = 0.6f; glow.intensity = 0.8f; glow.shadows = LightShadows.None;
        IncenseSmoke(burner, new Vector3(0f, 0.17f, 0f));
        UseBlenderMabkhara(burner, wood, darkWood, gold);   // our Blender model, if it is in Resources/Models

        // ---- Perfume bottle (Arabic oud style): round amber glass body, gold collar, tall gold cap. Lying on its side. ----
        var bottle = new GameObject("Perfume").transform;
        bottle.SetParent(root, false);
        if (spilled)
        {
            bottle.localPosition = new Vector3(0.09f, 0.032f, 0.03f);
            bottle.localRotation = Quaternion.Euler(0f, -35f, 90f);   // on its side, the cap toward the puddle
        }
        else
        {
            bottle.localPosition = new Vector3(0.1f, 0.0375f, 0.02f);  // standing up, right next to the burner
            bottle.localRotation = Quaternion.Euler(0f, -35f, 0f);
        }
        SafetyOfficer.P(PrimitiveType.Sphere, bottle, "Glass", Vector3.zero, new Vector3(0.065f, 0.075f, 0.04f), glass);
        SafetyOfficer.P(PrimitiveType.Cylinder, bottle, "Base_Ring", new Vector3(0f, -0.036f, 0f), new Vector3(0.04f, 0.004f, 0.03f), gold);
        SafetyOfficer.P(PrimitiveType.Cylinder, bottle, "Neck", new Vector3(0f, 0.045f, 0f), new Vector3(0.018f, 0.01f, 0.018f), gold);
        SafetyOfficer.P(PrimitiveType.Cylinder, bottle, "Collar", new Vector3(0f, 0.057f, 0f), new Vector3(0.03f, 0.004f, 0.03f), gold);
        SafetyOfficer.P(PrimitiveType.Cylinder, bottle, "Cap", new Vector3(0f, 0.08f, 0f), new Vector3(0.022f, 0.02f, 0.022f), gold);
        SafetyOfficer.P(PrimitiveType.Sphere, bottle, "Cap_Top", new Vector3(0f, 0.104f, 0f), new Vector3(0.026f, 0.03f, 0.026f), gold);
        SafetyOfficer.P(PrimitiveType.Sphere, bottle, "Cap_Tip", new Vector3(0f, 0.124f, 0f), Vector3.one * 0.01f, gold);
        // The perfume that ran out of the cap toward the burner: a thin, uneven wet patch (a few overlapping blobs).
        Vector3[] blobPos = { new Vector3(-0.025f, 0.0012f, -0.045f), new Vector3(-0.07f, 0.0014f, -0.06f), new Vector3(0.002f, 0.0013f, -0.035f), new Vector3(-0.05f, 0.0011f, -0.025f) };
        Vector3[] blobSize = { new Vector3(0.11f, 0.001f, 0.07f), new Vector3(0.07f, 0.001f, 0.05f), new Vector3(0.045f, 0.001f, 0.035f), new Vector3(0.04f, 0.001f, 0.03f) };
        float[] blobYaw = { 20f, -15f, 40f, 70f };
        for (int i = 0; i < blobPos.Length && spilled; i++)
            SafetyOfficer.P(PrimitiveType.Cylinder, root, "Spill_" + i, blobPos[i], blobSize[i], puddle)
                .transform.localRotation = Quaternion.Euler(0f, blobYaw[i], 0f);

        if (spilled) fire.transform.position = root.TransformPoint(new Vector3(-0.03f, 0.004f, -0.05f));
        Safe(() => MakeIncenseHazard(root));
    }

    // ---------- The mabkhara modeled in Blender ----------
    // If Assets/Resources/Models/Mabkhara.fbx exists, it replaces the body built from shapes above (the coal,
    // the incense, the glow and the smoke stay, moved to the top of the model). Without the file, nothing changes.
    // Materials named "Gold", "DarkWood" or "Wood" in Blender get the app's matching colours.
    static readonly string[] ShapeBody = { "Foot", "Foot_Trim", "Lower", "Waist", "Waist_Band", "Upper", "Bowl", "Bowl_Trim", "Stud" };
    const float MabkharaHeight = 0.15f;

    void UseBlenderMabkhara(Transform burner, Material wood, Material darkWood, Material gold)
    {
        var prefab = Resources.Load<GameObject>("Models/Mabkhara");
        if (prefab == null) return;
        var model = Instantiate(prefab, burner);
        model.name = "Mabkhara_Blender";
        model.transform.localPosition = Vector3.zero;
        model.transform.localRotation = Quaternion.identity;
        foreach (var c in model.GetComponentsInChildren<Collider>()) Destroy(c);
        var renderers = model.GetComponentsInChildren<Renderer>();
        if (renderers.Length == 0) { Destroy(model); return; }

        // Same size as before (15 cm tall), standing on the desk, centred on the old one.
        Bounds b = WorldBounds(renderers);
        if (b.size.y < 0.0001f) { Destroy(model); return; }
        model.transform.localScale *= MabkharaHeight / b.size.y;
        b = WorldBounds(renderers);
        model.transform.position += new Vector3(burner.position.x - b.center.x, burner.position.y - b.min.y, burner.position.z - b.center.z);

        foreach (var r in renderers)
        {
            var ms = r.sharedMaterials;
            for (int i = 0; i < ms.Length; i++)
            {
                string n = ms[i] != null ? ms[i].name.ToLowerInvariant() : "";
                if (n.Contains("gold")) ms[i] = gold;
                else if (n.Contains("dark")) ms[i] = darkWood;
                else if (n.Contains("wood") || ms[i] == null || !ms[i].shader.name.Contains("Universal")) ms[i] = wood;
            }
            r.sharedMaterials = ms;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        // Remove the old body; lift the ash, coal, incense, glow and smoke into the new bowl.
        float lift = (MabkharaHeight - 0.012f) - 0.146f;
        foreach (Transform child in burner)
        {
            if (child == model.transform) continue;
            if (System.Array.IndexOf(ShapeBody, child.name) >= 0) Destroy(child.gameObject);
            else child.localPosition += Vector3.up * lift;
        }
        Debug.Log("DrillScenario: using the Blender mabkhara model.");
    }

    static Bounds WorldBounds(Renderer[] rs)
    {
        Bounds b = rs[0].bounds;
        for (int i = 1; i < rs.Length; i++) b.Encapsulate(rs[i].bounds);
        return b;
    }

    // ---------- The incense burner as a hazard to find during the inspection ----------
    public const string IncenseHazardName = "Incense burner next to perfume";
    public const string IncenseHazardText = "A lit incense burner right next to perfume. Perfume is mostly alcohol and catches fire easily. Keep burners away from anything that can burn, and never leave them burning alone.";
    BoxCollider incenseBox;

    void MakeIncenseHazard(Transform corner)
    {
        var go = new GameObject("Hazard_Incense");
        go.SetActive(false);   // set everything up before the interactable wakes up
        go.transform.SetPositionAndRotation(corner.position, corner.rotation);
        incenseBox = go.AddComponent<BoxCollider>();
        incenseBox.center = new Vector3(-0.02f, 0.1f, -0.02f);
        incenseBox.size = new Vector3(0.45f, 0.26f, 0.38f);
        var it = go.AddComponent<XRSimpleInteractable>();
        it.colliders.Clear();
        it.colliders.Add(incenseBox);
        var spot = go.AddComponent<HazardSpot>();
        spot.hazardName = IncenseHazardName;
        spot.explanation = IncenseHazardText;

        // The same green outline ring the other hazards show when found.
        foreach (var other in FindObjectsByType<HazardSpot>(FindObjectsSortMode.None))
        {
            if (other == spot || other.highlightRing == null) continue;
            var ring = Instantiate(other.highlightRing, go.transform);
            ring.name = "HighlightRing";
            ring.transform.localPosition = new Vector3(-0.02f, 0.004f, -0.02f);
            ring.transform.localRotation = Quaternion.identity;
            Vector3 ls = other.highlightRing.transform.lossyScale;
            ring.transform.localScale = new Vector3(0.5f, ls.y, 0.5f);
            // The desk is brightly lit and the coal glows orange, so the copied ring looked white there:
            // give it its own strong green that glows a little.
            foreach (var r in ring.GetComponentsInChildren<Renderer>())
            {
                var m = new Material(r.sharedMaterial);
                var green = new Color(0.1f, 0.85f, 0.25f, 1f);
                if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", green);
                if (m.HasProperty("_Color")) m.SetColor("_Color", green);
                if (m.HasProperty("_EmissionColor")) { m.EnableKeyword("_EMISSION"); m.SetColor("_EmissionColor", new Color(0.05f, 0.55f, 0.15f)); }
                if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0f);
                r.sharedMaterial = m;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            ring.SetActive(false);
            spot.highlightRing = ring;
            break;
        }
        it.selectEntered.AddListener(args =>
        {
            var tm = TrainingManager.Instance;
            if (tm == null || tm.CurrentStep != TrainingStep.Inspection) return;
            spot.Found();
            var hand = args.interactorObject as XRBaseInputInteractor;
            if (hand != null) hand.SendHapticImpulse(0.4f, 0.08f);
        });
        go.SetActive(true);
    }

    // The start panel and the inspection count 4 hazards (before the language system reads the start text).
    void Awake()
    {
        var tm = TrainingManager.Instance;
        if (tm != null) tm.hazardsToFind = 4;
        var start = GameObject.Find("UI_Start");
        if (start != null)
            foreach (var t in start.GetComponentsInChildren<TMPro.TMP_Text>(true))
                if (t.text.Contains("Find 3 fire hazards")) t.text = t.text.Replace("Find 3 fire hazards", "Find 4 fire hazards");
    }


    // A thin, slow wisp of incense smoke from the burner (uses the fire smoke's material, which is in the build).
    void IncenseSmoke(Transform parent, Vector3 localPos)
    {
        Material mat = null;
        if (fire != null && fire.smokeEffect != null)
        {
            var pr = fire.smokeEffect.GetComponent<ParticleSystemRenderer>();
            if (pr != null) mat = pr.sharedMaterial;
        }
        if (mat == null) return;
        var go = new GameObject("Incense_Smoke");
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        go.transform.rotation = Quaternion.Euler(-90f, 0f, 0f);   // up
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.loop = true;
        main.startLifetime = new ParticleSystem.MinMaxCurve(2f, 3f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.06f, 0.1f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.03f, 0.06f);
        main.startColor = new Color(0.85f, 0.85f, 0.85f, 0.35f);
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 40;
        var em = ps.emission; em.rateOverTime = 8f;
        var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Cone; sh.angle = 6f; sh.radius = 0.01f;
        var sz = ps.sizeOverLifetime; sz.enabled = true; sz.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.6f, 1f, 2.5f));
        var col = ps.colorOverLifetime; col.enabled = true;
        var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                  new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.2f), new GradientAlphaKey(0f, 1f) });
        col.color = g;
        go.GetComponent<ParticleSystemRenderer>().sharedMaterial = mat;
        ps.Play();
    }


    static bool TryBounds(GameObject go, out Bounds b)
    {
        b = default;
        bool any = false;
        foreach (var r in go.GetComponentsInChildren<Renderer>())
        {
            if (!any) { b = r.bounds; any = true; } else b.Encapsulate(r.bounds);
        }
        return any;
    }

    Material Glossy(Color c)
    {
        var m = SafetyOfficer.Tint(baseMat, c);
        if (m != null && m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.9f);
        return m;
    }

    // ---------- Fire spread ----------
    GameObject spreadFx;
    ParticleSystem spreadPs;
    Light spreadLight;
    float spreadLevel, spreadBaseSize, spreadMaxEmission;

    void Update()
    {
        var tm = TrainingManager.Instance;
        if (tm == null || fire == null) return;
        // After the inspection the burner's hazard box must not stop the spray from reaching a fire there.
        if (incenseBox != null && incenseBox.enabled && tm.CurrentStep >= TrainingStep.RaiseAlarm) incenseBox.enabled = false;

        if (!Spread && fire.Intensity >= SpreadAt &&
            (tm.CurrentStep == TrainingStep.RaiseAlarm || tm.CurrentStep == TrainingStep.ChooseExtinguisher || tm.CurrentStep == TrainingStep.Extinguish))
        {
            Spread = true;
            Safe(StartSpread);
            fire.growPerSecond *= 1.5f;   // a bigger fire grows faster
            tm.RecordMistake(SpreadMistake);
            if (tm.ui != null) tm.ui.ShowFeedback(false, SpreadWarning);
        }

        if (spreadPs == null) return;
        spreadLevel = Mathf.MoveTowards(spreadLevel, 1f, Time.deltaTime / 6f);   // grows over about 6 s
        float k = spreadLevel * Mathf.Clamp01(fire.Intensity / SpreadAt);         // and shrinks when the main fire is fought
        var em = spreadPs.emission;
        em.rateOverTime = spreadMaxEmission * 0.7f * k;
        var main = spreadPs.main;
        main.startSizeMultiplier = spreadBaseSize * Mathf.Lerp(0.3f, 1.1f, k);
        if (spreadLight != null) spreadLight.intensity = 2.5f * k;
        if (fire.Intensity <= 0f && spreadPs.isPlaying)
        {
            spreadPs.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            if (spreadLight != null) spreadLight.enabled = false;
        }
    }

    void StartSpread()
    {
        if (fire.fireEffect == null) return;
        Vector3 p = fire.transform.position;
        Vector3 spot = p + Vector3.right * 0.5f;
        bool found = false;
        int start = Random.Range(0, 8);
        for (int i = 0; i < 8 && !found; i++)
        {
            float a = ((start + i) % 8) * 45f;
            Vector3 dir = Quaternion.Euler(0f, a, 0f) * Vector3.forward;
            Vector3 c = p + dir * 0.55f;
            // Same surface (desk top or floor), not inside a wall.
            if (!Physics.Raycast(c + Vector3.up * 1.0f, Vector3.down, out var hit, 2.5f, ~0, QueryTriggerInteraction.Ignore)) continue;
            if (hit.collider.transform.IsChildOf(fire.transform)) continue;
            if (Mathf.Abs(hit.point.y - p.y) > 0.3f) continue;
            if (Physics.CheckSphere(hit.point + Vector3.up * 0.18f, 0.1f, ~0, QueryTriggerInteraction.Ignore)) continue;
            spot = hit.point;
            found = true;
        }

        spreadFx = Instantiate(fire.fireEffect.gameObject, spot, fire.fireEffect.transform.rotation);
        spreadFx.name = "FireSpread";
        foreach (var c in spreadFx.GetComponentsInChildren<Collider>()) Destroy(c);
        spreadPs = spreadFx.GetComponent<ParticleSystem>();
        if (spreadPs == null) { Destroy(spreadFx); return; }
        spreadBaseSize = fire.fireEffect.main.startSizeMultiplier;
        spreadMaxEmission = fire.maxEmission;
        spreadPs.Play();

        var lg = new GameObject("FireSpread_Light");
        lg.transform.SetParent(spreadFx.transform, false);
        lg.transform.position = spot + Vector3.up * 0.4f;
        spreadLight = lg.AddComponent<Light>();
        spreadLight.type = LightType.Point;
        spreadLight.color = new Color(1f, 0.45f, 0.15f);
        spreadLight.range = 2f;
        spreadLight.intensity = 0f;
        spreadLight.shadows = LightShadows.None;
    }
}
