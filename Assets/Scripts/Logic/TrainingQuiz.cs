using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// A short quiz before and after the drill (feature/realism branch): 6 questions and a confidence rating (1-5).
// It gives companies a learning number (quiz before vs after, confidence before vs after), not just a time.
//  - Before: START TRAINING opens the quiz on the start panel; the drill starts when it is done.
//  - After: at the assembly point the quiz appears where the report will be; then the report shows both results.
// The answers are shuffled every time, so the trainee cannot just remember the position.
public class TrainingQuiz : MonoBehaviour
{
    public static int PreScore { get; private set; } = -1;
    public static int PostScore { get; private set; } = -1;
    public static int PreConfidence { get; private set; }
    public static int PostConfidence { get; private set; }
    public const int Count = 6;

    struct Q { public string text; public string[] options; }   // options[0] is the right answer
    static readonly Q[] Questions =
    {
        new Q { text = "You discover a small fire in the office. What is your first action?",
                options = new[] { "Raise the alarm at the nearest call point", "Try to put it out before it spreads", "Phone your manager to report it" } },
        new Q { text = "When using an extinguisher, where should you aim?",
                options = new[] { "At the base of the fire", "At the centre of the flames", "At the top of the flames" } },
        new Q { text = "A laptop charger is on fire. Which extinguisher is the best choice?",
                options = new[] { "CO2", "Dry powder", "Water" } },
        new Q { text = "Papers in a waste bin are burning. Which extinguisher is the best choice?",
                options = new[] { "Water", "CO2", "Dry powder" } },
        new Q { text = "Spilled perfume is burning on a desk. Which extinguisher must you NOT use?",
                options = new[] { "Water", "CO2", "Dry powder" } },
        new Q { text = "Smoke is filling the room. How should you leave?",
                options = new[] { "Stay low and use the nearest safe exit", "Wait in the room until help arrives", "Cover your nose and walk out standing up" } },
    };
    const string ConfidenceText = "How sure are you that you could deal with a small office fire safely? 1 = not sure at all, 5 = very sure.";

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Install()
    {
        AddToScene();
        UnityEngine.SceneManagement.SceneManager.sceneLoaded += (scene, mode) => AddToScene();
    }

    static TrainingQuiz instance;
    static void AddToScene()
    {
        PreScore = -1; PostScore = -1; PreConfidence = 0; PostConfidence = 0;
        if (GameObject.Find("UI_Start") == null) return;
        if (FindAnyObjectByType<TrainingQuiz>() == null)
            new GameObject("TrainingQuiz").AddComponent<TrainingQuiz>();
    }

    GameObject startPanel;
    Transform reportSpot;
    GameObject panel;
    TMP_Text title, body;
    readonly List<Button> answerButtons = new List<Button>();
    readonly List<Button> scaleButtons = new List<Button>();
    bool post;
    int index, score;
    int[] order;
    float lastClick;
    System.Action done;

    void Awake() { instance = this; }

