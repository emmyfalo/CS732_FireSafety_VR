using UnityEngine;

public class FireController : MonoBehaviour
{
    public ParticleSystem fireEffect;  // FireEffect
    public ParticleSystem smokeEffect; // SmokeEffect
    public Light fireLight;            // FireLight
    public AudioSource fireAudio;      // FireAudio

    [Header("Fire size (0 = out, 1 = too big)")]
    public float startIntensity = 0.3f;
    public float growPerSecond = 0.01f;  // about 70 s from start to too big
    public float baseHitPower = 0.15f;   // spraying the base
    public float flamesHitPower = 0.03f; // spraying the flames (weak)
    public float waterGrowPower = 0.05f; // water makes it worse

    [Header("Look")]
    public float maxEmission = 60f;
    public float maxLightIntensity = 4f;

    public float Intensity { get; private set; }
    bool burning;
    bool tooBigSent;
    float lastHint = -10f;
    float baseSize = 1f;

    void Awake()
    {
        if (fireEffect != null) baseSize = fireEffect.main.startSizeMultiplier;
    }

    public void Ignite()
    {
        Intensity = startIntensity;
        burning = true;
        fireLight.gameObject.SetActive(true);
        fireLight.enabled = true;
        fireEffect.Play();
        smokeEffect.Play();
        fireAudio.Play();
        UpdateLook();
    }

    void Update()
    {
        if (!burning) return;
        Intensity = Mathf.Min(1f, Intensity + growPerSecond * Time.deltaTime);
        if (Intensity >= 1f && !tooBigSent)
        {
            tooBigSent = true;
            TrainingManager.Instance.FireTooBig();
        }
        UpdateLook();
    }

    // Called by Extinguisher every frame while it sprays at the fire.
    public void ApplyAgent(ExtinguisherType agent, bool atBase, float dt)
    {
        if (!burning || tooBigSent) return;

        var verdict = DrillScenario.Rate(agent);   // depends on this run's fire type
        if (verdict == AgentVerdict.Wrong)
        {
            Intensity += waterGrowPower * dt;
            TrainingManager.Instance.RecordMistake(DrillScenario.SprayMistake);
            Hint(DrillScenario.SprayWrongHint);
        }
        else if (verdict == AgentVerdict.Weak)
        {
            // CO2 on burning paper: it knocks the flames down a little but does not cool, so it works badly.
            if (atBase) Intensity -= baseHitPower * 0.3f * dt;
            Hint(DrillScenario.SprayWeakHint);
        }
        else if (atBase)
        {
            Intensity -= baseHitPower * dt;
        }
        else
        {
            Intensity -= flamesHitPower * dt;
            Hint("Aim lower, at the base of the fire.");
        }

        if (Intensity <= 0f) PutOut();
    }

    void PutOut()
    {
        burning = false;
        Intensity = 0f;
        fireEffect.Stop();
        smokeEffect.Stop();
        fireAudio.Stop();
        fireLight.gameObject.SetActive(false);
        TrainingManager.Instance.FireOut();
    }

    void UpdateLook()
    {
        var emission = fireEffect.emission;
        emission.rateOverTime = maxEmission * Intensity;
        var main = fireEffect.main;
        main.startSizeMultiplier = baseSize * Mathf.Lerp(0.5f, 1.5f, Intensity);
        fireLight.intensity = maxLightIntensity * Intensity;
        fireAudio.volume = Mathf.Lerp(0.3f, 1f, Intensity);
    }

    void Hint(string text)
    {
        if (Time.time - lastHint < 3f) return; // not every frame
        lastHint = Time.time;
        TrainingManager.Instance.ShowHint(text);
    }
}
