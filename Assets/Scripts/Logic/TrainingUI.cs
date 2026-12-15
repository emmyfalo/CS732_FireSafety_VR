using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class TrainingUI : MonoBehaviour
{
    [Header("Panels")]
    public GameObject startPanel;        // UI_Start
    public GameObject instructionsPanel; // UI_Instructions
    public GameObject feedbackPanel;     // UI_Feedback
    public GameObject reportPanel;       // UI_Report

    [Header("Texts")]
    public TMP_Text stepText;            // StepText
    public TMP_Text instructionText;     // InstructionText
    public TMP_Text feedbackText;        // FeedbackText
    public TMP_Text reportText;          // ReportText

    [Header("Sounds")]
    public AudioSource uiAudio;          // UI_Audio
    public AudioClip correctClip;
    public AudioClip wrongClip;

    public Color goodColor = new Color(0.4f, 0.9f, 0.5f);
    public Color badColor = new Color(1f, 0.45f, 0.35f);
    public Color hintColor = new Color(1f, 0.85f, 0.3f);

    public void ShowStart()
    {
        startPanel.SetActive(true);
        instructionsPanel.SetActive(false);
        feedbackPanel.SetActive(false);
        reportPanel.SetActive(false);
    }

    public void ShowStep(string title, string text)
    {
        startPanel.SetActive(false);
        instructionsPanel.SetActive(true);
        Lang.Show(stepText, title);         // English or Arabic (Lang.cs)
        Lang.Show(instructionText, text);
    }

    [Header("Message box colours")]
    public Color goodBox = new Color(0f, 0.6f, 0.3f, 0.95f);   // green: correct
    public Color badBox = new Color(0.8f, 0.05f, 0.05f, 0.95f); // red: WARNING
    public Color hintBox = new Color(0.2f, 0.2f, 0.25f, 0.95f); // dark: hints

    Image feedbackBox;

    void SetBox(Color c)
    {
        if (feedbackBox == null && feedbackPanel != null)
        {
            var bg = feedbackPanel.transform.Find("Background");
            feedbackBox = bg != null ? bg.GetComponent<Image>() : feedbackPanel.GetComponentInChildren<Image>();
        }
        if (feedbackBox != null) feedbackBox.color = c;
    }

    public void ShowFeedback(bool correct, string text)
    {
        StopAllCoroutines();
        feedbackPanel.SetActive(true);
        if (correct)
        {
            Lang.Show(feedbackText, text);
            SetBox(goodBox);
        }
        else
        {
            Lang.Show(feedbackText, "<b>WARNING!</b>\n" + text);
            SetBox(badBox);
        }
        feedbackText.color = Color.white;
        Play(correct ? correctClip : wrongClip);
        VoiceGuide.SayLine(text, true);   // Salem says it (English or Arabic), if a clip exists
    }

    // The fire has started: a red FIRE! box that blinks under the step panel. No buzzer and no voice,
    // because Salem is already saying what caught fire.
    public void ShowFireAlert(string text)
    {
        feedbackPanel.SetActive(true);
        Lang.Show(feedbackText, "<b>FIRE!</b>\n" + text);
        feedbackText.color = Color.white;
        SetBox(badBox);
        StopAllCoroutines();
        StartCoroutine(Blink());
    }

    // Smoke warnings: red box that blinks, no buzzer (the buzzer is only for wrong choices).
    public void ShowWarning(string text)
    {
        feedbackPanel.SetActive(true);
        Lang.Show(feedbackText, "<b>WARNING!</b>\n" + text);
        feedbackText.color = Color.white;
        SetBox(badBox);
        VoiceGuide.SayLine(text, true);
        StopAllCoroutines();
        StartCoroutine(Blink());
    }

    System.Collections.IEnumerator Blink()
    {
        for (int i = 0; i < 6; i++)
        {
            SetBox(i % 2 == 0 ? new Color(1f, 0.85f, 0.1f, 0.95f) : badBox); // yellow / red flash
            yield return new WaitForSeconds(0.35f);
        }
        SetBox(badBox);
    }

    public void ShowHint(string text, bool queueVoice = false)
    {
        feedbackPanel.SetActive(true);
        StopAllCoroutines();
        Lang.Show(feedbackText, "Hint: " + text);
        if (queueVoice) VoiceGuide.SayLineQueued(text);   // important hints wait for Salem to finish
        else VoiceGuide.SayLine(text, false);              // other hints are spoken only when Salem is not already talking
        feedbackText.color = hintColor;
        SetBox(hintBox);
    }

    bool reportEnlarged;

    public void ShowReport(string text)
    {
        instructionsPanel.SetActive(false);
        feedbackPanel.SetActive(false);
        reportPanel.SetActive(true);
        Lang.Show(reportText, text);
        // The report is longer now (score, coworker, quiz, confidence): a bigger board with a taller text area,
        // RESTART a little lower, and the text may shrink a bit so the last line always stays above RESTART.
        if (!reportEnlarged)
        {
            reportEnlarged = true;
            reportPanel.transform.localScale *= 1.3f;
            var rt = reportText.rectTransform;
            rt.anchoredPosition = new Vector2(rt.anchoredPosition.x, 0f);
            rt.sizeDelta = new Vector2(Mathf.Max(rt.sizeDelta.x, 880f), 500f);
            var restart = reportPanel.transform.Find("Btn_Restart") as RectTransform;
            if (restart != null) restart.anchoredPosition = new Vector2(restart.anchoredPosition.x, -300f);
        }
        reportText.enableAutoSizing = true;
        reportText.fontSizeMin = Mathf.Min(reportText.fontSizeMin, 16f);
        reportText.overflowMode = TMPro.TextOverflowModes.Overflow;
    }

    void Play(AudioClip clip)
    {
        if (uiAudio != null && clip != null) uiAudio.PlayOneShot(clip);
    }
}
