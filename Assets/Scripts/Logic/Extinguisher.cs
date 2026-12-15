using UnityEngine;

public enum ExtinguisherType { Water, CO2, DryPowder }

public class Extinguisher : MonoBehaviour
{
    public ExtinguisherType type;
    public Transform nozzle;           // Nozzle (blue arrow = spray direction)
    public ParticleSystem sprayEffect; // SprayEffect
    public AudioSource sprayAudio;     // SprayAudio
    public float range = 4f;           // metres
    public float sprayTime = 15f;      // seconds before it is empty

    public bool PinPulled { get; private set; }
    public bool IsEmpty => timeLeft <= 0f;
    public bool IsSpraying => spraying;   // read by RealismPlus for the spray rumble
    bool spraying;
    float timeLeft;

    void Awake() { timeLeft = sprayTime; }

    // XR Grab Interactable > Select Entered
    public void OnGrabbed()
    {
        GetComponent<Rigidbody>().constraints = RigidbodyConstraints.None; // real physics after the first grab
        TrainingManager.Instance.ExtinguisherPicked(type);
    }

    // Called by ExtinguisherPin
    public void PullPin()
    {
        PinPulled = true;
        TrainingManager.Instance.ShowHint("Pin pulled. Aim at the base of the fire and hold the Trigger.");
    }

    // The pulled pin drops to the floor (like a real one), instead of just disappearing.
    public static void DropPin(GameObject pin)
    {
        if (pin == null || pin.transform.parent == null) return;   // already dropped
        Vector3 side = pin.transform.parent.right;
        pin.transform.SetParent(null, true);
        foreach (var it in pin.GetComponents<UnityEngine.XR.Interaction.Toolkit.Interactables.XRBaseInteractable>())
            it.enabled = false;                                     // it cannot be "pulled" again
        var col = pin.GetComponent<Collider>();
        if (col == null) col = pin.AddComponent<BoxCollider>();
        col.isTrigger = false;
        if (col is MeshCollider mc) mc.convex = true;               // a moving mesh collider must be convex
        var rb = pin.GetComponent<Rigidbody>();
        if (rb == null) rb = pin.AddComponent<Rigidbody>();
        rb.isKinematic = false;
        rb.useGravity = true;
        rb.mass = 0.05f;
        rb.linearVelocity = side * 0.6f + Vector3.up * 0.4f;        // a small flick to the side, then it falls
        rb.angularVelocity = Random.insideUnitSphere * 8f;
        pin.layer = LayerMask.NameToLayer("Ignore Raycast");        // never blocks pointing or the spray
        Object.Destroy(pin, 60f);
    }

    // XR Grab Interactable > Activated (Trigger pressed while holding)
    public void StartSpray()
    {
        var tm = TrainingManager.Instance;
        // The fire cannot be fought before the alarm is raised.
        if (tm.CurrentStep == TrainingStep.RaiseAlarm)
        {
            tm.ShowHint("Raise the alarm first! Press the red FIRE ALARM button.");
            return;
        }
                if (!PinPulled)
        {
            PullPin();
            var pin = transform.Find("Pin");
            if (pin != null) DropPin(pin.gameObject);
            tm.ShowHint("Pin pulled! Squeeze the Trigger again to spray at the base of the fire.");
            return;
        }
        if (timeLeft <= 0f)
        {
            tm.ShowHint("Empty! If the fire is still small, grab another suitable extinguisher. If not, evacuate now.");
            return;
        }
        // Already in the hand when the alarm was raised: count it as chosen now.
        if (tm.CurrentStep == TrainingStep.ChooseExtinguisher) tm.ExtinguisherPicked(type);

        spraying = true;
        if (sprayEffect != null) sprayEffect.Play();
        if (sprayAudio != null) sprayAudio.Play();
    }

    // XR Grab Interactable > Deactivated and Select Exited
    public void StopSpray()
    {
        spraying = false;
        if (sprayEffect != null) sprayEffect.Stop();
        if (sprayAudio != null) sprayAudio.Stop();
    }

        // XR Grab Interactable > Select Exited: after letting go, use real physics
    public void OnReleased()
    {
        StartCoroutine(UsePhysicsNextFrame());
    }

    System.Collections.IEnumerator UsePhysicsNextFrame()
    {
        yield return null; // wait one frame, after the toolkit restores the Rigidbody
        var rb = GetComponent<Rigidbody>();
        rb.isKinematic = false;
        rb.useGravity = true;
    }

    void Update()
    {
        if (!spraying) return;
        timeLeft -= Time.deltaTime;
        if (timeLeft <= 0f)
        {
            StopSpray();
            TrainingManager.Instance.ShowHint("Empty! If the fire is still small, grab another suitable extinguisher. If not, evacuate now.");
            return;
        }

        // Find everything the spray passes through (trigger colliders too).
        RaycastHit[] hits = Physics.RaycastAll(nozzle.position, nozzle.forward, range, ~0, QueryTriggerInteraction.Collide);

        // Where does the spray first reach a fire?
        float fireAt = float.MaxValue;
        foreach (var h in hits)
            if (h.collider.GetComponentInParent<FireController>() != null) fireAt = Mathf.Min(fireAt, h.distance);

        // The spray stops at the first solid object (a wall), but not at this extinguisher, and not at things
        // right next to the fire (the waste bin's wall, the laptop next to the perfume, the desk edge): the spray
        // goes over and around those in real life, so every fire type can be put out.
        const float NearFire = 0.6f;
        float stopAt = range;
        foreach (var h in hits)
            if (!h.collider.isTrigger && !h.collider.transform.IsChildOf(transform) && h.distance < fireAt - NearFire)
                stopAt = Mathf.Min(stopAt, h.distance);

        FireController fire = null;
        bool atBase = false;
        foreach (var h in hits)
        {
            if (h.distance > stopAt) continue;
            var f = h.collider.GetComponentInParent<FireController>();
            if (f == null) continue;
            fire = f;
            if (h.collider.CompareTag("FireBase")) atBase = true;
        }
        if (fire != null) fire.ApplyAgent(type, atBase, Time.deltaTime);
    }
}
