using UnityEngine;
using UnityEditor;

public class SetupArcGlow
{
    public static void Execute()
    {
        // Top WeldPoint ni topamiz
        GameObject weldStick = GameObject.Find("WeldStick");
        if (weldStick == null) { Debug.LogError("WeldStick topilmadi!"); return; }

        Transform topWeldPoint = weldStick.transform.Find("Visuals/Top WeldPoint");
        if (topWeldPoint == null) { Debug.LogError("Top WeldPoint topilmadi!"); return; }

        // Eski ArcGlow bo'lsa o'chiramiz
        Transform existing = topWeldPoint.Find("ArcGlow");
        if (existing != null) GameObject.DestroyImmediate(existing.gameObject);

        // ArcGlow GameObject yaratamiz
        GameObject arcGlow = GameObject.CreatePrimitive(PrimitiveType.Quad);
        arcGlow.name = "ArcGlow";
        arcGlow.transform.SetParent(topWeldPoint, false);
        arcGlow.transform.localPosition = Vector3.zero;
        arcGlow.transform.localScale = new Vector3(0.06f, 0.06f, 0.06f);

        // Collider kerak emas
        GameObject.DestroyImmediate(arcGlow.GetComponent<MeshCollider>());

        // Billboard script qo'shamiz
        arcGlow.AddComponent<ArcGlowBillboard>();

        // Additive material yaratamiz
        string matPath = "Assets/Materials/ArcGlow.mat";
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
        if (mat == null)
        {
            // Particles/Additive shader — Unity da har doim mavjud
            Shader additive = Shader.Find("Particles/Additive");
            if (additive == null) additive = Shader.Find("Legacy Shaders/Particles/Additive");
            if (additive == null) additive = Shader.Find("Unlit/Color");

            mat = new Material(additive);
            mat.name = "ArcGlow";

            // Ko'zni qamashtiradigan oq-moviy svarka rangi
            mat.color = new Color(0.9f, 0.95f, 1f, 1f);

            System.IO.Directory.CreateDirectory("Assets/Materials");
            AssetDatabase.CreateAsset(mat, matPath);
            AssetDatabase.SaveAssets();
        }

        arcGlow.GetComponent<MeshRenderer>().material = mat;
        arcGlow.SetActive(false); // Boshida o'chiq — WeldingArcController yoqadi

        EditorUtility.SetDirty(topWeldPoint.gameObject);
        Debug.Log("ArcGlow muvaffaqiyatli yaratildi: WeldStick/Visuals/Top WeldPoint/ArcGlow");
    }
}
