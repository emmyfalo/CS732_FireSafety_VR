using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.SceneManagement;

public enum TrainingStep { Welcome, Inspection, RaiseAlarm, ChooseExtinguisher, Extinguish, Evacuate, Report }

public class TrainingManager : MonoBehaviour
{
    public static TrainingManager Instance { get; private set; }

    [Header("Links (drag from the scene)")]
    public TrainingUI ui;
    public FireController fire;
    public FireAlarmCallPoint alarm;
    public ParticleSystem smokeWall;

    [Header("Settings")]
    public int hazardsToFind = 3;

    public TrainingStep CurrentStep { get; private set; } = TrainingStep.Welcome;
    public float StepStartTime { get; private set; }

    readonly HashSet<string> foundHazards = new HashSet<string>();
    readonly List<string> mistakes = new List<string>();
    readonly Dictionary<TrainingStep, string> results = new Dictionary<TrainingStep, string>();
    float trainingStartTime;
    float trainingEndTime = -1f;
    bool finishing;

    // Read by TrainingRecords (the run's record) and the report.
    public IReadOnlyList<string> Mistakes => mistakes;
    public int AIQuestions => aiQuestions;
    public int Score => Mathf.Max(0, 100 - 10 * mistakes.Count);   // 100, minus 10 for every mistake
    public bool AtAssembly => finishing;   // reached the assembly point (the after-quiz may be open)
    public float TotalSeconds => (trainingEndTime > 0f ? trainingEndTime : Time.time) - trainingStartTime;
    int aiQuestions;
    bool alarmRaised;
    string extinguisherUsed = "none";

    void Awake() { Instance = this; }
    void Start() { ui.ShowStart(); VoiceGuide.Say(1); }

    // ---------- Called by buttons and objects ----------
    public void StartTraining()
    {
        if (CurrentStep != TrainingStep.Welcome) return;
        trainingStartTime = Time.time;
        GoTo(TrainingStep.Inspection);
    }

    public void HazardFound(string hazardName, string explanation)
    {
        if (CurrentStep != TrainingStep.Inspection || !foundHazards.Add(hazardName)) return;
        ui.ShowFeedback(true, explanation);
        if (foundHazards.Count >= hazardsToFind)
        {
            Complete(TrainingStep.Inspection, $"Found {foundHazards.Count} of {hazardsToFind} hazards");
            ui.ShowStep("Step 1 of 5: Inspection", $"Well done! You found all {hazardsToFind} hazards.");
            // Give the trainee a few seconds to read the last hazard explanation before the fire starts.
            StartCoroutine(StartFireAfter(4f));
        }
        else
        {
            ui.ShowStep("Step 1 of 5: Inspection", InspectionText());
        }
    }

    public void AlarmRaised()
    {
        // Remember a late alarm too (for example after the fire grew too big).
        if (CurrentStep >= TrainingStep.RaiseAlarm) alarmRaised = true;
        if (CurrentStep != TrainingStep.RaiseAlarm) return;
        ui.ShowFeedback(true, "Good. Raising the alarm first warns everyone in the building.");
        Complete(TrainingStep.RaiseAlarm, "Alarm raised");
        GoTo(TrainingStep.ChooseExtinguisher);
    }

    public void ExtinguisherPicked(ExtinguisherType type)
    {
        if (CurrentStep == TrainingStep.RaiseAlarm)
        {
            RecordMistake("Picked up an extinguisher before raising the alarm");
            ui.ShowFeedback(false, "Raise the alarm first! Press the red FIRE ALARM button.");
            return;
        }
        if (CurrentStep != TrainingStep.ChooseExtinguisher && CurrentStep != TrainingStep.Extinguish) return;

        extinguisherUsed = type.ToString();
        // The right choice depends on this run's fire type (DrillScenario).
        var verdict = DrillScenario.Rate(type);
        bool good = verdict == AgentVerdict.Best || verdict == AgentVerdict.Ok;
        if (!good) RecordMistake(DrillScenario.PickMistake(type));
        ui.ShowFeedback(good, DrillScenario.PickMessage(type));
        if (CurrentStep == TrainingStep.ChooseExtinguisher)
        {
            Complete(TrainingStep.ChooseExtinguisher, "Picked " + type);
            GoTo(TrainingStep.Extinguish);
        }
    }

