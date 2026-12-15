using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

// More realism, added on the feature/realism branch. Like FireDrillExtras, it adds itself to the scene
// when the game starts (no Inspector setup needed) and finds the objects by their names.
//  1. Haptics: the controller vibrates when you grab, pull the pin, spray, press the alarm, find a hazard,
//     pick water by mistake, or empty an extinguisher.
//  2. Randomized runs: the three extinguishers swap places on the wall, and the fire starts either at the
//     kettle or at the overloaded power strip (both electrical, so CO2 is still the right choice).
//     A repeat run then tests what the trainee learned, not what they remember.
//  3. Voice: VoiceGuide (below) plays the recorded instructions from Resources/Voice.
public class RealismPlus : MonoBehaviour
{
    // ---------- Settings ----------
    public static bool RandomizeExtinguishers = true;
    public static bool RandomizeFireSpot = true;

    // Chosen once per run. FireDrillExtras and TrainingManager read it.
    public static bool FireAtPowerStrip { get; private set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Install()
    {
        AddToScene();
        UnityEngine.SceneManagement.SceneManager.sceneLoaded += (scene, mode) => AddToScene();
    }

    static void AddToScene()
    {
        if (FindAnyObjectByType<RealismPlus>() == null)
            new GameObject("RealismPlus").AddComponent<RealismPlus>();
    }

    Extinguisher[] exts;
    readonly Dictionary<Extinguisher, XRBaseInputInteractor> holder = new Dictionary<Extinguisher, XRBaseInputInteractor>();
    readonly Dictionary<Extinguisher, bool> wasEmpty = new Dictionary<Extinguisher, bool>();
    float nextSprayPulse;
    TrainingStep lastStep;

    // Awake runs before FireDrillExtras.Start, so it remembers the shuffled places as the "home" places.
    void Awake()
    {
        DrillScenario.NewRun();   // fire type for this run (electrical, paper or liquid)
        FireAtPowerStrip = RandomizeFireSpot && DrillScenario.Kind == FireKind.Electrical && Random.value < 0.5f;
        Safe(ShuffleExtinguishers);
    }

    IEnumerator Start()
    {
        Safe(HookHaptics);
        Safe(TuneSpatialAudio);
        yield return null;   // let FireDrillExtras.Start finish first (it places the fire and the power strip)
        yield return null;
        if (FireAtPowerStrip) Safe(MoveFireToPowerStrip);
    }

    static void Safe(System.Action step)
    {
        try { step(); }
        catch (System.Exception e) { Debug.LogWarning("RealismPlus: " + step.Method.Name + " skipped: " + e.Message); }
    }

    // ---------- 2. Randomized runs ----------
    void ShuffleExtinguishers()
    {
        if (!RandomizeExtinguishers) return;
        string[] names = { "CO2", "Powder", "Water" };
        var ext = new List<Transform>();
        var bracket = new List<Transform>();
        foreach (var n in names)
        {
            var e = GameObject.Find("Extinguisher_" + n);
            if (e == null) return;   // not this scene: do nothing
            ext.Add(e.transform);
            var b = GameObject.Find("Bracket_" + n);
            bracket.Add(b != null ? b.transform : null);
        }

        var pos = new Vector3[3];
        var rot = new Quaternion[3];
        for (int i = 0; i < 3; i++) { pos[i] = ext[i].position; rot[i] = ext[i].rotation; }

        // A random order that is different from the original one.
        int[] order = { 0, 1, 2 };
        do
        {
            for (int i = 2; i > 0; i--) { int j = Random.Range(0, i + 1); (order[i], order[j]) = (order[j], order[i]); }
        } while (order[0] == 0 && order[1] == 1 && order[2] == 2);

        for (int i = 0; i < 3; i++)
        {
            int slot = order[i];
            Vector3 delta = pos[slot] - pos[i];
            ext[i].SetPositionAndRotation(pos[slot], rot[slot]);
            if (bracket[i] != null) bracket[i].position += delta;   // the bracket moves with its extinguisher
        }
    }

    void MoveFireToPowerStrip()
    {
        var fire = GameObject.Find("Fire_Source");
        var strip = GameObject.Find("Hazard_PowerStrip");
        if (fire == null || strip == null) { FireAtPowerStrip = false; return; }

        Bounds b = new Bounds(strip.transform.position, Vector3.zero);
        foreach (var r in strip.GetComponentsInChildren<Renderer>()) b.Encapsulate(r.bounds);
        Vector3 p = b.center;
        p.y = b.min.y;   // the fire sits on the floor, on the strip
        fire.transform.position = p;
    }

    // ---------- 3D sound ----------
    // Louder when you are close, and coming from the left or right, like in a real room.
    void TuneSpatialAudio()
    {
        foreach (var s in FindObjectsByType<AudioSource>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            switch (s.gameObject.name)
            {
                case "AlarmAudio":   // the bell: you can hear it everywhere, but it is clearly louder near the call point
                    s.spatialBlend = 0.85f; s.rolloffMode = AudioRolloffMode.Logarithmic; s.minDistance = 2.5f; s.maxDistance = 30f;
                    break;
                case "FireAudio":    // the crackle: you notice it from across the room, loud when you are close
                    s.spatialBlend = 1f; s.rolloffMode = AudioRolloffMode.Logarithmic; s.minDistance = 1.2f; s.maxDistance = 14f;
                    break;
                case "SprayAudio":   // in your hand
                    s.spatialBlend = 1f; s.rolloffMode = AudioRolloffMode.Logarithmic; s.minDistance = 0.8f; s.maxDistance = 10f;
                    break;
            }
        }
    }

    // ---------- 1. Haptics ----------
    void HookHaptics()
    {
        exts = FindObjectsByType<Extinguisher>(FindObjectsSortMode.None);
        foreach (var e in exts)
        {
            wasEmpty[e] = false;
            var grab = e.GetComponent<XRGrabInteractable>();
            if (grab == null) continue;
            var ext = e;
            grab.selectEntered.AddListener(args =>
            {
                var hand = args.interactorObject as XRBaseInputInteractor;
                if (hand == null) return;
                holder[ext] = hand;
                var tm = TrainingManager.Instance;
                bool wrongNow = DrillScenario.Rate(ext.type) == AgentVerdict.Wrong && tm != null &&
                                (tm.CurrentStep == TrainingStep.ChooseExtinguisher || tm.CurrentStep == TrainingStep.Extinguish);
                if (wrongNow) StartCoroutine(DoublePulse(hand, 0.9f, 0.18f));
                else hand.SendHapticImpulse(0.3f, 0.06f);   // a light "clunk" off the bracket
            });
            grab.selectExited.AddListener(args => holder.Remove(ext));
        }

        // Pins, hazards and the alarm button: a short tap when selected.
        foreach (var pin in FindObjectsByType<ExtinguisherPin>(FindObjectsSortMode.None)) Tap(pin, 0.7f, 0.08f);
        foreach (var h in FindObjectsByType<HazardSpot>(FindObjectsSortMode.None)) Tap(h, 0.4f, 0.08f);
        foreach (var a in FindObjectsByType<FireAlarmCallPoint>(FindObjectsSortMode.None)) Tap(a, 0.6f, 0.15f);
    }

    static void Tap(Component c, float amplitude, float duration)
    {
        var it = c.GetComponentInChildren<XRBaseInteractable>();
        if (it == null) return;
        it.selectEntered.AddListener(args =>
        {
            var hand = args.interactorObject as XRBaseInputInteractor;
            if (hand != null) hand.SendHapticImpulse(amplitude, duration);
        });
    }

    IEnumerator DoublePulse(XRBaseInputInteractor hand, float amplitude, float duration)
    {
        hand.SendHapticImpulse(amplitude, duration);
        yield return new WaitForSeconds(duration + 0.08f);
        if (hand != null) hand.SendHapticImpulse(amplitude, duration);
    }

    void Update()
    {
        var tm = TrainingManager.Instance;
        if (tm != null && tm.CurrentStep != lastStep)
        {
            lastStep = tm.CurrentStep;
            // The power strip's hazard box must not stop the spray from reaching a fire on the strip.
            if (lastStep == TrainingStep.RaiseAlarm && FireAtPowerStrip)
            {
                var strip = GameObject.Find("Hazard_PowerStrip");
                if (strip != null) foreach (var c in strip.GetComponents<Collider>()) c.enabled = false;
            }
        }

        if (exts == null) return;
        foreach (var e in exts)
        {
            if (e == null) continue;
            holder.TryGetValue(e, out var hand);

            // Ran empty while in the hand: two quick bumps.
            if (e.IsEmpty && !wasEmpty[e])
            {
                wasEmpty[e] = true;
                if (hand != null) StartCoroutine(DoublePulse(hand, 0.6f, 0.1f));
            }

            // Spraying: a steady rumble, like a real extinguisher under pressure.
            if (hand != null && e.IsSpraying && Time.time >= nextSprayPulse)
            {
                nextSprayPulse = Time.time + 0.1f;
                hand.SendHapticImpulse(0.35f, 0.12f);
            }
        }
    }
}

// ---------- 3. Voice instructions ----------
// The clips are in Assets/Resources/Voice/: v01 ... v13 (Arabic) and e01 ... e13 (English), made by Tools/Make_Voice.command.
// A missing clip is simply skipped, so the training works with or without the recordings.
public static class VoiceGuide
{

