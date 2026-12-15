using UnityEngine;
using System.Collections;
using System.Collections.Generic;

// The Quest can pause app sound (screenshots, recording, system menu, or the headset going to sleep
// during a break). When the app comes back, restart the sound system and the looping sounds.
// After a long sleep the sound device is often not ready at the moment the app gets focus, so we
// restart again a little later, and a watchdog restarts the sound if the audio clock ever stops.
public class AudioKeepAlive : MonoBehaviour
{
    double lastDsp; float stuckFor; float cooldown;

    void OnApplicationFocus(bool focus) { if (focus) StartCoroutine(RestartSoon()); }
    void OnApplicationPause(bool paused) { if (!paused) StartCoroutine(RestartSoon()); }

    IEnumerator RestartSoon()
    {
        Restart();
        yield return new WaitForSecondsRealtime(1.0f);
        Restart();                       // the sound device may only be ready now
        yield return new WaitForSecondsRealtime(3.0f);
        if (AudioSettings.dspTime <= lastDsp) Restart();
    }

    void Update()
    {
        // Watchdog: while the app runs, the audio clock must keep moving. If it is stuck for 2 s, the
        // sound system died (for example after the headset slept), so restart it.
        double dsp = AudioSettings.dspTime;
        if (cooldown > 0f) cooldown -= Time.unscaledDeltaTime;
        if (dsp > lastDsp) { stuckFor = 0f; lastDsp = dsp; return; }
        stuckFor += Time.unscaledDeltaTime;
        if (stuckFor > 2f && cooldown <= 0f)
        {
            Debug.Log("AudioKeepAlive: the sound stopped, restarting it.");
            Restart(); stuckFor = 0f; cooldown = 5f;
        }
    }

    void Restart()
    {
        AudioListener.pause = false;
        var loops = new List<AudioSource>();
        foreach (var s in FindObjectsByType<AudioSource>(FindObjectsSortMode.None))
            if (s.loop && s.clip != null && (s.isPlaying || s.time > 0f)) loops.Add(s);   // fire, alarm, spray
        AudioSettings.Reset(AudioSettings.GetConfiguration());
        foreach (var s in loops) if (s.isActiveAndEnabled) s.Play();
        lastDsp = AudioSettings.dspTime;
    }
}