    public void FireOut()
    {
        if (CurrentStep >= TrainingStep.Evacuate) return;
        Complete(TrainingStep.Extinguish, "Fire put out with " + extinguisherUsed);
        ui.ShowFeedback(true, "The fire is out. Well done!");
        GoTo(TrainingStep.Evacuate);
    }

    // All the right extinguishers are used up and the fire is still burning: stop and leave.
    public void OutOfExtinguishers()
    {
        if (CurrentStep >= TrainingStep.Evacuate) return;
        Complete(CurrentStep, "Extinguishers empty, fire still burning, evacuated");
        ui.ShowFeedback(false, "The extinguishers are empty and the fire is still burning. Stop fighting it and evacuate now!");
        GoTo(TrainingStep.Evacuate);
    }

    public void FireTooBig()
    {
        if (CurrentStep >= TrainingStep.Evacuate) return;
        RecordMistake("The fire grew too big to fight");
        Complete(CurrentStep, "Fire too big, had to evacuate");
        ui.ShowFeedback(false, "The fire is too big. Stop fighting it and evacuate now!");
        GoTo(TrainingStep.Evacuate);
    }

    public void BlockedRouteEntered()
    {
        if (CurrentStep != TrainingStep.Evacuate) return;
        RecordMistake("Went toward the blocked Exit B");
        ui.ShowFeedback(false, "Boxes are blocking this exit. Use Exit A and stay low.");
    }

    public void ReachedAssembly()
    {
        if (CurrentStep != TrainingStep.Evacuate || finishing) return;
        finishing = true;
        Complete(TrainingStep.Evacuate, "Reached the assembly point");
        trainingEndTime = Time.time;   // the after-training quiz does not count as drill time
        // Clear the evacuation boxes so only the quiz is on screen.
        if (ui.instructionsPanel != null) ui.instructionsPanel.SetActive(false);
        if (ui.feedbackPanel != null) ui.feedbackPanel.SetActive(false);
        // The short quiz after the drill (TrainingQuiz), then the report.
        if (!TrainingQuiz.RunPost(() => GoTo(TrainingStep.Report))) GoTo(TrainingStep.Report);
    }

    public void RecordMistake(string mistake)
    {
        if (!mistakes.Contains(mistake)) mistakes.Add(mistake);
    }

    public void ShowHint(string text, bool queueVoice = false) { if (!finishing) ui.ShowHint(text, queueVoice); }

    public void AIQuestionAsked() { aiQuestions++; }

    // Suzan's AI uses this to know where the trainee is.
    public string GetProgressSummary()
    {
        bool fireStarted = CurrentStep != TrainingStep.Welcome && CurrentStep != TrainingStep.Inspection;
        string fire = fireStarted ? $"The fire started at: {DrillScenario.AIDescription}." : "There is no fire yet: the trainee is still looking for hazards (do not mention a fire or an extinguisher choice).";
        return $"Current step: {CurrentStep}. {fire} Hazards found: {foundHazards.Count} of {hazardsToFind}. " +
               $"Alarm raised: {(alarmRaised ? "yes" : "no")}. Extinguisher picked: {extinguisherUsed}. " +
               $"Mistakes so far: {(mistakes.Count == 0 ? "none" : string.Join("; ", mistakes))}.";
    }

    public void Restart()
    {
        SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
    }

    // ---------- Inside the manager ----------
    System.Collections.IEnumerator StartFireAfter(float seconds)
    {
        yield return new WaitForSeconds(seconds);
        if (CurrentStep == TrainingStep.Inspection) GoTo(TrainingStep.RaiseAlarm);
    }

