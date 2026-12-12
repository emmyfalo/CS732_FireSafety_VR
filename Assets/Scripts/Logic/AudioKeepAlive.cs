using UnityEngine;
using System.Collections.Generic;

// The Quest can pause app sound (screenshots, recording, system menu).
// When the app comes back, restart the sound system and the looping sounds.
public class AudioKeepAlive : MonoBehaviour
{
    void OnApplicationFocus(bool focus) { if (focus) Restart(); }
    void OnApplicationPause(bool paused) { if (!paused) Restart(); }

    void Restart()
    {
        AudioListener.pause = false;
        var loops = new List<AudioSource>();
        foreach (var s in FindObjectsByType<AudioSource>(FindObjectsSortMode.None))
            if (s.isPlaying && s.loop) loops.Add(s);   // fire, alarm, spray
        AudioSettings.Reset(AudioSettings.GetConfiguration());
        foreach (var s in loops) s.Play();
    }
}