using UnityEngine;

public class HazardSpot : MonoBehaviour
{
    public string hazardName = "Overloaded power strip";
    [TextArea] public string explanation = "Too many plugs can overheat and start an electrical fire.";
    public GameObject highlightRing; // the HighlightRing child

    bool found;

    // XR Simple Interactable > Select Entered
    public void Found()
    {
        if (found || TrainingManager.Instance.CurrentStep != TrainingStep.Inspection) return;
        found = true;
        if (highlightRing != null) highlightRing.SetActive(true);
        TrainingManager.Instance.HazardFound(hazardName, explanation);
    }
}
