using UnityEngine;
using UnityEditor;

public class CheckArcLight
{
    public static void Execute()
    {
        GameObject weldStick = GameObject.Find("WeldStick");
        if (weldStick == null) { Debug.LogError("WeldStick topilmadi"); return; }

        Transform topWeldPoint = weldStick.transform.Find("Visuals/Top WeldPoint");
        if (topWeldPoint == null) { Debug.LogError("Top WeldPoint topilmadi"); return; }

        Light light = topWeldPoint.GetComponent<Light>();
        if (light == null) { Debug.LogError("Light component topilmadi!"); return; }

        Debug.Log($"Light found: type={light.type}, intensity={light.intensity}, range={light.range}");
        Debug.Log($"cullingMask (int): {light.cullingMask}  (binary: {System.Convert.ToString(light.cullingMask, 2)})");

        // Layer 6 "weld" tekshiramiz
        bool includesWeldLayer = (light.cullingMask & (1 << 6)) != 0;
        Debug.Log($"Layer 6 (weld) included: {includesWeldLayer}");

        if (!includesWeldLayer)
        {
            light.cullingMask |= (1 << 6);
            EditorUtility.SetDirty(topWeldPoint.gameObject);
            Debug.Log("Layer 6 (weld) cullingMask ga qoshildi!");
        }

        // welding Steel mesh renderer tekshiramiz
        GameObject steel = GameObject.Find("welding Steel");
        if (steel != null)
        {
            MeshRenderer[] mrs = steel.GetComponentsInChildren<MeshRenderer>(true);
            foreach (var mr in mrs)
            {
                Debug.Log($"Steel mesh: {mr.name}, layer={mr.gameObject.layer}, " +
                          $"shader={mr.sharedMaterial?.shader?.name}, " +
                          $"receiveShadows={mr.receiveShadows}");
            }
        }
    }
}
