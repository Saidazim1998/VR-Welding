using UnityEngine;
using UnityEditor;

public class WireAnalytics
{
    [MenuItem("Tools/Wire Analytics (WeldingAnalytics + ResultsUI)")]
    public static void Execute()
    {
        // ── 1. WeldingAnalytics → Tutorial Manager ga qo'shish ─
        var tutorialManagerGO = GameObject.Find("Tutorial Manager");
        if (tutorialManagerGO == null)
        {
            Debug.LogError("[Wire] 'Tutorial Manager' topilmadi.");
            return;
        }

        var analytics = tutorialManagerGO.GetComponent<WeldingAnalytics>();
        if (analytics == null)
            analytics = tutorialManagerGO.AddComponent<WeldingAnalytics>();

        // ── 2. WeldingResultsUI → Analytics UI objectdan olish ─
        var analyticsUIGO = GameObject.Find("Analytics UI");
        if (analyticsUIGO == null)
        {
            Debug.LogError("[Wire] 'Analytics UI' topilmadi. " +
                "Avval Tools > Create Welding Analytics UI ni ishlatng.");
            return;
        }

        var resultsUI = analyticsUIGO.GetComponent<WeldingResultsUI>();
        if (resultsUI == null)
        {
            Debug.LogError("[Wire] WeldingResultsUI topilmadi 'Analytics UI' da.");
            return;
        }

        // ── 3. WeldingAnalytics fieldlarini ulash ──────────────
        var weldGen       = GameObject.Find("Weld Generator");
        var weldStickGO   = GameObject.Find("WeldingPin");   // WeldBeadPainter shu yerda

        var aSO = new SerializedObject(analytics);
        aSO.FindProperty("resultsUI").objectReferenceValue = resultsUI;

        if (weldGen != null)
        {
            var wmc = weldGen.GetComponent<WeldMaskController>();
            if (wmc != null)
                aSO.FindProperty("weldController").objectReferenceValue = wmc;
        }
        if (weldStickGO != null)
        {
            var painter = weldStickGO.GetComponent<WeldBeadPainter>();
            if (painter != null)
                aSO.FindProperty("beadPainter").objectReferenceValue = painter;
        }
        aSO.ApplyModifiedProperties();

        // ── 4. TutorialManager.analytics ← analytics ──────────
        var tm = tutorialManagerGO.GetComponent<TutorialManager>();
        if (tm != null)
        {
            var tmSO = new SerializedObject(tm);
            tmSO.FindProperty("analytics").objectReferenceValue = analytics;
            tmSO.ApplyModifiedProperties();
        }

        EditorUtility.SetDirty(tutorialManagerGO);
        EditorUtility.SetDirty(analyticsUIGO);

        Debug.Log("[Wire] Hammasi ulandi: WeldingAnalytics + ResultsUI + TutorialManager.");
    }
}
