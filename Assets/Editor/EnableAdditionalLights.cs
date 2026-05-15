using UnityEngine;
using UnityEditor;
using UnityEngine.Rendering.Universal;

public class EnableAdditionalLights
{
    public static void Execute()
    {
        var urpAssets = AssetDatabase.FindAssets("t:UniversalRenderPipelineAsset");
        foreach (var guid in urpAssets)
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            var asset = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(path);
            if (asset == null) continue;

            // SerializedObject orqali o'zgartiramiz
            var so = new SerializedObject(asset);
            var modeProp = so.FindProperty("m_AdditionalLightsRenderingMode");
            var countProp = so.FindProperty("m_AdditionalLightsPerObjectLimit");

            bool changed = false;
            if (modeProp != null && modeProp.intValue != (int)LightRenderingMode.PerPixel)
            {
                modeProp.intValue = (int)LightRenderingMode.PerPixel;
                changed = true;
                Debug.Log($"Additional Lights PerPixel yoqildi: {path}");
            }
            if (countProp != null && countProp.intValue < 4)
            {
                countProp.intValue = 4;
                changed = true;
            }
            if (changed) so.ApplyModifiedProperties();
        }
        AssetDatabase.SaveAssets();
        Debug.Log("URP Additional Lights sozlamalari yangilandi.");
    }
}
