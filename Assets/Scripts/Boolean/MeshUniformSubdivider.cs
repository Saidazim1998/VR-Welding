using UnityEngine;
using System.Collections.Generic;

[RequireComponent(typeof(MeshFilter))]
public class MeshUniformSubdivider : MonoBehaviour
{
    [Header("Subdivision sozlamalari")]
    [Tooltip("Maksimum uchburchak yuzasi. Kichik = ko'p polygon, sifatli")]
    public float maxTriangleArea = 0.1f;
    
    [Tooltip("Maksimum subdivision urinishlari (iteratsiya)")]
    [Range(1, 10)]
    public int maxIterations = 5;
    
    [Header("Boshqarish")]
    [Tooltip("Start paytida avtomatik subdivide qilsinmi")]
    public bool subdivideOnStart = true;
    
    [Tooltip("Asl mesh'ni saqlasinmi (Reset qilish uchun)")]
    public bool backupOriginal = true;

    [Header("Vizual debug")]
    [Tooltip("Scene view'da uchburchaklarning chegaralarini ko'rsatish")]
    public bool showWireframe = true;
    public Color wireColor = Color.green;
    
    [Header("Natija ma'lumotlari (read-only)")]
    [SerializeField] private int originalTriangleCount;
    [SerializeField] private int currentTriangleCount;
    [SerializeField] private int originalVertexCount;
    [SerializeField] private int currentVertexCount;
    [SerializeField] private float totalSurfaceArea;
    [SerializeField] private float averageTriangleArea;

    private Mesh originalMesh;
    private MeshFilter mf;
    private MeshCollider mc;

    void Start()
    {
        mf = GetComponent<MeshFilter>();
        mc = GetComponent<MeshCollider>();
        
        if (backupOriginal && mf.sharedMesh != null)
        {
            // Asl mesh'ni saqlab qolamiz (Reset uchun)
            originalMesh = Instantiate(mf.sharedMesh);
            originalTriangleCount = originalMesh.triangles.Length / 3;
            originalVertexCount = originalMesh.vertexCount;
        }
        
        if (subdivideOnStart)
            Subdivide();
    }

    [ContextMenu("Subdivide Now")]
    public void Subdivide()
    {
        if (mf == null) mf = GetComponent<MeshFilter>();
        if (mf.sharedMesh == null)
        {
            Debug.LogError("Mesh topilmadi!");
            return;
        }

        Mesh sourceMesh = mf.sharedMesh;
        
        Debug.Log($"=== Subdivision boshlandi ===");
        Debug.Log($"Asl mesh: {sourceMesh.triangles.Length / 3} uchburchak, {sourceMesh.vertexCount} vertex");
        
        Mesh subdivided = SubdivideMesh(sourceMesh, maxTriangleArea, maxIterations);
        
        // Yangi mesh'ni qo'llash
        mf.sharedMesh = subdivided;
        
        // Collider ham yangilash
        if (mc != null)
        {
            mc.sharedMesh = null;
            mc.sharedMesh = subdivided;
        }
        
        // Statistikani hisoblash
        UpdateStatistics(subdivided);
        
        Debug.Log($"Yangi mesh: {currentTriangleCount} uchburchak, {currentVertexCount} vertex");
        Debug.Log($"Umumiy yuza: {totalSurfaceArea:F4}, o'rtacha uchburchak yuzasi: {averageTriangleArea:F6}");
        Debug.Log($"=== Subdivision tugadi ===");
    }

    [ContextMenu("Reset to Original")]
    public void ResetToOriginal()
    {
        if (originalMesh == null)
        {
            Debug.LogWarning("Asl mesh saqlanmagan!");
            return;
        }
        
        mf.sharedMesh = Instantiate(originalMesh);
        if (mc != null)
        {
            mc.sharedMesh = null;
            mc.sharedMesh = mf.sharedMesh;
        }
        
        UpdateStatistics(mf.sharedMesh);
        Debug.Log("Asl meshga qaytarildi");
    }

    void UpdateStatistics(Mesh mesh)
    {
        currentTriangleCount = mesh.triangles.Length / 3;
        currentVertexCount = mesh.vertexCount;
        
        Vector3[] verts = mesh.vertices;
        int[] tris = mesh.triangles;
        
        totalSurfaceArea = 0;
        for (int t = 0; t < tris.Length; t += 3)
        {
            Vector3 a = verts[tris[t]];
            Vector3 b = verts[tris[t + 1]];
            Vector3 c = verts[tris[t + 2]];
            totalSurfaceArea += Vector3.Cross(b - a, c - a).magnitude * 0.5f;
        }
        
        averageTriangleArea = totalSurfaceArea / currentTriangleCount;
    }

