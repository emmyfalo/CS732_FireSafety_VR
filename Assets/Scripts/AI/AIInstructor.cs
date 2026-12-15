using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.UI;

[Serializable] public class FaqItem { public string[] keywords; public string answer; }
[Serializable] public class HintItem { public string step; public string text; }

[Serializable]
public class TrainingContent
{
    public string title;
    public string[] sources;
    public string manual;
    public string[] suggestedQuestions;
    public FaqItem[] faq;
    public HintItem[] hints;
}

// Change these two if the professor's server uses other field names.
[Serializable] public class AIRequest { public string question; public string context; }
[Serializable] public class AIResponse { public string answer; }

// Goes on UI_AIPanel.
public class AIInstructor : MonoBehaviour
{
    [Header("Server (empty = offline answers only)")]
    public string backendUrl = "";
    public int timeoutSeconds = 5;

    [Header("UI")]
    public TMP_Text answerText;            // AnswerText
    public Transform suggestionsContainer; // SuggestionsContainer
    public Button questionButtonPrefab;    // Prefabs/QuestionButton

    [Header("Hints")]
    public float hintAfterSeconds = 60f;

    const string NotInManual = "I don't know. Please ask your safety officer.";
    const string OffTopic = "I can only answer fire safety questions.";

    // Offline only: words that show a question is about fire safety.
    static readonly string[] FireWords =
    {
        "fire", "extinguish", "smoke", "alarm", "exit", "evacuat", "burn", "flame", "safety", "pass", "co2",
        "water", "powder", "hazard", "assembly", "elevator", "lift", "998", "emergency", "electric", "plug", "kettle",
        "step", "next", "progress", "mistake", "training", "walk", "move", "teleport", "grab", "controller", "trigger", "grip", "button"
    };

    public const string Rules =
        "You are Salem, the virtual safety officer and fire safety instructor inside a VR training for offices and schools. " +
        "Speak like a calm, friendly colleague. If someone asks who you are, say you are Salem, the safety officer of this training. " +
        "Answer ONLY using the SAFETY MANUAL below. " +
        "If the answer is not in the manual, say: \"I don't know. Please ask your safety officer.\" " +
        "If the question is not about fire safety, say: \"I can only answer fire safety questions.\" " +
        "Never give advice that could put someone in danger. If in doubt, tell them to evacuate. " +
        "Use the TRAINEE PROGRESS to answer questions like 'what should I do now'. " +
        "Answer in 1 to 3 short sentences.";

    [NonSerialized] TrainingContent content; // never keep a stale copy between editor reloads
    readonly List<Button> buttons = new List<Button>();
    bool busy;
    TrainingStep lastStep = TrainingStep.Welcome;
    bool hintShown;

    void Start()
    {
        if (answerText == null)
        {
            Debug.LogError("AIInstructor: drag AnswerText into the Answer Text field.");
            enabled = false;
            return;
        }

        TextAsset file = Resources.Load<TextAsset>("TrainingContent");
        if (file != null)
        {
            try { content = JsonUtility.FromJson<TrainingContent>(file.text); }
            catch (Exception e) { Debug.LogError("AIInstructor: TrainingContent.json is not valid JSON. " + e.Message); }
        }
        if (content == null || content.faq == null || content.faq.Length == 0 || content.hints == null)
        {
            answerText.text = "Training content is missing.";
            enabled = false;
            return;
        }

        if (questionButtonPrefab == null || suggestionsContainer == null)
        {
            Debug.LogError("AIInstructor: set Suggestions Container and Question Button Prefab.");
        }
        else if (content.suggestedQuestions != null)
        {
            foreach (string q in content.suggestedQuestions)
            {
                Button b = Instantiate(questionButtonPrefab, suggestionsContainer);
                b.GetComponentInChildren<TMP_Text>().text = q;
                string question = q; // copy for the button
                b.onClick.AddListener(() => AskFixed(question));   // menu buttons: instant fixed answer
                buttons.Add(b);
            }
        }

        // Long answers shrink to fit the box instead of spilling over the buttons.
        answerText.enableAutoSizing = true;
        answerText.fontSizeMin = 16;
        answerText.fontSizeMax = 36;
        answerText.overflowMode = TextOverflowModes.Truncate;

        answerText.text = "Pick a question and I will answer it.";
    }

    void Update()
    {
        var tm = TrainingManager.Instance;
        if (tm == null) return;

        if (tm.CurrentStep != lastStep)
        {
            lastStep = tm.CurrentStep;
            hintShown = false;
        }

        if (!hintShown && tm.CurrentStep != TrainingStep.Report &&
            Time.time - tm.StepStartTime > hintAfterSeconds)
        {
            hintShown = true;
            string hint = FindHint(tm.CurrentStep.ToString());
            if (hint != null) tm.ShowHint(hint);
        }
    }

    public void Ask(string question)
    {
        if (busy || content == null || string.IsNullOrWhiteSpace(question)) return;
        if (TrainingManager.Instance != null) TrainingManager.Instance.AIQuestionAsked();

        if (string.IsNullOrWhiteSpace(backendUrl))
            answerText.text = WithQuestion(question, OfflineAnswer(question));
        else
            StartCoroutine(AskServer(question));
    }

