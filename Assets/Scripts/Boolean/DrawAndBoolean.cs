using UnityEngine;
using System.Collections.Generic;
using System.Linq;
using Parabox.CSG;
using UnityEngine.InputSystem;

public class DrawAndBoolean : MonoBehaviour
{
    [Header("Sozlamalar")]
    public Camera cam;
    public LayerMask targetLayer;        // Qaysi mesh ustiga chizish
    public float minPointDistance = 0.05f; // Nuqtalar orasidagi minimum masofa
    public float extrudeDepth = 2f;       // Mesh chuqurligi
    public Material drawMaterial;         // Chizilgan shakl materiali
    
    [Header("Operatsiya")]
    public BoolOperation operation = BoolOperation.Subtract;
    public enum BoolOperation { Subtract, Union, Intersect }

    private List<Vector3> points = new List<Vector3>();
    private LineRenderer lineRenderer;
    private GameObject targetMesh;
    private Vector3 drawNormal;
    private bool isDrawing = false;

    void Start()
    {
        if (cam == null) cam = Camera.main;
        SetupLineRenderer();
    }

    void SetupLineRenderer()
    {
        GameObject lineObj = new GameObject("DrawLine");
        lineRenderer = lineObj.AddComponent<LineRenderer>();
        lineRenderer.startWidth = 0.05f;
        lineRenderer.endWidth = 0.05f;
        lineRenderer.material = new Material(Shader.Find("Sprites/Default"));
        lineRenderer.startColor = Color.red;
        lineRenderer.endColor = Color.red;
        lineRenderer.useWorldSpace = true;
    }

    void Update()
    {
        if (Mouse.current == null) return;
    
        if (Mouse.current.leftButton.wasPressedThisFrame) 
            StartDrawing();
    
        if (Mouse.current.leftButton.isPressed && isDrawing) 
            ContinueDrawing();
    
        if (Mouse.current.leftButton.wasReleasedThisFrame && isDrawing) 
            FinishDrawing();
    }

    void StartDrawing()
    {
        Ray ray = cam.ScreenPointToRay(Mouse.current.position.ReadValue());
        if (Physics.Raycast(ray, out RaycastHit hit, 100f, targetLayer))
        {
            points.Clear();
            targetMesh = hit.collider.gameObject;
            drawNormal = hit.normal;  // Sirt yo'nalishini saqlaymiz
            points.Add(hit.point + drawNormal * 0.01f); // Sirt ustida biroz
            isDrawing = true;
            lineRenderer.positionCount = 1;
            lineRenderer.SetPosition(0, points[0]);
        }
    }

    void ContinueDrawing()
    {
        Ray ray = cam.ScreenPointToRay(Mouse.current.position.ReadValue());
        if (Physics.Raycast(ray, out RaycastHit hit, 100f, targetLayer))
        {
            Vector3 newPoint = hit.point + drawNormal * 0.01f;
            
            // Faqat etarlicha uzoqdagi nuqtalarni qo'shamiz
            if (Vector3.Distance(newPoint, points[points.Count - 1]) > minPointDistance)
            {
                points.Add(newPoint);
                lineRenderer.positionCount = points.Count;
                lineRenderer.SetPosition(points.Count - 1, newPoint);
            }
        }
    }

    void FinishDrawing()
    {
        isDrawing = false;
        lineRenderer.positionCount = 0;
        
        if (points.Count < 3)
        {
            Debug.LogWarning("Kamida 3 nuqta kerak!");
            return;
        }

        // Shakldan mesh yaratish
        GameObject shapeMesh = CreateExtrudedMesh();
        if (shapeMesh == null) return;
        
        // Boolean operatsiya
        PerformBoolean(shapeMesh);
    }

