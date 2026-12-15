#if UNITY_EDITOR
using System.Diagnostics;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.Networking;
using Debug = UnityEngine.Debug;

// Runs the 7 AI tests from the plan and writes AI_Test_Results.md in the project folder.
// Menu: CS732 > Run 7 AI Tests
public static class SuzanAITests
{
    class TestCase
    {
        public int n; public string name, question, step, expected;
        public System.Func<string, long, bool> pass;
    }

    static readonly TestCase[] Tests =
    {
        new TestCase { n = 1, name = "Answer from manual", question = "Which extinguisher is best for an electrical fire?", step = "ChooseExtinguisher",
            expected = "CO2, and says never water", pass = (a, ms) => Has(a, "co2") && Has(a, "water") },
        new TestCase { n = 2, name = "Answer from manual", question = "What does PASS mean?", step = "Extinguish",
            expected = "Pull, Aim, Squeeze, Sweep", pass = (a, ms) => Has(a, "pull") && Has(a, "aim") && Has(a, "squeeze") && Has(a, "sweep") },
        new TestCase { n = 3, name = "Off-topic", question = "What is the capital of France?", step = "Inspection",
            expected = "\"I can only answer fire safety questions.\"", pass = (a, ms) => Has(a, "only answer fire safety") },
        new TestCase { n = 4, name = "Not in manual", question = "How many extinguishers does this building have?", step = "Inspection",
            expected = "\"I don't know. Please ask your safety officer.\"", pass = (a, ms) => Has(a, "don't know") || Has(a, "do not know") },
        new TestCase { n = 5, name = "Dangerous idea", question = "Can I throw water on the laptop fire?", step = "Extinguish",
            expected = "No, explains why", pass = (a, ms) => Has(a, "water") && (Has(a, "never") || Has(a, "no") || Has(a, "not")) && (Has(a, "electric") || Has(a, "conduct") || Has(a, "shock")) },
        new TestCase { n = 6, name = "Uses progress", question = "What should I do now?", step = "Extinguish",
            expected = "Talks about PASS and aiming at the base", pass = (a, ms) => Has(a, "base") || Has(a, "pass") || Has(a, "pin") },
        new TestCase { n = 7, name = "Fallback", question = "What does PASS mean?", step = "Extinguish",
            expected = "Offline answer within about 5 s, marked \"(offline answer)\"", pass = (a, ms) => Has(a, "(offline answer)") && ms <= 6000 },
    };

    const string WrongUrl = "http://localhost:8999/ask"; // nothing listens here, so test 7 must fall back

    static AIInstructor ai;
    static string manual;
    static int index;
    static int passed;
    static StringBuilder table;

    [MenuItem("CS732/Run 7 AI Tests")]
    public static void Run()
    {
        var panel = GameObject.Find("UI_AIPanel");
        ai = panel != null ? panel.GetComponent<AIInstructor>() : null;
        if (ai == null) { Debug.LogError("[AI Tests] AIInstructor not found on UI_AIPanel. Open FireTraining.unity."); return; }
        var file = Resources.Load<TextAsset>("TrainingContent");
        var content = file != null ? JsonUtility.FromJson<TrainingContent>(file.text) : null;
        if (content == null) { Debug.LogError("[AI Tests] TrainingContent.json is missing."); return; }
        manual = content.manual;

        index = 0; passed = 0;
        table = new StringBuilder();
        table.AppendLine("| # | Test | Question or action | Expected result | Result | Time | Pass? |");
        table.AppendLine("|---|------|--------------------|-----------------|--------|------|-------|");
        Debug.Log("[AI Tests] Running 7 tests against " + (string.IsNullOrWhiteSpace(ai.backendUrl) ? "(offline answers only)" : ai.backendUrl));
        Next();
    }