    void GoTo(TrainingStep step)
    {
        CurrentStep = step;
        StepStartTime = Time.time;
        switch (step)
        {
            case TrainingStep.Inspection:
                ui.ShowStep("Step 1 of 5: Inspection", InspectionText());
                VoiceGuide.Say(2, true);
                break;
            case TrainingStep.RaiseAlarm:
                fire.Ignite();
                string fireText = DrillScenario.FireStartText + " Point at the red FIRE ALARM button near Exit A and press Grip.";
                ui.ShowStep("Step 2 of 5: Raise the alarm", fireText);
                ui.ShowFireAlert("Raise the alarm first! Press the red FIRE ALARM button.");   // replaces the last hazard tip (e.g. the kettle one) with a red FIRE! box
                // The fire cuts off whatever Salem was saying, and he says what caught fire and what to do.
                if (!VoiceGuide.SayLine(fireText, true, true, protect: true)) { VoiceGuide.Say(3, true); }
                break;
            case TrainingStep.ChooseExtinguisher:
                ui.ShowStep("Step 3 of 5: Choose", DrillScenario.ChooseText);
                if (DrillScenario.Kind == FireKind.Electrical) VoiceGuide.Say(5);   // the recorded line says "electrical fire"
                else VoiceGuide.SayLine(DrillScenario.ChooseText, false);
                break;
            case TrainingStep.Extinguish:
                ui.ShowStep("Step 4 of 5: PASS", "Squeeze the Trigger once to pull the pin. Aim at the base. Squeeze the Trigger again to spray. Sweep side to side.");
                VoiceGuide.Say(6);
                break;
            case TrainingStep.Evacuate:
                ui.ShowStep("Step 5 of 5: Evacuate", "Leave by the nearest safe exit and go to the ASSEMBLY POINT. Stay low under smoke. If it is safe, help others get out too, but never put yourself in danger.");
                VoiceGuide.Say(11);
                break;
            case TrainingStep.Report:
                if (alarm) alarm.StopAlarm();
                VoiceGuide.Say(13, true);
                ui.ShowReport(BuildReport());
                TrainingRecords.Save();   // on the headset and on the trainer's laptop
                break;
        }
    }

    string InspectionText()
    {
        return $"Look around the office. Point at each fire hazard and press Grip. Found {foundHazards.Count} of {hazardsToFind}.";
    }

    void Complete(TrainingStep step, string result)
    {
        results[step] = $"{result} ({Time.time - StepStartTime:0} s)";
    }

    string BuildReport()
    {
        float total = TotalSeconds;
        if (Coworker.Present && !Coworker.Warned) RecordMistake(Coworker.MissedMistake);
        var sb = new StringBuilder();
        sb.AppendLine("<b>Training report</b>");
        sb.AppendLine($"Total time: {(int)(total / 60)} min {(int)(total % 60)} s");
        sb.AppendLine($"Score: {Score}/100");
        AddLine(sb, "1. Inspection", TrainingStep.Inspection);
        AddLine(sb, "2. Alarm", TrainingStep.RaiseAlarm);
        AddLine(sb, "3. Extinguisher choice", TrainingStep.ChooseExtinguisher);
        AddLine(sb, "4. Fire", TrainingStep.Extinguish);
        AddLine(sb, "5. Evacuation", TrainingStep.Evacuate);
        if (Coworker.Present) sb.AppendLine("6. Coworker: " + Coworker.ReportResult);
        sb.AppendLine($"Mistakes: {mistakes.Count}");
        foreach (string m in mistakes) sb.AppendLine("- " + m);
        sb.AppendLine($"Questions asked to the AI instructor: {aiQuestions}");
        if (TrainingQuiz.PreScore >= 0 && TrainingQuiz.PostScore >= 0)
        {
            sb.AppendLine($"Quiz: before {TrainingQuiz.PreScore}/{TrainingQuiz.Count}, after {TrainingQuiz.PostScore}/{TrainingQuiz.Count}");
            sb.AppendLine($"Confidence: before {TrainingQuiz.PreConfidence}/5, after {TrainingQuiz.PostConfidence}/5");
        }
        sb.AppendLine();
        sb.AppendLine("<i>This is a training aid. It does not replace certified fire safety training.</i>");
        return sb.ToString();
    }

    void AddLine(StringBuilder sb, string label, TrainingStep step)
    {
        sb.AppendLine($"{label}: {(results.TryGetValue(step, out string r) ? r : "not done")}");
    }
}
