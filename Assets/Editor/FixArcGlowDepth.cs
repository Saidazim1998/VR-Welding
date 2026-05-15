using UnityEngine;
using UnityEditor;

public class FixArcGlowDepth
{
    public static void Execute()
    {
        string matPath = "Assets/Materials/ArcGlow.mat";
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
        if (mat == null) { Debug.LogError("ArcGlow.mat topilmadi!"); return; }

        // Har qanday meshdan ustida chiqsin
        mat.SetInt("_ZTest", (int)UnityEngine.Rendering.CompareFunction.Always);
        mat.SetInt("_ZWrite", 0);

        // Overlay render queue — barcha opaque/transparent dan keyin
        mat.renderQueue = 4000;

        EditorUtility.SetDirty(mat);
        AssetDatabase.SaveAssets();

        Debug.Log("ArcGlow depth fix qo'llandi: ZTest=Always, RenderQueue=4000");
    }
}