    // Menu buttons give the prepared answer instantly (no AI needed, works without Wi-Fi).
    // Typed questions use Ask(), which goes to the AI server.
    public void AskFixed(string question)
    {
        if (busy || content == null || string.IsNullOrWhiteSpace(question)) return;
        if (TrainingManager.Instance != null) TrainingManager.Instance.AIQuestionAsked();
        answerText.text = WithQuestion(question, OfflineAnswer(question));
    }

    // Shows just the answer. (The typed question stays in the input box; see FireDrillExtras.)
    static string WithQuestion(string question, string answer)
    {
        return answer;
    }

    IEnumerator AskServer(string question)
    {
        SetBusy(true);
        answerText.text = WithQuestion(question, "Thinking...");

        var body = new AIRequest { question = question, context = BuildContext() };
        byte[] data = Encoding.UTF8.GetBytes(JsonUtility.ToJson(body));
        string answer = null;

        using (var req = new UnityWebRequest(backendUrl.Trim(), "POST"))
        {
            req.uploadHandler = new UploadHandlerRaw(data);
            req.downloadHandler = new DownloadHandlerBuffer();
            req.SetRequestHeader("Content-Type", "application/json");
            req.timeout = timeoutSeconds;

            yield return req.SendWebRequest();

            if (req.result == UnityWebRequest.Result.Success)
            {
                try { answer = JsonUtility.FromJson<AIResponse>(req.downloadHandler.text)?.answer; }
                catch (Exception) { answer = null; }
                if (string.IsNullOrWhiteSpace(answer))
                    Debug.LogWarning("AI server answered, but not in the {\"answer\": \"...\"} format: " + req.downloadHandler.text);
            }
            else
            {
                Debug.LogWarning($"AI server problem: {req.error} (HTTP {req.responseCode})");
            }
        }

        answerText.text = WithQuestion(question, string.IsNullOrWhiteSpace(answer)
            ? OfflineAnswer(question) + "\n<size=70%>(offline answer)</size>"
            : answer.Trim());

        SetBusy(false);
    }

    void SetBusy(bool value)
    {
        busy = value;
        foreach (var b in buttons) if (b != null) b.interactable = !value;
    }

    // Grounding: the rules + our manual + where the trainee is now.
    string BuildContext()
    {
        string progress = TrainingManager.Instance != null
            ? TrainingManager.Instance.GetProgressSummary()
            : "Unknown.";
        return Rules +
               "\n\nSAFETY MANUAL:\n" + content.manual +
               "\n\nTRAINEE PROGRESS:\n" + progress;
    }

    // Fallback: pick the FAQ answer with the most matching keywords.
    // Keywords match at the start of a word, so "low" does not match "follow"
    // and "run" does not match "brunch", but "electric" still matches "electrical".
    public string OfflineAnswer(string question)
    {
        if (!EnsureContent()) return NotInManual;
        string q = Normalize(question);

        if (q.Contains(" do now") || q.Contains(" what next") || q.Contains(" stuck"))
        {
            string hint = TrainingManager.Instance != null
                ? FindHint(TrainingManager.Instance.CurrentStep.ToString())
                : null;
            if (hint != null) return hint;
        }

        // Questions about the trainee's own progress: answer from the TrainingManager.
        if (TrainingManager.Instance != null &&
            (q.Contains(" step ") || q.Contains(" next ") || q.Contains(" progress") || q.Contains(" mistake") ||
             q.Contains(" left ") || q.Contains(" how many") || q.Contains(" how am i")))
        {
            var tm = TrainingManager.Instance;
            string hint = FindHint(tm.CurrentStep.ToString());
            return tm.GetProgressSummary() + (hint != null ? " " + hint : "");
        }

        FaqItem best = null;
        int bestScore = 0;
        foreach (var item in content.faq)
        {
            if (item.keywords == null) continue;
            int score = 0;
            foreach (string k in item.keywords)
            {
                string key = Normalize(k).Trim();
                if (key.Length > 0 && q.Contains(" " + key)) score++;
            }
            if (score > bestScore) { bestScore = score; best = item; }
        }
        if (best != null) return best.answer;
        foreach (string w in FireWords) if (q.Contains(" " + w)) return NotInManual;
        return OffTopic;
    }

    // Loads TrainingContent.json if Start has not run yet (used by the editor test runner).
    bool EnsureContent()
    {
        if (content != null && content.faq != null && content.faq.Length > 0) return true;
        var file = Resources.Load<TextAsset>("TrainingContent");
        if (file == null) return false;
        try { content = JsonUtility.FromJson<TrainingContent>(file.text); } catch (Exception) { content = null; }
        return content != null && content.faq != null && content.hints != null;
    }

    // Lower case, punctuation to single spaces, with a space at the start and end.
    static string Normalize(string s)
    {
        var sb = new StringBuilder(" ");
        foreach (char c in s.ToLowerInvariant())
        {
            char ch = char.IsLetterOrDigit(c) ? c : ' ';
            if (ch == ' ' && sb[sb.Length - 1] == ' ') continue;
            sb.Append(ch);
        }
        if (sb[sb.Length - 1] != ' ') sb.Append(' ');
        return sb.ToString();
    }

    string FindHint(string step)
    {
        if (step == "ChooseExtinguisher" && DrillScenario.ChooseHint != null) return DrillScenario.ChooseHint;   // paper or liquid fire this run
        if (content == null || content.hints == null) return null;
        foreach (var h in content.hints)
            if (h.step == step) return h.text;
        return null;
    }
}
