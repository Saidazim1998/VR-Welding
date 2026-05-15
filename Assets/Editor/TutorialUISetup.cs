using UnityEngine;
using UnityEngine.UIElements;
using UnityEditor;
using System.IO;

/// <summary>
/// Bir marta ishga tushiriladigan setup: World-Space Tutorial UI yaratadi.
/// Unity menu: Tools > Setup Tutorial World UI
/// </summary>
public class TutorialUISetup
{
    private const string RT_PATH       = "Assets/UI/TutorialPanelRT.renderTexture";
    private const string PS_PATH       = "Assets/UI/TutorialPanelSettings.asset";
    private const string MAT_PATH      = "Assets/UI/TutorialPanelMat.mat";
    private const string UXML_PATH     = "Assets/UI/TutorialPanel.uxml";
    private const string GO_NAME       = "Tutorial UI Panel";

    [MenuItem("Tools/Setup Tutorial World UI")]
    public static void Execute()
    {
        // ── 1. Assets/UI klasörünü yarat ──────────────────
        if (!Directory.Exists("Assets/UI"))
        {
            AssetDatabase.CreateFolder("Assets", "UI");
            AssetDatabase.Refresh();
        }

        // ── 2. RenderTexture ──────────────────────────────
        RenderTexture rt = AssetDatabase.LoadAssetAtPath<RenderTexture>(RT_PATH);
        if (rt == null)
        {
            rt = new RenderTexture(600, 360, 0, RenderTextureFormat.ARGB32);
            rt.name = "TutorialPanelRT";
            rt.antiAliasing = 2;
            rt.Create();
            AssetDatabase.CreateAsset(rt, RT_PATH);
        }

        // ── 3. PanelSettings ──────────────────────────────
        PanelSettings ps = AssetDatabase.LoadAssetAtPath<PanelSettings>(PS_PATH);
        if (ps == null)
        {
            ps = ScriptableObject.CreateInstance<PanelSettings>();
            ps.targetTexture      = rt;
            ps.scaleMode          = PanelScaleMode.ConstantPhysicalSize;
            ps.referenceDpi       = 96;
            ps.clearColor         = true;
            ps.colorClearValue    = new Color(0, 0, 0, 0);
            AssetDatabase.CreateAsset(ps, PS_PATH);
        }

        // ── 4. Material (Unlit / Transparent) ─────────────
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(MAT_PATH);
        if (mat == null)
        {
            Shader shader = Shader.Find("Unlit/Transparent");
            if (shader == null) shader = Shader.Find("UI/Unlit/Transparent");
            mat = new Material(shader);
            mat.mainTexture = rt;
            AssetDatabase.CreateAsset(mat, MAT_PATH);
        }

        // ── 5. UXML ───────────────────────────────────────
        VisualTreeAsset uxml = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>(UXML_PATH);
        if (uxml == null)
        {
            Debug.LogError("[TutorialUISetup] UXML topilmadi: " + UXML_PATH);
            return;
        }

        // ── 6. Scene GameObjects ──────────────────────────
        // Eski panel bo'lsa o'chir
        GameObject old = GameObject.Find(GO_NAME);
        if (old != null) Undo.DestroyObjectImmediate(old);

        // Root (billboard + UIDocument)
        GameObject panelGO = new GameObject(GO_NAME);
        Undo.RegisterCreatedObjectUndo(panelGO, "Create Tutorial UI Panel");

        // Tutorial Manager yoniga qo'y
        GameObject tmGO = GameObject.Find("Tutorial Manager");
        Vector3 basePos = tmGO != null ? tmGO.transform.position : new Vector3(0.7f, 0.86f, 1.2f);
        // Stolning o'ng tomoniga, ko'z hizasiga
        panelGO.transform.position = basePos + new Vector3(1.1f, 0.7f, -0.4f);
        panelGO.transform.rotation = Quaternion.Euler(0, -30, 0);

        // Quad child (mesh)
        GameObject quadGO = GameObject.CreatePrimitive(PrimitiveType.Quad);
        quadGO.name = "Panel Quad";
        quadGO.transform.SetParent(panelGO.transform);
        quadGO.transform.localPosition = Vector3.zero;
        quadGO.transform.localRotation = Quaternion.identity;
        // 600:360 = 5:3 oranı, ~0.65m keng
        quadGO.transform.localScale = new Vector3(0.65f, 0.39f, 1f);
        quadGO.GetComponent<MeshRenderer>().sharedMaterial = mat;
        Object.DestroyImmediate(quadGO.GetComponent<MeshCollider>());

        // BoxCollider for VR raycast interaction
        BoxCollider col = quadGO.AddComponent<BoxCollider>();
        col.size = new Vector3(1f, 1f, 0.01f);

        // ── 7. UIDocument ─────────────────────────────────
        UIDocument uidoc = panelGO.AddComponent<UIDocument>();
        uidoc.panelSettings   = ps;
        uidoc.visualTreeAsset = uxml;
        // sortingOrder: 10 (boshqa UI dan yuqori)
        uidoc.sortingOrder = 10;

        // ── 8. Event handling components ──────────────────
        panelGO.AddComponent<PanelEventHandler>();
        panelGO.AddComponent<PanelRaycaster>();

        // ── 9. TutorialUIController ───────────────────────
        TutorialUIController uiCtrl = panelGO.AddComponent<TutorialUIController>();

        // Wire up TutorialManager
        TutorialManager tm = Object.FindObjectOfType<TutorialManager>();
        if (tm != null)
        {
            SerializedObject so = new SerializedObject(uiCtrl);
            so.FindProperty("tutorialManager").objectReferenceValue = tm;

            // XR Camera
            Camera cam = Camera.main;
            if (cam != null)
                so.FindProperty("vrCamera").objectReferenceValue = cam.transform;

            so.ApplyModifiedProperties();
        }

        // ── 10. Save ──────────────────────────────────────
        AssetDatabase.SaveAssets();
        EditorUtility.SetDirty(panelGO);

        // TutorialManager da beadPainter va analytics ni ham ulash
        if (tm != null)
        {
            SerializedObject tmSo = new SerializedObject(tm);
            WeldBeadPainter painter = Object.FindObjectOfType<WeldBeadPainter>();
            WeldingAnalytics analytics = Object.FindObjectOfType<WeldingAnalytics>();
            if (painter  != null) tmSo.FindProperty("beadPainter").objectReferenceValue = painter;
            if (analytics != null) tmSo.FindProperty("analytics").objectReferenceValue = analytics;
            tmSo.ApplyModifiedProperties();
        }

        Debug.Log("[TutorialUISetup] ✅ Tutorial UI Panel yaratildi: " + panelGO.name);
        Selection.activeGameObject = panelGO;
    }
}