    internal static AudioSource source;
    internal static readonly Queue<AudioClip> queue = new Queue<AudioClip>();

    // While the fire message is playing nothing may cut it: until this time, "stop now" becomes "play next".
    static float protectUntil = -1f;
    static bool Protected => Time.time < protectUntil;

    // urgent = a reaction to a mistake or danger: it cuts the current line and plays now
    // (unless the fire message is still playing: then it plays right after it).
    public static void Say(int number, bool urgent = false)
    {
        var clip = Load(number);
        if (clip == null) return;
        Ensure();
        if (urgent)
        {
            queue.Clear();
            if (!Protected) source.Stop();
        }
        queue.Enqueue(clip);
    }

    // A hint that must not be lost: it waits for the current sentence instead of being dropped.
    public static bool SayLineQueued(string english)
    {
        string key = CleanKey(english);
        if (string.IsNullOrEmpty(key)) return false;
        if (key == lastLine && Time.time - lastLineTime < 10f) return true;
        var clip = Resources.Load<AudioClip>("Voice/Lines/" + (Lang.Arabic ? "ar_" : "en_") + LineId(key));
        if (clip == null) return false;
        lastLine = key; lastLineTime = Time.time;
        Ensure();
        queue.Enqueue(clip);
        return true;
    }

    // ---------- Spoken messages (feedback, hazard explanations, warnings, hints) ----------
    // The clips are made by Tools/Make_Voice.command: Voice/Lines/en_<id> (English) and ar_<id> (Arabic),
    // where <id> is LineId() of the English text. A message with no clip is simply not spoken.
    static string lastLine;
    static float lastLineTime = -100f;

