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
    int aiQuestions;
    bool alarmRaised;
    string extinguisherUsed = "none";

    void Awake() { Instance = this; }
    void Start() { ui.ShowStart(); }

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
        switch (type)
        {
            case ExtinguisherType.CO2:
                ui.ShowFeedback(true, "Correct. CO2 is the best choice for electrical fires and leaves no residue. Do not hold the horn, it gets very cold.");
                break;
            case ExtinguisherType.DryPowder:
                ui.ShowFeedback(true, "This works on electrical fires, but the powder makes it hard to see and damages computers. CO2 is better here.");
                break;
            case ExtinguisherType.Water:
                RecordMistake("Picked water for an electrical fire");
                ui.ShowFeedback(false, "Wrong! Water conducts electricity. Never use water on an electrical fire. Put it down and pick another one.");
                break;
        }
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
        RecordMistake("Went toward Exit B through the smoke");
        ui.ShowFeedback(false, "Smoke is blocking this exit. Stay low and use Exit A.");
    }

    public void ReachedAssembly()
    {
        if (CurrentStep != TrainingStep.Evacuate) return;
        Complete(TrainingStep.Evacuate, "Reached the assembly point");
        GoTo(TrainingStep.Report);
    }

    public void RecordMistake(string mistake)
    {
        if (!mistakes.Contains(mistake)) mistakes.Add(mistake);
    }

    public void ShowHint(string text) { ui.ShowHint(text); }

    public void AIQuestionAsked() { aiQuestions++; }

    // Suzan's AI uses this to know where the trainee is.
    public string GetProgressSummary()
    {
        return $"Current step: {CurrentStep}. Hazards found: {foundHazards.Count} of {hazardsToFind}. " +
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
                break;
            case TrainingStep.RaiseAlarm:
                fire.Ignite();
                ui.ShowStep("Step 2 of 5: Raise the alarm", "Fire! The kettle overheated and the papers piled next to it caught fire. Point at the red FIRE ALARM button near Exit A and press Grip.");
                break;
            case TrainingStep.ChooseExtinguisher:
                ui.ShowStep("Step 3 of 5: Choose", "The fire is small and Exit A is behind you. Grab the right extinguisher for an electrical fire.");
                break;
            case TrainingStep.Extinguish:
ui.ShowStep("Step 4 of 5: PASS", "Squeeze the Trigger once to pull the pin. Aim at the base. Squeeze the Trigger again to spray. Sweep side to side.");                break;
            case TrainingStep.Evacuate:
                if (smokeWall) smokeWall.Play();
                ui.ShowStep("Step 5 of 5: Evacuate", "Leave by the nearest safe exit and go to the ASSEMBLY POINT. Stay low under smoke. Do not use elevators.");
                break;
            case TrainingStep.Report:
                if (alarm) alarm.StopAlarm();
                ui.ShowReport(BuildReport());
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
        float total = Time.time - trainingStartTime;
        var sb = new StringBuilder();
        sb.AppendLine("<b>Training report</b>");
        sb.AppendLine($"Total time: {(int)(total / 60)} min {(int)(total % 60)} s");
        AddLine(sb, "1. Inspection", TrainingStep.Inspection);
        AddLine(sb, "2. Alarm", TrainingStep.RaiseAlarm);
        AddLine(sb, "3. Extinguisher choice", TrainingStep.ChooseExtinguisher);
        AddLine(sb, "4. Fire", TrainingStep.Extinguish);
        AddLine(sb, "5. Evacuation", TrainingStep.Evacuate);
        sb.AppendLine($"Mistakes: {mistakes.Count}");
        foreach (string m in mistakes) sb.AppendLine("- " + m);
        sb.AppendLine($"Questions asked to the AI instructor: {aiQuestions}");
        sb.AppendLine();
        sb.AppendLine("<i>This is a training aid. It does not replace certified fire safety training.</i>");
        return sb.ToString();
    }

    void AddLine(StringBuilder sb, string label, TrainingStep step)
    {
        sb.AppendLine($"{label}: {(results.TryGetValue(step, out string r) ? r : "not done")}");
    }
}