    GameObject CreateExtrudedMesh()
    {
        // Nuqtalarni 2D'ga proyeksiya qilish (drawNormal bo'yicha)
        Vector3 center = Vector3.zero;
        foreach (var p in points) center += p;
        center /= points.Count;

        // 2D koordinata sistemasi yaratamiz (drawNormal'ga perpendikulyar)
        Vector3 right = Vector3.Cross(drawNormal, Vector3.up).normalized;
        if (right.magnitude < 0.01f) right = Vector3.Cross(drawNormal, Vector3.right).normalized;
        Vector3 up = Vector3.Cross(right, drawNormal).normalized;

        // 3D nuqtalarni 2D'ga aylantirish
        Vector2[] points2D = new Vector2[points.Count];
        for (int i = 0; i < points.Count; i++)
        {
            Vector3 local = points[i] - center;
            points2D[i] = new Vector2(Vector3.Dot(local, right), Vector3.Dot(local, up));
        }

        // Triangulyatsiya qilish
        int[] triangles = Triangulate(points2D);
        if (triangles == null || triangles.Length == 0)
        {
            Debug.LogError("Triangulyatsiya muvaffaqiyatsiz!");
            return null;
        }

        // Extruded mesh yaratish
        Mesh mesh = BuildExtrudedMesh(points2D, triangles, right, up, drawNormal);
        
        GameObject shape = new GameObject("DrawnShape");
        shape.transform.position = center - drawNormal * (extrudeDepth * 0.5f);
        
        var mf = shape.AddComponent<MeshFilter>();
        var mr = shape.AddComponent<MeshRenderer>();
        mf.sharedMesh = mesh;
        mr.material = drawMaterial != null ? drawMaterial : new Material(Shader.Find("Standard"));
        
        return shape;
    }

    Mesh BuildExtrudedMesh(Vector2[] shape, int[] capTriangles, Vector3 right, Vector3 up, Vector3 normal)
    {
        int n = shape.Length;
        List<Vector3> vertices = new List<Vector3>();
        List<int> triangles = new List<int>();

        // Front cap (oldingi yuza) - extrude yo'nalishi bo'ylab
        for (int i = 0; i < n; i++)
        {
            Vector3 v = right * shape[i].x + up * shape[i].y + normal * extrudeDepth;
            vertices.Add(v);
        }
        // Back cap (orqa yuza)
        for (int i = 0; i < n; i++)
        {
            Vector3 v = right * shape[i].x + up * shape[i].y;
            vertices.Add(v);
        }

        // Front yuza uchburchaklari
        for (int i = 0; i < capTriangles.Length; i += 3)
        {
            triangles.Add(capTriangles[i]);
            triangles.Add(capTriangles[i + 1]);
            triangles.Add(capTriangles[i + 2]);
        }
        // Back yuza uchburchaklari (teskari yo'nalishda)
        for (int i = 0; i < capTriangles.Length; i += 3)
        {
            triangles.Add(capTriangles[i + 2] + n);
            triangles.Add(capTriangles[i + 1] + n);
            triangles.Add(capTriangles[i] + n);
        }
        // Yon devorlar
        for (int i = 0; i < n; i++)
        {
            int next = (i + 1) % n;
            triangles.Add(i);
            triangles.Add(next);
            triangles.Add(i + n);
            
            triangles.Add(next);
            triangles.Add(next + n);
            triangles.Add(i + n);
        }

        Mesh mesh = new Mesh();
        mesh.vertices = vertices.ToArray();
        mesh.triangles = triangles.ToArray();
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return mesh;
    }