    // ============================================
    // SUBDIVISION ALGORITMI
    // ============================================
    Mesh SubdivideMesh(Mesh sourceMesh, float maxArea, int maxIters)
    {
        Vector3[] vertices = sourceMesh.vertices;
        int[] triangles = sourceMesh.triangles;
        Vector3[] normals = sourceMesh.normals;
        Vector2[] uvs = sourceMesh.uv;
        
        List<Vector3> verts = new List<Vector3>(vertices);
        List<Vector3> norms = new List<Vector3>(normals != null ? normals : new Vector3[0]);
        List<Vector2> uvList = new List<Vector2>(uvs != null ? uvs : new Vector2[0]);
        List<int> tris = new List<int>(triangles);
        
        bool hasNormals = normals != null && normals.Length == vertices.Length;
        bool hasUVs = uvs != null && uvs.Length == vertices.Length;
        
        // Edge midpoint cache - bir xil edge'ni 2 marta hisoblamaslik uchun
        // Bu vertex'lar sonini kamaytiradi va mesh tutash bo'lib qoladi
        Dictionary<long, int> midpointCache = new Dictionary<long, int>();
        
        for (int iter = 0; iter < maxIters; iter++)
        {
            bool anySubdivided = false;
            List<int> newTris = new List<int>();
            midpointCache.Clear();
            
            for (int t = 0; t < tris.Count; t += 3)
            {
                int i0 = tris[t];
                int i1 = tris[t + 1];
                int i2 = tris[t + 2];
                
                Vector3 a = verts[i0];
                Vector3 b = verts[i1];
                Vector3 c = verts[i2];
                
                float area = Vector3.Cross(b - a, c - a).magnitude * 0.5f;
                
                if (area <= maxArea)
                {
                    newTris.Add(i0);
                    newTris.Add(i1);
                    newTris.Add(i2);
                    continue;
                }
                
                // Midpoint subdivision (1 uchburchak -> 4 uchburchak)
                //       a (i0)
                //       /\
                //      /  \
                //   m01----m02
                //    /\    /\
                //   /  \  /  \
                //  b----m12---c
                //  (i1)        (i2)
                
                int im01 = GetMidpointIndex(i0, i1, verts, norms, uvList, hasNormals, hasUVs, midpointCache);
                int im12 = GetMidpointIndex(i1, i2, verts, norms, uvList, hasNormals, hasUVs, midpointCache);
                int im02 = GetMidpointIndex(i0, i2, verts, norms, uvList, hasNormals, hasUVs, midpointCache);
                
                // 4 ta yangi uchburchak
                newTris.AddRange(new int[] { i0, im01, im02 });
                newTris.AddRange(new int[] { im01, i1, im12 });
                newTris.AddRange(new int[] { im02, im12, i2 });
                newTris.AddRange(new int[] { im01, im12, im02 });
                
                anySubdivided = true;
            }
            
            tris = newTris;
            Debug.Log($"Iteratsiya {iter + 1}: {tris.Count / 3} uchburchak");
            
            if (!anySubdivided) 
            {
                Debug.Log($"Hammasi maxArea dan kichik bo'ldi, iteratsiya tugatildi");
                break;
            }
        }
        
        Mesh result = new Mesh();
        result.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
        result.vertices = verts.ToArray();
        result.triangles = tris.ToArray();
        if (hasNormals && norms.Count == verts.Count) 
            result.normals = norms.ToArray();
        else 
            result.RecalculateNormals();
        if (hasUVs && uvList.Count == verts.Count) 
            result.uv = uvList.ToArray();
        result.RecalculateBounds();
        
        return result;
    }

    // Edge'ning o'rta nuqtasini olish (cache bilan)
    int GetMidpointIndex(int i0, int i1, List<Vector3> verts, List<Vector3> norms, 
                         List<Vector2> uvs, bool hasNormals, bool hasUVs,
                         Dictionary<long, int> cache)
    {
        // Edge'ni unique key bilan kodlash (kichik va katta index)
        int min = Mathf.Min(i0, i1);
        int max = Mathf.Max(i0, i1);
        long key = ((long)min << 32) | (long)max;
        
        if (cache.TryGetValue(key, out int existing))
            return existing;
        
        Vector3 midpoint = (verts[i0] + verts[i1]) * 0.5f;
        int newIdx = verts.Count;
        verts.Add(midpoint);
        
        if (hasNormals && norms.Count > Mathf.Max(i0, i1))
            norms.Add(((norms[i0] + norms[i1]) * 0.5f).normalized);
        
        if (hasUVs && uvs.Count > Mathf.Max(i0, i1))
            uvs.Add((uvs[i0] + uvs[i1]) * 0.5f);
        
        cache[key] = newIdx;
        return newIdx;
    }

    // ============================================
    // VIZUAL DEBUG
    // ============================================
    void OnDrawGizmos()
    {
        if (!showWireframe) return;
        if (mf == null) mf = GetComponent<MeshFilter>();
        if (mf == null || mf.sharedMesh == null) return;
        
        Mesh mesh = mf.sharedMesh;
        Vector3[] verts = mesh.vertices;
        int[] tris = mesh.triangles;
        
        Gizmos.color = wireColor;
        Transform tr = transform;
        
        for (int t = 0; t < tris.Length; t += 3)
        {
            Vector3 a = tr.TransformPoint(verts[tris[t]]);
            Vector3 b = tr.TransformPoint(verts[tris[t + 1]]);
            Vector3 c = tr.TransformPoint(verts[tris[t + 2]]);
            
            Gizmos.DrawLine(a, b);
            Gizmos.DrawLine(b, c);
            Gizmos.DrawLine(c, a);
        }
    }
}