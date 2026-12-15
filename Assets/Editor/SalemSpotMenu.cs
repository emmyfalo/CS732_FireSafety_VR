using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// CS732 > Add Salem Spot: creates (or selects) the marker for where Salem stands.
public static class SalemSpotMenu
{
    [MenuItem("CS732/Add Salem Spot")]
    static void AddSalemSpot()
    {
        var existing = Object.FindAnyObjectByType<SalemSpot>();
        if (existing != null)
        {
            Selection.activeGameObject = existing.gameObject;
            SceneView.lastActiveSceneView?.FrameSelected();
            return;
        }

        var go = new GameObject("SalemSpot");
        go.AddComponent<SalemSpot>();

        // Start where the Scene view is looking, on the floor.
        Vector3 p = Vector3.zero;
        var view = SceneView.lastActiveSceneView;
        if (view != null) p = view.pivot;
        if (Physics.Raycast(new Vector3(p.x, 2.5f, p.z), Vector3.down, out var hit, 5f, ~0, QueryTriggerInteraction.Ignore))
            p.y = hit.point.y;
        else
            p.y = 0f;
        go.transform.position = p;

        Undo.RegisterCreatedObjectUndo(go, "Add Salem Spot");
        Selection.activeGameObject = go;
        EditorSceneManager.MarkSceneDirty(go.scene);
    }
}
