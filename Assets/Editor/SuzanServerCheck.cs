#if UNITY_EDITOR
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.Networking;

// Checks the connection between AIInstructor and the AI server.
// Menu: CS732 > Start Local AI Server   and   CS732 > Test Server Connection
public static class SuzanServerCheck
{
    [MenuItem("CS732/Start Local AI Server")]
    public static void StartServer()
    {
        string root = Path.GetDirectoryName(Application.dataPath);
        string bat = Path.Combine(root, "LocalBackend", "start_server.bat");
        if (!File.Exists(bat)) { Debug.LogError("[Server] Not found: " + bat); return; }
        var psi = new System.Diagnostics.ProcessStartInfo(bat)
        {
            UseShellExecute = true,
            WorkingDirectory = Path.GetDirectoryName(bat)
        };
        System.Diagnostics.Process.Start(psi);
        Debug.Log("[Server] Started the local server window. Paste the API key there, or press Enter for MOCK mode.");
    }

    [MenuItem("CS732/Test Server Connection")]
    public static void TestConnection()
    {
        var panel = GameObject.Find("UI_AIPanel");
        var ai = panel != null ? panel.GetComponent<AIInstructor>() : null;
        if (ai == null) { Debug.LogError("[Server] AIInstructor not found on UI_AIPanel."); return; }
        string url = ai.backendUrl;
        if (string.IsNullOrWhiteSpace(url)) { Debug.LogWarning("[Server] Backend Url is empty: the app uses offline answers only."); return; }

        var file = Resources.Load<TextAsset>("TrainingContent");
        var content = file != null ? JsonUtility.FromJson<TrainingContent>(file.text) : null;
        string manual = content != null ? content.manual : "";

        var body = new AIRequest
        {
            question = "Which extinguisher is best for an electrical fire?",
            context = "Answer ONLY using the SAFETY MANUAL below.\n\nSAFETY MANUAL:\n" + manual +
                      "\n\nTRAINEE PROGRESS:\nCurrent step: ChooseExtinguisher."
        };
        var req = new UnityWebRequest(url, "POST")
        {
            uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(JsonUtility.ToJson(body))),
            downloadHandler = new DownloadHandlerBuffer(),
            timeout = 30
        };
        req.SetRequestHeader("Content-Type", "application/json");
        Debug.Log("[Server] Sending a test question to " + url + " ...");
        var op = req.SendWebRequest();
        op.completed += _ =>
        {
            if (req.result == UnityWebRequest.Result.Success)
            {
                string answer = null;
                try { answer = JsonUtility.FromJson<AIResponse>(req.downloadHandler.text)?.answer; } catch { }
                if (string.IsNullOrWhiteSpace(answer))
                    Debug.LogError("[Server] Connected, but the reply is not {\"answer\": \"...\"}: " + req.downloadHandler.text);
                else
                    Debug.Log("[Server] CONNECTED OK (HTTP " + req.responseCode + "). Answer: " + answer);
            }
            else
            {
                Debug.LogError("[Server] NOT CONNECTED: " + req.error + " (HTTP " + req.responseCode + "). " +
                               "Is the server window open? Use CS732 > Start Local AI Server.");
            }
            req.Dispose();
        };
    }
}
#endif
