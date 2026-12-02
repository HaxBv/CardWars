using UnityEditor;

// Retain the old window type for existing Editor layouts. The test UI lives in Game View.
internal sealed class BoardAdmissionStageAWindow : EditorWindow
{
    private void OnGUI() => EditorGUILayout.HelpBox(
        "En Play Mode, usa Board Admission Stage A en el panel PvP de Game View.", MessageType.Info);
}
