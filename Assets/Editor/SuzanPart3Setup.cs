#if UNITY_EDITOR
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

// One-click setup for Part 3 (AI instructor). Menu: CS732 > Setup AI Instructor (Part 3)
public static class SuzanPart3Setup
{
    const string PrefabPath = "Assets/Prefabs/QuestionButton.prefab";

    [MenuItem("CS732/Setup AI Instructor (Part 3)")]
    public static void Setup()
    {
        var scene = EditorSceneManager.GetActiveScene();

        GameObject panel = Find("UI_AIPanel");
        GameObject answer = Find("AnswerText");
        GameObject container = Find("SuggestionsContainer");
        if (panel == null || answer == null || container == null)
        {
            Debug.LogError("[Part 3] Could not find UI_AIPanel, AnswerText or SuggestionsContainer in the open scene. Open FireTraining.unity first.");
            return;
        }

        // 1. Vertical Layout Group on SuggestionsContainer
        var vlg = container.GetComponent<VerticalLayoutGroup>();
        if (vlg == null) vlg = Undo.AddComponent<VerticalLayoutGroup>(container);
        vlg.spacing = 6;
        vlg.childAlignment = TextAnchor.UpperCenter;
        vlg.childControlWidth = true;
        vlg.childControlHeight = true;
        vlg.childForceExpandWidth = true;
        vlg.childForceExpandHeight = false;

        // Fit 6 buttons between AnswerText and the bottom of the panel (panel is 800 x 700).
        var crt = container.GetComponent<RectTransform>();
        Undo.RecordObject(crt, "Resize SuggestionsContainer");
        crt.anchorMin = crt.anchorMax = new Vector2(0.5f, 0.5f);
        crt.pivot = new Vector2(0.5f, 0.5f);
        crt.anchoredPosition = new Vector2(0, -180);
        crt.sizeDelta = new Vector2(720, 320);

        // 2. QuestionButton prefab
        Button prefab;
        {
            var res = new TMP_DefaultControls.Resources
            {
                standard = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd")
            };
            GameObject go = TMP_DefaultControls.CreateButton(res);
            go.name = "QuestionButton";
            go.layer = container.layer;
            var rt = go.GetComponent<RectTransform>();
            rt.sizeDelta = new Vector2(720, 48);
            var le = go.AddComponent<LayoutElement>();
            le.preferredWidth = 720;
            le.preferredHeight = 48;

            var img = go.GetComponent<Image>();
            img.color = new Color(0.20f, 0.24f, 0.30f, 1f);
            var colors = go.GetComponent<Button>().colors;
            colors.highlightedColor = new Color(0.55f, 0.75f, 1f, 1f);
            colors.pressedColor = new Color(0.4f, 0.6f, 0.9f, 1f);
            go.GetComponent<Button>().colors = colors;

            var tmp = go.GetComponentInChildren<TextMeshProUGUI>();
            tmp.text = "Question";
            tmp.fontSize = 26;
            tmp.textWrappingMode = TextWrappingModes.NoWrap;
            tmp.overflowMode = TextOverflowModes.Ellipsis;
            tmp.color = Color.white;
            tmp.alignment = TextAlignmentOptions.MidlineLeft;
            var trt = tmp.rectTransform;
            trt.offsetMin = new Vector2(20, 0);
            trt.offsetMax = new Vector2(-20, 0);
            foreach (Transform t in go.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = container.layer;

            if (!AssetDatabase.IsValidFolder("Assets/Prefabs")) AssetDatabase.CreateFolder("Assets", "Prefabs");
            GameObject saved = PrefabUtility.SaveAsPrefabAsset(go, PrefabPath);
            Object.DestroyImmediate(go);
            prefab = saved.GetComponent<Button>();
            Debug.Log("[Part 3] Saved " + PrefabPath);
        }

        // 3. AIInstructor on UI_AIPanel
        var ai = panel.GetComponent<AIInstructor>();
        if (ai == null) ai = Undo.AddComponent<AIInstructor>(panel);
        Undo.RecordObject(ai, "Wire AIInstructor");
        ai.answerText = answer.GetComponent<TMP_Text>();
        ai.suggestionsContainer = container.transform;
        ai.questionButtonPrefab = prefab;
        ai.timeoutSeconds = 5;
        ai.hintAfterSeconds = 60f;
        EditorUtility.SetDirty(ai);

        if (ai.answerText == null)
            Debug.LogError("[Part 3] AnswerText has no TextMeshPro component.");

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Selection.activeGameObject = panel;
        Debug.Log("[Part 3] Done: AIInstructor added to UI_AIPanel and wired. Scene saved.");
    }

    [MenuItem("CS732/Use Local AI Server (localhost:8000)")]
    public static void UseLocalServer() { SetBackend("http://localhost:8000/ask"); }

    [MenuItem("CS732/Use Offline Answers Only (empty URL)")]
    public static void UseOffline() { SetBackend(""); }

    static void SetBackend(string url)
    {
        GameObject panel = Find("UI_AIPanel");
        var ai = panel != null ? panel.GetComponent<AIInstructor>() : null;
        if (ai == null) { Debug.LogError("[Part 3] Run 'Setup AI Instructor (Part 3)' first."); return; }
        Undo.RecordObject(ai, "Set Backend Url");
        ai.backendUrl = url;
        EditorUtility.SetDirty(ai);
        if (url.StartsWith("http://"))
            PlayerSettings.insecureHttpOption = InsecureHttpOption.AlwaysAllowed; // the local server is http
        var scene = EditorSceneManager.GetActiveScene();
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        AssetDatabase.SaveAssets();
        Debug.Log("[Part 3] Backend Url = '" + url + "'. Scene saved.");
    }

    static GameObject Find(string name)
    {
        return Resources.FindObjectsOfTypeAll<GameObject>()
            .FirstOrDefault(g => g.name == name && g.scene.IsValid() && !EditorUtility.IsPersistent(g));
    }
}
#endif