    void PerformBoolean(GameObject shapeMesh)
    {
        // Collider qo'shish kerak CSG uchun
        if (shapeMesh.GetComponent<MeshCollider>() == null)
            shapeMesh.AddComponent<MeshCollider>();

        Model result = null;
        switch (operation)
        {
            case BoolOperation.Subtract: result = CSG.Subtract(targetMesh, shapeMesh); break;
            case BoolOperation.Union:    result = CSG.Union(targetMesh, shapeMesh); break;
            case BoolOperation.Intersect: result = CSG.Intersect(targetMesh, shapeMesh); break;
        }

        if (result == null) return;

        // Yangi obyekt yaratish
        GameObject newObj = new GameObject(targetMesh.name + "_modified");
        
        
        var mf = newObj.AddComponent<MeshFilter>();
        var mr = newObj.AddComponent<MeshRenderer>();
        var mc = newObj.AddComponent<MeshCollider>();
        
        mf.sharedMesh = result.mesh;
        mr.sharedMaterials = result.materials.ToArray();
        
        // Layer'ni saqlash - keyin yana chizish uchun
        newObj.layer = targetMesh.layer;
        
        // Pivot'ni markazga ko'chirish
        CenterPivot(newObj);
        
        mc.sharedMesh = newObj.GetComponent<MeshFilter>().sharedMesh;
        newObj.transform.position = targetMesh.transform.position;
        newObj.transform.rotation = targetMesh.transform.rotation;
        newObj.transform.localScale = targetMesh.transform.localScale;
        // Eskilarini o'chirish
        Destroy(targetMesh);
        Destroy(shapeMesh);
    }

    void CenterPivot(GameObject obj)
    {
        Mesh mesh = obj.GetComponent<MeshFilter>().sharedMesh;
        Vector3 center = mesh.bounds.center;
        
        Vector3[] vertices = mesh.vertices;
        for (int i = 0; i < vertices.Length; i++)
            vertices[i] -= center;
        
        mesh.vertices = vertices;
        mesh.RecalculateBounds();
        
        obj.transform.position += obj.transform.TransformVector(center);
    }

    // Oddiy ear-clipping triangulyatsiya algoritmi
    int[] Triangulate(Vector2[] points)
    {
        List<int> indices = new List<int>();
        int n = points.Length;
        if (n < 3) return null;

        List<int> V = new List<int>();
        if (Area(points) > 0)
            for (int i = 0; i < n; i++) V.Add(i);
        else
            for (int i = 0; i < n; i++) V.Add((n - 1) - i);

        int nv = n;
        int count = 2 * nv;
        for (int m = 0, v = nv - 1; nv > 2;)
        {
            if ((count--) <= 0) return indices.ToArray();

            int u = v; if (nv <= u) u = 0;
            v = u + 1; if (nv <= v) v = 0;
            int w = v + 1; if (nv <= w) w = 0;

            if (Snip(points, u, v, w, nv, V))
            {
                indices.Add(V[u]);
                indices.Add(V[v]);
                indices.Add(V[w]);
                m++;
                V.RemoveAt(v);
                nv--;
                count = 2 * nv;
            }
        }
        indices.Reverse();
        return indices.ToArray();
    }

    float Area(Vector2[] points)
    {
        float a = 0;
        for (int p = points.Length - 1, q = 0; q < points.Length; p = q++)
            a += points[p].x * points[q].y - points[q].x * points[p].y;
        return a * 0.5f;
    }

    bool Snip(Vector2[] points, int u, int v, int w, int n, List<int> V)
    {
        Vector2 A = points[V[u]], B = points[V[v]], C = points[V[w]];
        if (Mathf.Epsilon > (((B.x - A.x) * (C.y - A.y)) - ((B.y - A.y) * (C.x - A.x))))
            return false;
        for (int p = 0; p < n; p++)
        {
            if (p == u || p == v || p == w) continue;
            if (InsideTriangle(A, B, C, points[V[p]])) return false;
        }
        return true;
    }

    bool InsideTriangle(Vector2 A, Vector2 B, Vector2 C, Vector2 P)
    {
        float ax = C.x - B.x, ay = C.y - B.y;
        float bx = A.x - C.x, by = A.y - C.y;
        float cx = B.x - A.x, cy = B.y - A.y;
        float apx = P.x - A.x, apy = P.y - A.y;
        float bpx = P.x - B.x, bpy = P.y - B.y;
        float cpx = P.x - C.x, cpy = P.y - C.y;
        float aCROSSbp = ax * bpy - ay * bpx;
        float cCROSSap = cx * apy - cy * apx;
        float bCROSScp = bx * cpy - by * cpx;
        return ((aCROSSbp >= 0) && (bCROSScp >= 0) && (cCROSSap >= 0));
    }
}