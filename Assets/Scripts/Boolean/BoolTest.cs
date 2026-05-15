using UnityEngine;
using Parabox.CSG; // namespace shu

public class BoolTest : MonoBehaviour
{
    public GameObject objA;
    public GameObject objB;

    void Start()
    {
        Model result = CSG.Subtract(objA, objB);
        
        var composite = new GameObject();
        composite.AddComponent<MeshFilter>().sharedMesh = result.mesh;
        composite.AddComponent<MeshRenderer>().sharedMaterials = result.materials.ToArray();
        objA.GetComponent<MeshFilter>().sharedMesh = result.mesh;
        objB.GetComponent<MeshRenderer>().sharedMaterials =  result.materials.ToArray();
    }
}