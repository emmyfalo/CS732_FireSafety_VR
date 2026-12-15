using UnityEngine;

public class ExtinguisherPin : MonoBehaviour
{
    public Extinguisher extinguisher; // the parent extinguisher

    // Pin's XR Simple Interactable > Select Entered
    public void Pull()
    {
        if (extinguisher.PinPulled) return;
        extinguisher.PullPin();
        Extinguisher.DropPin(gameObject); // the pin falls to the floor
    }
}
