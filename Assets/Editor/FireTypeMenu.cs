using UnityEditor;

// CS732 > Fire Type: choose which fire the next Play run uses (editor only, for testing and the demo).
// The headset build always picks a random fire type.
public static class FireTypeMenu
{
    const string Key = "CS732_FireType";
    const string Root = "CS732/Fire Type/";

    [MenuItem(Root + "Random", false, 100)] static void Random() => EditorPrefs.SetInt(Key, -1);
    [MenuItem(Root + "Electrical (kettle or power strip)", false, 101)] static void Electrical() => EditorPrefs.SetInt(Key, 0);
    [MenuItem(Root + "Paper in the bin (Class A)", false, 102)] static void Paper() => EditorPrefs.SetInt(Key, 1);
    [MenuItem(Root + "Burning liquid (Class B)", false, 103)] static void Liquid() => EditorPrefs.SetInt(Key, 2);

    [MenuItem(Root + "Random", true)] static bool RandomCheck() { Menu.SetChecked(Root + "Random", EditorPrefs.GetInt(Key, -1) < 0); return true; }
    [MenuItem(Root + "Electrical (kettle or power strip)", true)] static bool ElectricalCheck() { Menu.SetChecked(Root + "Electrical (kettle or power strip)", EditorPrefs.GetInt(Key, -1) == 0); return true; }
    [MenuItem(Root + "Paper in the bin (Class A)", true)] static bool PaperCheck() { Menu.SetChecked(Root + "Paper in the bin (Class A)", EditorPrefs.GetInt(Key, -1) == 1); return true; }
    [MenuItem(Root + "Burning liquid (Class B)", true)] static bool LiquidCheck() { Menu.SetChecked(Root + "Burning liquid (Class B)", EditorPrefs.GetInt(Key, -1) == 2); return true; }
}
