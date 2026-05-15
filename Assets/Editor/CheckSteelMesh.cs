using UnityEngine;
using UnityEditor;

public class CheckSteelMesh
{
    public static void Execute()
    {
        GameObject steel = GameObject.Find("welding Steel");
        if (steel == null) { Debug.LogError("welding Steel topilmadi"); return; }

        MeshRenderer[] mrs = steel.GetComponentsInChildren<MeshRenderer>(true);
        SkinnedMeshRenderer[] smrs = steel.GetComponentsInChildren<SkinnedMeshRenderer>(true);

        foreach (var mr in mrs)
            Debug.Log($"MeshRenderer: {mr.name} | renderingLayerMask={mr.renderingLayerMask}");
        foreach (var smr in smrs)
            Debug.Log($"SkinnedMeshRenderer: {smr.name} | renderingLayerMask={smr.renderingLayerMask}");
    }
}