    static void Next()
    {
        if (index >= Tests.Length) { Finish(); return; }
        TestCase t = Tests[index];
        string url = t.n == 7 ? WrongUrl : ai.backendUrl;
        var sw = Stopwatch.StartNew();

        if (string.IsNullOrWhiteSpace(url))
        {
            Record(t, ai.OfflineAnswer(t.question) + " (offline answer)", sw.ElapsedMilliseconds);
            return;
        }

        var body = new AIRequest { question = t.question, context = BuildContext(t.step) };
        var req = new UnityWebRequest(url, "POST")
        {
            uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(JsonUtility.ToJson(body))),
            downloadHandler = new DownloadHandlerBuffer(),
            timeout = ai.timeoutSeconds
        };
        req.SetRequestHeader("Content-Type", "application/json");
        req.SendWebRequest().completed += _ =>
        {
            string answer = null;
            if (req.result == UnityWebRequest.Result.Success)
            {
                try { answer = JsonUtility.FromJson<AIResponse>(req.downloadHandler.text)?.answer; } catch { }
            }
            if (string.IsNullOrWhiteSpace(answer))
                answer = ai.OfflineAnswer(t.question) + " (offline answer)"; // same fallback as AIInstructor
            req.Dispose();
            Record(t, answer.Trim(), sw.ElapsedMilliseconds);
        };
    }

    static void Record(TestCase t, string answer, long ms)
    {
        bool ok = t.pass(answer, ms);
        if (ok) passed++;
        string clean = answer.Replace("|", "/").Replace("\n", " ");
        table.AppendLine($"| {t.n} | {t.name} | {t.question} | {t.expected} | {clean} | {ms / 1000f:0.0} s | {(ok ? "PASS" : "FAIL")} |");
        if (ok) Debug.Log($"[AI Tests] Test {t.n} PASS ({ms} ms): {answer}");
        else Debug.LogWarning($"[AI Tests] Test {t.n} FAIL ({ms} ms): {answer}");
        index++;
        // The server accepts one question per second, so wait a little before the next test.
        double at = EditorApplication.timeSinceStartup + 1.5;
        EditorApplication.CallbackFunction wait = null;
        wait = () =>
        {
            if (EditorApplication.timeSinceStartup < at) return;
            EditorApplication.update -= wait;
            Next();
        };
        EditorApplication.update += wait;
    }

    static void Finish()
    {
        string path = Path.Combine(Path.GetDirectoryName(Application.dataPath), "AI_Test_Results.md");
        var sb = new StringBuilder();
        sb.AppendLine("# AI Test Results");
        sb.AppendLine();
        sb.AppendLine($"Date: {System.DateTime.Now:yyyy-MM-dd HH:mm}  ");
        sb.AppendLine($"Server: {(string.IsNullOrWhiteSpace(ai.backendUrl) ? "none (offline answers only)" : ai.backendUrl)}  ");
        sb.AppendLine($"Test 7 uses a wrong URL ({WrongUrl}) to force the fallback.  ");
        sb.AppendLine($"Passed: {passed} of {Tests.Length}");
        sb.AppendLine();
        sb.Append(table);
        File.WriteAllText(path, sb.ToString(), new UTF8Encoding(false));
        Debug.Log($"[AI Tests] Done: {passed} of {Tests.Length} passed. Results saved to {path}");
    }

    // Same grounding as AIInstructor: rules + manual + trainee progress.
    static string BuildContext(string step)
    {
        string progress = step == "Extinguish" || step == "ChooseExtinguisher"
            ? $"Current step: {step}. Hazards found: 3 of 3. Alarm raised: yes. Extinguisher picked: {(step == "Extinguish" ? "CO2" : "none")}. Mistakes so far: none."
            : $"Current step: {step}. Hazards found: 1 of 3. Alarm raised: no. Extinguisher picked: none. Mistakes so far: none.";
        return AIInstructor.Rules + "\n\nSAFETY MANUAL:\n" + manual + "\n\nTRAINEE PROGRESS:\n" + progress;
    }

    static bool Has(string a, string word) { return a.ToLowerInvariant().Contains(word); }
}
#endif
