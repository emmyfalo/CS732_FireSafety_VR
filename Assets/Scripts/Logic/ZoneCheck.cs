using UnityEngine;

public enum ZoneType { AssemblyPoint, BlockedRoute }

// We check the head position because teleporting jumps over trigger colliders.
[RequireComponent(typeof(Collider))]
public class ZoneCheck : MonoBehaviour
{
    public ZoneType zone;
    Collider area;
    Transform head;
    bool inside;

    void Start()
    {
        area = GetComponent<Collider>();
        head = Camera.main.transform; // the XR Origin camera has the MainCamera tag
    }

    void Update()
    {
        var tm = TrainingManager.Instance;
        if (tm.CurrentStep != TrainingStep.Evacuate) { inside = false; return; }
        bool now = area.bounds.Contains(head.position);
        if (now && !inside)
        {
            if (zone == ZoneType.AssemblyPoint) tm.ReachedAssembly();
            else tm.BlockedRouteEntered();
        }
        inside = now;
    }
}