    void Start()
    {
        startPanel = GameObject.Find("UI_Start");
        var rep = GameObject.Find("UI_Report");
        if (rep == null)
            foreach (var t in FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (t.name == "UI_Report") { rep = t.gameObject; break; }
        if (rep != null) reportSpot = rep.transform;

        // START TRAINING opens the quiz first (instead of starting the drill straight away).
        var start = startPanel != null ? startPanel.transform.Find("Btn_Start") : null;
        var btn = start != null ? start.GetComponent<Button>() : null;
        if (btn == null) { enabled = false; return; }
        btn.onClick = new Button.ButtonClickedEvent();
        btn.onClick.AddListener(BeginPre);
    }

    void BeginPre()
    {
        var tm = TrainingManager.Instance;
        if (tm == null || tm.CurrentStep != TrainingStep.Welcome || panel != null && panel.activeSelf) return;
        if (!Build()) { tm.StartTraining(); return; }
        Place(startPanel.transform);
        startPanel.SetActive(false);
        Run(false, () => tm.StartTraining());
    }

    // Called by TrainingManager at the assembly point. Returns false if there is no quiz (then the report shows at once).
    public static bool RunPost(System.Action whenDone)
    {
        if (instance == null || PreScore < 0 || instance.panel == null || instance.reportSpot == null) return false;
        instance.Place(instance.reportSpot);
        instance.Run(true, whenDone);
        return true;
    }

    // ---------- Panel (a copy of the start panel, so it looks the same and works with the controller ray) ----------
    bool Build()
    {
        if (panel != null) return true;
        if (startPanel == null) return false;
        panel = Instantiate(startPanel, startPanel.transform.parent);
        panel.name = "UI_Quiz";
        var lang = panel.transform.Find("Btn_Language");
        if (lang != null) Destroy(lang.gameObject);
        var tt = panel.transform.Find("TitleText");
        var bt = panel.transform.Find("BodyText");
        var template = panel.transform.Find("Btn_Start");
        if (tt == null || bt == null || template == null) { Destroy(panel); panel = null; return false; }
        title = tt.GetComponent<TMP_Text>();
        body = bt.GetComponent<TMP_Text>();
        // Title on one line at the top, then a gap, then the question, then the answers.
        title.textWrappingMode = TextWrappingModes.NoWrap;
        title.enableAutoSizing = true; title.fontSizeMin = 22f; title.fontSizeMax = 44f;
        title.rectTransform.anchoredPosition = new Vector2(0f, 215f);
        title.rectTransform.sizeDelta = new Vector2(900f, 80f);
        var brt = body.rectTransform;
        brt.anchoredPosition = new Vector2(0f, 100f);
        brt.sizeDelta = new Vector2(860f, 110f);
        body.enableAutoSizing = true; body.fontSizeMin = 20f; body.fontSizeMax = 36f;

        for (int i = 0; i < 3; i++)
        {
            var b = MakeButton(template, new Vector2(0f, -35f - i * 90f), new Vector2(760f, 76f));
            answerButtons.Add(b);
        }
        for (int i = 0; i < 5; i++)
        {
            var b = MakeButton(template, new Vector2(-320f + i * 160f, -150f), new Vector2(130f, 100f));
            Label(b, (i + 1).ToString());
            scaleButtons.Add(b);
        }
        template.gameObject.SetActive(false);
        return true;
    }

    Button MakeButton(Transform template, Vector2 pos, Vector2 size)
    {
        var go = Instantiate(template.gameObject, template.parent);
        var rt = go.GetComponent<RectTransform>();
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
        var b = go.GetComponent<Button>();
        b.onClick = new Button.ButtonClickedEvent();   // drop the copied "Start Training" call
        var label = go.GetComponentInChildren<TMP_Text>(true);
        if (label != null) { label.enableAutoSizing = true; label.fontSizeMin = 18f; label.fontSizeMax = 32f; }
        return b;
    }

    static void Label(Button b, string english)
    {
        var label = b.GetComponentInChildren<TMP_Text>(true);
        if (label != null) Lang.Show(label, english);
    }

    void Place(Transform at)
    {
        panel.transform.SetPositionAndRotation(at.position, at.rotation);
        panel.transform.localScale = at.localScale;
        panel.SetActive(true);
    }

    // ---------- Flow ----------
    void Run(bool isPost, System.Action whenDone)
    {
        post = isPost;
        done = whenDone;
        index = 0;
        score = 0;
        ShowQuestion();
    }

    void ShowQuestion()
    {
        foreach (var b in scaleButtons) b.gameObject.SetActive(false);
        if (index >= Questions.Length) { ShowConfidence(); return; }
        var q = Questions[index];
        Lang.Show(title, (post ? "After the training" : "Before the training") + $": question {index + 1} of {Count}");
        Lang.Show(body, q.text);
        order = new[] { 0, 1, 2 };
        for (int i = order.Length - 1; i > 0; i--) { int j = Random.Range(0, i + 1); (order[i], order[j]) = (order[j], order[i]); }
        for (int i = 0; i < answerButtons.Count; i++)
        {
            var b = answerButtons[i];
            b.gameObject.SetActive(true);
            Label(b, q.options[order[i]]);
            int pick = order[i];
            b.onClick = new Button.ButtonClickedEvent();
            b.onClick.AddListener(() => Answer(pick == 0));
        }
    }

    void Answer(bool right)
    {
        if (Time.unscaledTime - lastClick < 0.35f) return;   // one press = one answer
        lastClick = Time.unscaledTime;
        if (right) score++;
        index++;
        ShowQuestion();
    }

    void ShowConfidence()
    {
        foreach (var b in answerButtons) b.gameObject.SetActive(false);
        Lang.Show(title, post ? "After the training: how sure are you?" : "Before the training: how sure are you?");
        Lang.Show(body, ConfidenceText);
        for (int i = 0; i < scaleButtons.Count; i++)
        {
            var b = scaleButtons[i];
            b.gameObject.SetActive(true);
            int level = i + 1;
            b.onClick = new Button.ButtonClickedEvent();
            b.onClick.AddListener(() => Confidence(level));
        }
    }

    void Confidence(int level)
    {
        if (Time.unscaledTime - lastClick < 0.35f) return;
        lastClick = Time.unscaledTime;
        if (post) { PostScore = score; PostConfidence = level; }
        else { PreScore = score; PreConfidence = level; }
        panel.SetActive(false);
        var d = done;
        done = null;
        d?.Invoke();
    }
}
