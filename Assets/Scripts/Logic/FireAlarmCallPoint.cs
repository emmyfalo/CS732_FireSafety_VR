using UnityEngine;

public class FireAlarmCallPoint : MonoBehaviour
{
    public AudioSource alarmAudio;   // AlarmAudio
    public GameObject[] alarmLights; // AlarmLight_1, AlarmLight_2
    public float flashSpeed = 2f;

    bool ringing;

    // XR Simple Interactable > Select Entered
    public void Press()
    {
        var tm = TrainingManager.Instance;
        if (tm.CurrentStep < TrainingStep.RaiseAlarm)
        {
            tm.ShowHint("Use the fire alarm only when there is a fire.");
            return;
        }
        if (ringing || tm.CurrentStep == TrainingStep.Report) return;
        ringing = true;
        if (alarmAudio != null) alarmAudio.Play();
        tm.AlarmRaised();
    }

    public void StopAlarm()
    {
        ringing = false;
        if (alarmAudio != null) alarmAudio.Stop();
        foreach (var l in alarmLights) if (l != null) l.SetActive(false);
    }

    void Update()
    {
        if (!ringing) return;
        bool on = Mathf.Repeat(Time.time * flashSpeed, 1f) < 0.5f;
        foreach (var l in alarmLights) if (l != null) l.SetActive(on);
    }
}
