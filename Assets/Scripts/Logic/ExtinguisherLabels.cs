using UnityEngine;

// The dark "CO2" label plate is flat but the extinguisher is round, so its edges stuck out.
// At start this makes the plate a little narrower and tucks it closer to the body, so the edges sit on
// the surface. (Only the plate's size and position change; it stays the same quad, attached to the
// extinguisher.) feature/realism branch; adds itself, finds the plates by name.
public class ExtinguisherLabels : MonoBehaviour
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Install()
    {
        Fit();
        UnityEngine.SceneManagement.SceneManager.sceneLoaded += (scene, mode) => Fit();
    }

    static void Fit()
    {
        foreach (var mf in FindObjectsByType<MeshFilter>(FindObjectsSortMode.None))
        {
            if (mf.name != "LabelBack") continue;
            Transform ext = mf.transform;
            while (ext != null && !ext.name.StartsWith("Extinguisher_")) ext = ext.parent;
            if (ext == null) continue;

            var t = mf.transform;
            if (Mathf.Abs(Vector3.Dot(t.right.normalized, ext.up)) > 0.5f) continue;   // a vertical plate: fine as it is
            if (t.localScale.x <= t.localScale.y) continue;                              // already narrow

            var s = t.localScale;
            t.localScale = new Vector3(s.x * 0.75f, s.y, s.z);          // 11 cm -> about 8 cm wide
            t.localPosition += new Vector3(0f, 0f, 0.003f);            // a little closer to the body (behind the text)
        }
    }
}
