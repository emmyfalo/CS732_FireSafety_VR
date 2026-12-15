using System.Collections;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;

// Training records (feature/realism branch). A company has to keep records of who was trained and how they did.
// At the end of every run (when the report shows), one record is:
//  - added to fire_drill_records.csv on the headset (Application.persistentDataPath), and
//  - sent to the laptop server (POST /record), where the trainer sees all runs at http://<laptop>:8000/trainer
//    and can download them as a CSV file and type in the trainees' names.
// It also measures the frame rate during the drill (average FPS and % of frames slower than 72 FPS).
public class TrainingRecords : MonoBehaviour
{
    public const string FileName = "fire_drill_records.csv";
    public static readonly string[] Fields =
    {
        "run_id", "date_time", "trainee", "language", "fire_type", "total_time_s", "score", "mistakes_count", "mistakes",
        "coworker_warned", "quiz_before", "quiz_after", "confidence_before", "confidence_after", "ai_questions",
        "avg_fps", "pct_frames_below_72", "device"
    };

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Install()
    {
        AddToScene();
        UnityEngine.SceneManagement.SceneManager.sceneLoaded += (scene, mode) => AddToScene();
    }

    static TrainingRecords instance;
    static void AddToScene()
    {
        if (FindAnyObjectByType<TrainingRecords>() == null)
            new GameObject("TrainingRecords").AddComponent<TrainingRecords>();
    }

    void Awake() { instance = this; }

    // ---------- Frame rate during the drill ----------
    int frames, slowFrames;
    float seconds;
    const float TargetFps = 72f;

    void Update()
    {
        var tm = TrainingManager.Instance;
        if (tm == null) return;
        var s = tm.CurrentStep;
        if (s == TrainingStep.Welcome || s == TrainingStep.Report) return;
        float dt = Time.unscaledDeltaTime;
        frames++;
        seconds += dt;
        if (dt > 1.1f / TargetFps) slowFrames++;   // more than 10 % over the 13.9 ms frame budget
    }

    public static float AverageFps => instance != null && instance.seconds > 0f ? instance.frames / instance.seconds : 0f;
    public static float PctBelow72 => instance != null && instance.frames > 0 ? 100f * instance.slowFrames / instance.frames : 0f;

    // ---------- Saving ----------
    // Called by TrainingManager when the report is shown.
    public static void Save()
    {
        if (instance == null) return;
        try { instance.SaveNow(); }
        catch (System.Exception e) { Debug.LogWarning("TrainingRecords: not saved: " + e.Message); }
    }

    void SaveNow()
    {
        var tm = TrainingManager.Instance;
        if (tm == null) return;
        var ci = CultureInfo.InvariantCulture;
        int runNumber = PlayerPrefs.GetInt("CS732_RunNumber", 0) + 1;
        PlayerPrefs.SetInt("CS732_RunNumber", runNumber);
        PlayerPrefs.Save();
        var now = System.DateTime.Now;

        string[] values =
        {
            now.ToString("yyyyMMdd-HHmmss", ci) + "-" + runNumber,
            now.ToString("yyyy-MM-dd HH:mm", ci),
            "Trainee " + runNumber,
            Lang.Arabic ? "Arabic" : "English",
            DrillScenario.Kind == FireKind.Electrical ? (RealismPlus.FireAtPowerStrip ? "Electrical (power strip)" : "Electrical (kettle)")
                : DrillScenario.Kind == FireKind.Paper ? "Paper in bin (Class A)" : "Burning liquid (Class B)",
            tm.TotalSeconds.ToString("0", ci),
            tm.Score.ToString(ci),
            tm.Mistakes.Count.ToString(ci),
            string.Join("; ", tm.Mistakes),
            Coworker.Present ? (Coworker.Warned ? "yes" : "no") : "",
            TrainingQuiz.PreScore >= 0 ? $"{TrainingQuiz.PreScore}/{TrainingQuiz.Count}" : "",
            TrainingQuiz.PostScore >= 0 ? $"{TrainingQuiz.PostScore}/{TrainingQuiz.Count}" : "",
            TrainingQuiz.PreConfidence > 0 ? TrainingQuiz.PreConfidence.ToString(ci) : "",
            TrainingQuiz.PostConfidence > 0 ? TrainingQuiz.PostConfidence.ToString(ci) : "",
            tm.AIQuestions.ToString(ci),
            AverageFps.ToString("0.0", ci),
            PctBelow72.ToString("0.0", ci),
            Application.isEditor ? "Editor" : SystemInfo.deviceModel,
        };

        // 1. On the headset.
        string path = Path.Combine(Application.persistentDataPath, FileName);
        bool isNew = !File.Exists(path);
        var line = new StringBuilder();
        if (isNew) line.AppendLine(string.Join(",", Fields));
        for (int i = 0; i < values.Length; i++) { if (i > 0) line.Append(','); line.Append(Csv(values[i])); }
        line.AppendLine();
        File.AppendAllText(path, line.ToString(), new UTF8Encoding(false));
        Debug.Log("TrainingRecords: saved to " + path);

        // 2. To the trainer's laptop (the same server as the AI instructor).
        var ai = FindAnyObjectByType<AIInstructor>();
        string url = ai != null ? ai.backendUrl : "";
        if (!string.IsNullOrEmpty(url))
        {
            int cut = url.LastIndexOf('/');
            if (cut > "http://".Length) url = url.Substring(0, cut);
            StartCoroutine(Send(url + "/record", values));
        }
    }

    static string Csv(string v)
    {
        v = v ?? "";
        return v.IndexOfAny(new[] { ',', '"', '\n', ';' }) >= 0 ? "\"" + v.Replace("\"", "\"\"") + "\"" : v;
    }

    static string Json(string v)
    {
        var sb = new StringBuilder("\"");
        foreach (char c in v ?? "")
        {
            if (c == '"' || c == '\\') sb.Append('\\').Append(c);
            else if (c < ' ') sb.Append("\\u").Append(((int)c).ToString("x4"));
            else sb.Append(c);
        }
        return sb.Append('"').ToString();
    }

    IEnumerator Send(string url, string[] values)
    {
        var sb = new StringBuilder("{");
        for (int i = 0; i < Fields.Length && i < values.Length; i++)
        {
            if (i > 0) sb.Append(',');
            sb.Append(Json(Fields[i])).Append(':').Append(Json(values[i]));
        }
        sb.Append('}');
        using (var req = new UnityWebRequest(url, "POST"))
        {
            req.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(sb.ToString()));
            req.downloadHandler = new DownloadHandlerBuffer();
            req.SetRequestHeader("Content-Type", "application/json");
            req.timeout = 6;
            yield return req.SendWebRequest();
            if (req.result != UnityWebRequest.Result.Success)
                Debug.LogWarning("TrainingRecords: the trainer laptop did not get this run (" + req.error + "). It is still saved on the headset.");
        }
    }
}
