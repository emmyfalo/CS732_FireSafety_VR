using UnityEngine;

// Where Salem stands. Move and rotate this object in the Scene view (not in Play mode), then save the scene.
// The blue arrow is the way he faces. If there is no SalemSpot in the scene, he picks a place by himself.
public class SalemSpot : MonoBehaviour
{
#if UNITY_EDITOR
    void OnDrawGizmos()
    {
        Vector3 p = transform.position;
        Vector3 f = transform.forward; f.y = 0f;
        if (f.sqrMagnitude < 0.001f) f = Vector3.forward;
        f.Normalize();

        Gizmos.color = new Color(1f, 0.5f, 0.1f, 0.9f);
        // body outline: feet circle, head and a line for the body (about 1.8 m tall)
        const int n = 24;
        for (int i = 0; i < n; i++)
        {
            float a = i * Mathf.PI * 2f / n, b = (i + 1) * Mathf.PI * 2f / n;
            Gizmos.DrawLine(p + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * 0.3f, p + new Vector3(Mathf.Cos(b), 0f, Mathf.Sin(b)) * 0.3f);
        }
        Gizmos.DrawWireCube(p + Vector3.up * 0.95f, new Vector3(0.45f, 1.3f, 0.3f));
        Gizmos.DrawWireSphere(p + Vector3.up * 1.73f, 0.13f);

        // facing direction
        Gizmos.color = new Color(0.2f, 0.6f, 1f);
        Vector3 a0 = p + Vector3.up * 0.05f;
        Vector3 a1 = a0 + f * 0.7f;
        Gizmos.DrawLine(a0, a1);
        Vector3 side = Vector3.Cross(Vector3.up, f) * 0.12f;
        Gizmos.DrawLine(a1, a1 - f * 0.18f + side);
        Gizmos.DrawLine(a1, a1 - f * 0.18f - side);

        UnityEditor.Handles.Label(p + Vector3.up * 2.05f, "Salem");
    }
#endif
}