    // urgent: the sentence being spoken finishes first (no half sentences), then this one; anything else
    //         still waiting is dropped, so only the newest message follows.
    // interrupt: stop at once (the fire starting). Returns false if there is no recording of this message.
    // protect (the fire message): once it starts, nothing cuts it off.
    public static bool SayLine(string english, bool urgent, bool interrupt = false, bool protect = false)
    {
        string key = CleanKey(english);
        if (string.IsNullOrEmpty(key)) return false;
        // The same message again within 10 s (for example "Aim lower" hints): do not repeat it.
        if (key == lastLine && Time.time - lastLineTime < 10f) return true;
        var clip = Resources.Load<AudioClip>("Voice/Lines/" + (Lang.Arabic ? "ar_" : "en_") + LineId(key));
        if (clip == null) return false;
        lastLine = key; lastLineTime = Time.time;
        Ensure();
        if (interrupt)
        {
            queue.Clear();
            if (!Protected) source.Stop();
            queue.Enqueue(clip);
            if (protect) protectUntil = Time.time + clip.length + 0.5f;   // it starts on the next frame
            return true;
        }
        if (!urgent && (source.isPlaying || queue.Count > 0)) return true;   // hints never interrupt or pile up
        if (urgent) queue.Clear();                                          // only the newest waits
        queue.Enqueue(clip);
        return true;
    }

    // AI instructor answers are in English: a prepared clip for the fixed answers, otherwise the laptop
    // speaks it (fire_server.py /speak, macOS voice). No clip and no laptop: Salem stays silent.
    public static void SayAnswer(string answer, string backendUrl)
    {
        string key = CleanKey(answer);
        if (string.IsNullOrEmpty(key)) return;
        var clip = Resources.Load<AudioClip>("Voice/Lines/en_" + LineId(key));
        Ensure();
        queue.Clear();
        if (!Protected) source.Stop();
        if (clip != null) { queue.Enqueue(clip); return; }
        if (string.IsNullOrWhiteSpace(backendUrl)) return;
        string url = backendUrl.Trim();
        url = url.EndsWith("/ask") ? url.Substring(0, url.Length - 4) + "/speak" : url.TrimEnd('/') + "/speak";
        source.GetComponent<VoiceGuideRunner>().StartCoroutine(Fetch(url, key));
    }

