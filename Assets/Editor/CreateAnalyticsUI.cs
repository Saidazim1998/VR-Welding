using UnityEngine;
using UnityEngine.UIElements;
using UnityEditor;

public class CreateAnalyticsUI
{
    [MenuItem("Tools/Create Welding Analytics UI")]
    public static void Execute()
    {
        // ── UXML ───────────────────────────────────────────
        var uxml = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>(
            "Assets/UI/AnalyticsPanel.uxml");
        if (uxml == null) { Debug.LogError("AnalyticsPanel.uxml topilmadi!"); return; }

        // ── PanelSettings ──────────────────────────────────
        PanelSettings ps = null;
        var guids = AssetDatabase.FindAssets("t:PanelSettings");
        foreach (var g in guids)
        {
            ps = AssetDatabase.LoadAssetAtPath<PanelSettings>(
                AssetDatabase.GUIDToAssetPath(g));
            if (ps != null) break;
        }
        if (ps == null) { Debug.LogError("PanelSettings topilmadi!"); return; }

        // ── Duplicate tekshiruv ────────────────────────────
        var existing = GameObject.Find("Analytics UI");
        if (existing != null)
        {
            Debug.LogWarning("[Analytics UI] Allaqachon mavjud — qayta yaratilmadi.");
            Selection.activeGameObject = existing;
            return;
        }

        // ── GameObject ─────────────────────────────────────
        var go = new GameObject("Analytics UI");
        Undo.RegisterCreatedObjectUndo(go, "Create Analytics UI");

        // UIDocument — SerializedObject bilan
        var doc  = go.AddComponent<UIDocument>();
        var docSO = new SerializedObject(doc);

        // property nomlarini iteratsiya bilan topamiz
        var iter = docSO.GetIterator();
        while (iter.NextVisible(true))
        {
            if (iter.name.ToLower().Contains("panelsetting") && iter.propertyType == SerializedPropertyType.ObjectReference)
                iter.objectReferenceValue = ps;
            if ((iter.name.ToLower().Contains("visualtree") || iter.name.ToLower().Contains("sourceasset"))
                && iter.propertyType == SerializedPropertyType.ObjectReference)
                iter.objectReferenceValue = uxml;
        }
        docSO.ApplyModifiedPropertiesWithoutUndo();

        // WeldingResultsUI
        var resultsUI = go.AddComponent<WeldingResultsUI>();

        // ── Tutorial Manager: WeldingAnalytics qo'shish ────
        var tmGO = GameObject.Find("Tutorial Manager");
        WeldingAnalytics analytics = null;
        TutorialManager tm = null;

        if (tmGO != null)
        {
            analytics = tmGO.GetComponent<WeldingAnalytics>();
            if (analytics == null) analytics = Undo.AddComponent<WeldingAnalytics>(tmGO);
            tm = tmGO.GetComponent<TutorialManager>();
        }

        // ── WeldingAnalytics wiring ─────────────────────────
        if (analytics != null)
        {
            var aSO = new SerializedObject(analytics);
            aSO.FindProperty("resultsUI").objectReferenceValue = resultsUI;

            // WeldMaskController
            var weldGen = GameObject.Find("Weld Generator");
            if (weldGen != null)
            {
                var wmc = weldGen.GetComponent<WeldMaskController>();
                if (wmc != null) aSO.FindProperty("weldController").objectReferenceValue = wmc;
            }

            // WeldBeadPainter
            var weldPinGO = GameObject.Find("WeldingPin");
            if (weldPinGO != null)
            {
                var painter = weldPinGO.GetComponent<WeldBeadPainter>();
                if (painter != null) aSO.FindProperty("beadPainter").objectReferenceValue = painter;
            }

            aSO.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(tmGO);
        }

        // ── TutorialManager.analytics ───────────────────────
        if (tm != null && analytics != null)
        {
            var tmSO = new SerializedObject(tm);
            tmSO.FindProperty("analytics").objectReferenceValue = analytics;
            tmSO.ApplyModifiedPropertiesWithoutUndo();
        }

        EditorUtility.SetDirty(go);
        Selection.activeGameObject = go;

        Debug.Log("[Analytics UI] Barcha komponentlar yaratildi va ulandi.");
    }
}
