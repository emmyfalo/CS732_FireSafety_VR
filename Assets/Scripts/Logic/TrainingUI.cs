using TMPro;
using UnityEngine;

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
        stepText.text = title;
        instructionText.text = text;
    }

    public void ShowFeedback(bool correct, string text)
    {
        feedbackPanel.SetActive(true);
        feedbackText.text = text;
        feedbackText.color = correct ? goodColor : badColor;
        Play(correct ? correctClip : wrongClip);
    }

    public void ShowHint(string text)
    {
        feedbackPanel.SetActive(true);
        feedbackText.text = "Hint: " + text;
        feedbackText.color = hintColor;
    }

    public void ShowReport(string text)
    {
        instructionsPanel.SetActive(false);
        feedbackPanel.SetActive(false);
        reportPanel.SetActive(true);
        reportText.text = text;
    }

    void Play(AudioClip clip)
    {
        if (uiAudio != null && clip != null) uiAudio.PlayOneShot(clip);
    }
}