    static IEnumerator Fetch(string url, string text)
    {
        byte[] body = System.Text.Encoding.UTF8.GetBytes(JsonUtility.ToJson(new SpeakRequest { text = text }));
        using (var req = new UnityEngine.Networking.UnityWebRequest(url, "POST"))
        {
            req.uploadHandler = new UnityEngine.Networking.UploadHandlerRaw(body);
            req.downloadHandler = new UnityEngine.Networking.DownloadHandlerAudioClip(url, AudioType.WAV);
            req.SetRequestHeader("Content-Type", "application/json");
            req.timeout = 15;
            yield return req.SendWebRequest();
            if (req.result != UnityEngine.Networking.UnityWebRequest.Result.Success)
            {
                Debug.LogWarning($"Salem's voice: {req.error} (HTTP {req.responseCode}) from {url}");
                yield break;
            }
            var clip = UnityEngine.Networking.DownloadHandlerAudioClip.GetContent(req);
            if (clip == null) Debug.LogWarning("Salem's voice: the laptop sent audio Unity could not read.");
            if (clip != null && source != null) { queue.Clear(); if (!Protected) source.Stop(); queue.Enqueue(clip); }
        }
    }

    [System.Serializable] class SpeakRequest { public string text; }

    // Remove rich-text tags and the "(offline answer)" note; trim.
    public static string CleanKey(string s)
    {
        if (string.IsNullOrEmpty(s)) return s;
        int cut = s.IndexOf("\n<size", System.StringComparison.Ordinal);
        if (cut >= 0) s = s.Substring(0, cut);
        s = System.Text.RegularExpressions.Regex.Replace(s, "<[^>]*>", "");
        return s.Trim();
    }

    // FNV-1a 32-bit over the UTF-16 characters, as 8 hex digits. The same function is in Tools/make_voice_lines.py.
    public static string LineId(string s)
    {
        uint h = 2166136261;
        foreach (char c in s) { h ^= c; h *= 16777619; }
        return h.ToString("x8");
    }

    static AudioClip Load(int number)
    {
        // The voice follows the language chosen on the start panel: Arabic v01..v13, English e01..e13.
        string prefix = Lang.Arabic ? "v" : "e";
        return Resources.Load<AudioClip>($"Voice/{prefix}{number:00}");
    }

    // The last sentence Salem said, so the trainee can hear it again (point at Salem and press Grip).
    internal static AudioClip lastPlayed;
    public static void RepeatLast()
    {
        if (lastPlayed == null) return;
        Ensure();
        if (source.isPlaying || queue.Count > 0) return;   // he is already talking
        queue.Enqueue(lastPlayed);
    }

    // Silence Salem now (used when the trainee steps outside during the evacuation).
    public static void StopAll()
    {
        queue.Clear();
        if (source != null) source.Stop();
        protectUntil = -1f;
    }

    static void Ensure()
    {
        if (source != null) return;   // also true again after Restart reloads the scene
        var go = new GameObject("VoiceGuide");
        source = go.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.spatialBlend = 0f;   // set every frame by VoiceGuideRunner: from Salem when he is near
        source.rolloffMode = AudioRolloffMode.Logarithmic;
        source.minDistance = 1.5f;
        source.maxDistance = 20f;
        source.priority = 0;        // never cut by other sounds
        source.volume = 1f;
        go.AddComponent<VoiceGuideRunner>();
    }
}

// Plays the queued voice lines one after another and turns the alarm down while the voice speaks.
public class VoiceGuideRunner : MonoBehaviour
{
    AudioSource alarm;
    float alarmVolume = -1f;

    void Update()
    {
        var source = VoiceGuide.source;
        if (source == null) return;

        // The voice comes from Salem's head. Far away (for example on the way out), it becomes a
        // voice "in your ear" again, so the instructions can always be heard.
        if (SafetyOfficer.Head != null)
        {
            transform.position = SafetyOfficer.Head.position;
            float dist = Camera.main != null ? Vector3.Distance(Camera.main.transform.position, transform.position) : 99f;
            source.spatialBlend = Mathf.Lerp(0.85f, 0f, Mathf.InverseLerp(3f, 9f, dist));
        }
        else source.spatialBlend = 0f;
        if (!source.isPlaying && VoiceGuide.queue.Count > 0)
        {
            source.clip = VoiceGuide.queue.Dequeue();
            VoiceGuide.lastPlayed = source.clip;
            source.Play();
        }

        var tm = TrainingManager.Instance;
        if (alarm == null && tm != null && tm.alarm != null) alarm = tm.alarm.alarmAudio;
        if (alarm == null) return;
        if (alarmVolume < 0f) alarmVolume = alarm.volume;
        float target = source.isPlaying ? alarmVolume * 0.3f : alarmVolume;
        alarm.volume = Mathf.MoveTowards(alarm.volume, target, Time.deltaTime * 2f);
    }

    void OnDestroy()
    {
        if (alarm != null && alarmVolume >= 0f) alarm.volume = alarmVolume;
        VoiceGuide.queue.Clear();
    }
}
