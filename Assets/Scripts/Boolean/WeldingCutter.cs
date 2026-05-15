using UnityEngine;
using System.Collections.Generic;
using System.Linq;
using Parabox.CSG;
using UnityEngine.InputSystem;

public class WeldingCutter : MonoBehaviour
{
    [Header("Sozlamalar")]
    public Camera cam;
    public LayerMask targetLayer;
    public float minPointDistance = 0.05f;
    public float extrudeDepth = 2f;
    public Material drawMaterial;
    
    [Header("Yopiq shakl aniqlash")]
    [Tooltip("Boshi va oxiri shu masofada bo'lsa, yopiq deb hisoblanadi")]
    public float closedShapeThreshold = 0.3f;
    
    [Header("Welding/Kesma sozlamalari")]
    public float cutWidth = 0.1f;
    public float cutDepth = 5f;
    public float edgeDetectionDistance = 0.15f;
    [Tooltip("FullCut paytida chiziq uchlarini qancha uzaytirish")]
    public float cutExtension = 1f;  // YANGI parametr
    
    [Header("Bo'laklarga fizika")]
    public bool addRigidbodyToPieces = true;

    private List<Vector3> points = new List<Vector3>();
    private LineRenderer lineRenderer;
    private GameObject targetMesh;
    private Vector3 drawNormal;
    private bool isDrawing = false;

    enum DrawMode { ClosedShape, FullCut, PartialGroove }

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
    
        if (Mouse.current.leftButton.wasPressedThisFrame) StartDrawing();
        if (Mouse.current.leftButton.isPressed && isDrawing) ContinueDrawing();
        if (Mouse.current.leftButton.wasReleasedThisFrame && isDrawing) FinishDrawing();
    }

    void StartDrawing()
    {
        Ray ray = cam.ScreenPointToRay(Mouse.current.position.ReadValue());
        if (Physics.Raycast(ray, out RaycastHit hit, 100f, targetLayer))
        {
            points.Clear();
            targetMesh = hit.collider.gameObject;
            drawNormal = hit.normal;
            points.Add(hit.point + drawNormal * 0.01f);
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
        
        if (points.Count < 2)
        {
            Debug.LogWarning("Kamida 2 nuqta kerak!");
            return;
        }

        // HOLATNI ANIQLASH
        DrawMode mode = DetectDrawMode();
        Debug.Log($"Aniqlangan holat: {mode}");

        switch (mode)
        {
            case DrawMode.ClosedShape:
                HandleClosedShape();
                break;
            case DrawMode.FullCut:
                HandleFullCut();
                break;
            case DrawMode.PartialGroove:
                HandlePartialGroove();
                break;
        }
    }

    // ============================================
    // HOLAT ANIQLASH
    // ============================================
    DrawMode DetectDrawMode()
    {
        if (points.Count < 3)
            return DrawMode.PartialGroove; // 2 nuqta - faqat yoriq

        // Yopiq shaklmi? (boshi va oxiri yaqinmi)
        float startEndDist = Vector3.Distance(points[0], points[points.Count - 1]);
        bool isClosed = startEndDist < closedShapeThreshold && points.Count >= 4;
        
        if (isClosed)
            return DrawMode.ClosedShape;

        // Yopiq emas - chiziqning ikkala uchi ham mesh chetida bo'lsa, to'liq kesma
        bool startNearEdge = IsPointNearMeshEdge(points[0]);
        bool endNearEdge = IsPointNearMeshEdge(points[points.Count - 1]);
        
        if (startNearEdge && endNearEdge)
            return DrawMode.FullCut;
        
        return DrawMode.PartialGroove;
    }

    // Nuqta mesh chetiga yaqinmi? Atrofga raycast yuboramiz
    bool IsPointNearMeshEdge(Vector3 point)
    {
        // Nuqtadan turli yo'nalishlarda raycast (sirt tekisligi bo'ylab)
        Vector3 tangent;
        if (points.Count >= 2)
        {
            int idx = (point == points[0]) ? 0 : points.Count - 1;
            if (idx == 0) tangent = (points[1] - points[0]).normalized;
            else tangent = (points[idx] - points[idx - 1]).normalized;
        }
        else
        {
            tangent = Vector3.right;
        }
        
        Vector3 perpendicular = Vector3.Cross(drawNormal, tangent).normalized;
        
        // 4 ta yo'nalishda tekshirish: ±tangent va ±perpendicular
        Vector3[] directions = {
            tangent, -tangent, perpendicular, -perpendicular
        };

        foreach (Vector3 dir in directions)
        {
            // Nuqtadan biroz yuqoriroqdan pastga raycast (sirt ustida tekshirish)
            Vector3 rayStart = point + drawNormal * 0.05f + dir * edgeDetectionDistance;
            Ray ray = new Ray(rayStart, -drawNormal);
            
            if (!Physics.Raycast(ray, out RaycastHit hit, 0.2f, targetLayer))
            {
                // Bu yo'nalishda mesh yo'q -> nuqta shu yo'nalishda chetga yaqin
                return true;
            }
            
            // Yoki boshqa obyektga tushgan bo'lishi mumkin (target emas)
            if (hit.collider.gameObject != targetMesh)
                return true;
        }
        
        return false;
    }

    // ============================================
    // 1-HOLAT: YOPIQ SHAKL (oldingi mantiq)
    // ============================================
    void HandleClosedShape()
    {
        GameObject shapeMesh = CreateExtrudedMesh();
        if (shapeMesh == null) return;
        PerformBoolean(shapeMesh);
    }

    // ============================================
    // 2-HOLAT: TO'LIQ KESMA - mesh ikkiga bo'linadi
    // ============================================
    void HandleFullCut()
    {
        // Chiziq uchlarini uzaytiramiz - to'liq kesma uchun
        ExtendLineEndpoints(cutExtension);
    
        GameObject blade = CreateBladeMesh();
        if (blade == null) return;

        if (blade.GetComponent<MeshCollider>() == null)
            blade.AddComponent<MeshCollider>();

        Model result = CSG.Subtract(targetMesh, blade);
        if (result == null) { Destroy(blade); return; }

        List<Mesh> islands = SeparateMeshIslands(result.mesh);
        Material[] mats = result.materials.ToArray();

        Debug.Log($"Topilgan island'lar soni: {islands.Count}");

        if (islands.Count > 1)
        {
            foreach (var island in islands)
                CreatePieceFromMesh(island, mats, isPiece: true);
        }
        else
        {
            CreatePieceFromMesh(result.mesh, mats, isPiece: false);
        }

        Destroy(targetMesh);
        Destroy(blade);
    }
    
    // Chiziqning ikkala uchini tashqariga uzaytirish
    void ExtendLineEndpoints(float extensionDistance)
    {
        if (points.Count < 2) return;
    
        // Boshlanish nuqtasini orqaga uzaytirish
        Vector3 startDir = (points[0] - points[1]).normalized;
        Vector3 newStart = points[0] + startDir * extensionDistance;
        points.Insert(0, newStart);
    
        // Tugash nuqtasini oldinga uzaytirish
        int lastIdx = points.Count - 1;
        Vector3 endDir = (points[lastIdx] - points[lastIdx - 1]).normalized;
        Vector3 newEnd = points[lastIdx] + endDir * extensionDistance;
        points.Add(newEnd);
    }

    // ============================================
    // 3-HOLAT: QISMAN YORIQ - faqat kesma, bo'linish yo'q
    // ============================================
    void HandlePartialGroove()
    {
        GameObject blade = CreateBladeMesh();
        if (blade == null) return;

        if (blade.GetComponent<MeshCollider>() == null)
            blade.AddComponent<MeshCollider>();

        Model result = CSG.Subtract(targetMesh, blade);
        if (result == null) { Destroy(blade); return; }

        // Faqat bitta natija, bo'linish kerak emas
        CreatePieceFromMesh(result.mesh, result.materials.ToArray(), isPiece: false);
        
        Destroy(targetMesh);
        Destroy(blade);
    }
    

    // ============================================
    // BLADE MESH YARATISH (chiziq bo'ylab tor quti)
    // ============================================
   GameObject CreateBladeMesh()
{
    if (points.Count < 2) return null;

    List<Vector3> vertices = new List<Vector3>();
    List<int> triangles = new List<int>();

    float halfWidth = cutWidth * 0.5f;
    float halfDepth = cutDepth * 0.5f;

    Vector3[] perpendiculars = CalculatePerpendiculars();

    // Har nuqta uchun 4 ta vertex
    // 0: TR (top-right)  - +perp, +normal
    // 1: TL (top-left)   - -perp, +normal
    // 2: BL (bottom-left) - -perp, -normal
    // 3: BR (bottom-right) - +perp, -normal
    for (int i = 0; i < points.Count; i++)
    {
        Vector3 perp = perpendiculars[i];
        Vector3 p = points[i];
        
        vertices.Add(p + perp * halfWidth + drawNormal * halfDepth);  // 0: TR
        vertices.Add(p - perp * halfWidth + drawNormal * halfDepth);  // 1: TL
        vertices.Add(p - perp * halfWidth - drawNormal * halfDepth);  // 2: BL
        vertices.Add(p + perp * halfWidth - drawNormal * halfDepth);  // 3: BR
    }

    // Yon devorlar - normal'lar TASHQARIGA qaragan bo'lishi kerak
    // Winding order: clockwise tashqaridan ko'rganda
    for (int i = 0; i < points.Count - 1; i++)
    {
        int b = i * 4;
        int n = (i + 1) * 4;

        // Top yuza (normal +drawNormal yo'nalishida)
        triangles.AddRange(new int[] { b + 0, b + 1, n + 1 });
        triangles.AddRange(new int[] { b + 0, n + 1, n + 0 });
        
        // Bottom yuza (normal -drawNormal yo'nalishida)
        triangles.AddRange(new int[] { b + 2, b + 3, n + 3 });
        triangles.AddRange(new int[] { b + 2, n + 3, n + 2 });
        
        // Right yuza (normal +perp yo'nalishida)
        triangles.AddRange(new int[] { b + 0, n + 0, n + 3 });
        triangles.AddRange(new int[] { b + 0, n + 3, b + 3 });
        
        // Left yuza (normal -perp yo'nalishida)
        triangles.AddRange(new int[] { b + 1, b + 2, n + 2 });
        triangles.AddRange(new int[] { b + 1, n + 2, n + 1 });
    }

    // Boshlanish cap (normal -tangent yo'nalishida, ya'ni orqaga)
    triangles.AddRange(new int[] { 0, 2, 1 });
    triangles.AddRange(new int[] { 0, 3, 2 });
    
    // Tugash cap (normal +tangent yo'nalishida, ya'ni oldinga)
    int last = (points.Count - 1) * 4;
    triangles.AddRange(new int[] { last + 0, last + 1, last + 2 });
    triangles.AddRange(new int[] { last + 0, last + 2, last + 3 });

    Mesh mesh = new Mesh();
    mesh.vertices = vertices.ToArray();
    mesh.triangles = triangles.ToArray();
    mesh.RecalculateNormals();
    mesh.RecalculateBounds();

    GameObject blade = new GameObject("Blade");
    var mf = blade.AddComponent<MeshFilter>();
    var mr = blade.AddComponent<MeshRenderer>();
    mf.sharedMesh = mesh;
    mr.material = drawMaterial != null ? drawMaterial : new Material(Shader.Find("Standard"));
    
    return blade;
}

    Vector3[] CalculatePerpendiculars()
    {
        Vector3[] perps = new Vector3[points.Count];
        for (int i = 0; i < points.Count; i++)
        {
            Vector3 tangent;
            if (i == 0)
                tangent = (points[1] - points[0]).normalized;
            else if (i == points.Count - 1)
                tangent = (points[i] - points[i - 1]).normalized;
            else
                tangent = ((points[i + 1] - points[i]).normalized + 
                          (points[i] - points[i - 1]).normalized).normalized;
            
            perps[i] = Vector3.Cross(drawNormal, tangent).normalized;
        }
        return perps;
    }

    // ============================================
    // YOPIQ SHAKL UCHUN EXTRUDED MESH (eski mantiq)
    // ============================================
    GameObject CreateExtrudedMesh()
    {
        Vector3 center = Vector3.zero;
        foreach (var p in points) center += p;
        center /= points.Count;

        Vector3 right = Vector3.Cross(drawNormal, Vector3.up).normalized;
        if (right.magnitude < 0.01f) right = Vector3.Cross(drawNormal, Vector3.right).normalized;
        Vector3 up = Vector3.Cross(right, drawNormal).normalized;

        Vector2[] points2D = new Vector2[points.Count];
        for (int i = 0; i < points.Count; i++)
        {
            Vector3 local = points[i] - center;
            points2D[i] = new Vector2(Vector3.Dot(local, right), Vector3.Dot(local, up));
        }

        int[] triangles = Triangulate(points2D);
        if (triangles == null || triangles.Length == 0)
        {
            Debug.LogError("Triangulyatsiya muvaffaqiyatsiz!");
            return null;
        }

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

        for (int i = 0; i < n; i++)
            vertices.Add(right * shape[i].x + up * shape[i].y + normal * extrudeDepth);
        for (int i = 0; i < n; i++)
            vertices.Add(right * shape[i].x + up * shape[i].y);

        for (int i = 0; i < capTriangles.Length; i += 3)
        {
            triangles.Add(capTriangles[i]);
            triangles.Add(capTriangles[i + 1]);
            triangles.Add(capTriangles[i + 2]);
        }
        for (int i = 0; i < capTriangles.Length; i += 3)
        {
            triangles.Add(capTriangles[i + 2] + n);
            triangles.Add(capTriangles[i + 1] + n);
            triangles.Add(capTriangles[i] + n);
        }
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
        if (shapeMesh.GetComponent<MeshCollider>() == null)
            shapeMesh.AddComponent<MeshCollider>();

        Model result = CSG.Subtract(targetMesh, shapeMesh);

        if (result == null) return;

        CreatePieceFromMesh(result.mesh, result.materials.ToArray(), isPiece: false);
        Destroy(targetMesh);
        Destroy(shapeMesh);
    }

    // ============================================
    // YANGI OBYEKT YARATISH (umumiy yordamchi)
    // ============================================
    void CreatePieceFromMesh(Mesh mesh, Material[] materials, bool isPiece)
    {
        GameObject obj = new GameObject(targetMesh.name + (isPiece ? "_piece" : "_modified"));
        
        var mf = obj.AddComponent<MeshFilter>();
        var mr = obj.AddComponent<MeshRenderer>();
        var mc = obj.AddComponent<MeshCollider>();
        
        mf.sharedMesh = mesh;
        mr.sharedMaterials = materials;
        obj.layer = targetMesh.layer;
        
        CenterPivot(obj);
        mc.sharedMesh = obj.GetComponent<MeshFilter>().sharedMesh;
        
        obj.transform.position = targetMesh.transform.position;
        obj.transform.rotation = targetMesh.transform.rotation;
        obj.transform.localScale = targetMesh.transform.localScale;

        // Bo'laklarga Rigidbody
        if (isPiece && addRigidbodyToPieces)
        {
            mc.convex = true;
            var rb = obj.AddComponent<Rigidbody>();
            rb.mass = 1f;
        }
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
        
        obj.transform.position = obj.transform.TransformVector(center);
    }

    // ============================================
    // MESH ISLAND DETECTION (bo'laklarni topish)
    // ============================================
    List<Mesh> SeparateMeshIslands(Mesh sourceMesh)
    {
        Vector3[] vertices = sourceMesh.vertices;
        int[] triangles = sourceMesh.triangles;
        Vector3[] normals = sourceMesh.normals;
        Vector2[] uvs = sourceMesh.uv;
        
        int triangleCount = triangles.Length / 3;
        int[] triangleIsland = new int[triangleCount];
        for (int i = 0; i < triangleCount; i++) triangleIsland[i] = -1;
        
        // Vertex pozitsiyalarini round qilib guruhlash
        const float threshold = 0.0001f;
        Dictionary<Vector3, int> posToGroup = new Dictionary<Vector3, int>();
        int[] vertexGroup = new int[vertices.Length];
        int nextGroup = 0;
        
        for (int i = 0; i < vertices.Length; i++)
        {
            Vector3 rounded = new Vector3(
                Mathf.Round(vertices[i].x / threshold) * threshold,
                Mathf.Round(vertices[i].y / threshold) * threshold,
                Mathf.Round(vertices[i].z / threshold) * threshold
            );
            if (!posToGroup.ContainsKey(rounded))
                posToGroup[rounded] = nextGroup++;
            vertexGroup[i] = posToGroup[rounded];
        }
        
        // Guruh -> uchburchaklar mapping
        Dictionary<int, List<int>> groupToTris = new Dictionary<int, List<int>>();
        for (int t = 0; t < triangleCount; t++)
        {
            for (int v = 0; v < 3; v++)
            {
                int g = vertexGroup[triangles[t * 3 + v]];
                if (!groupToTris.ContainsKey(g))
                    groupToTris[g] = new List<int>();
                if (!groupToTris[g].Contains(t))
                    groupToTris[g].Add(t);
            }
        }
        
        // BFS bilan island'larni topish
        int currentIsland = 0;
        for (int startTri = 0; startTri < triangleCount; startTri++)
        {
            if (triangleIsland[startTri] != -1) continue;
            
            Queue<int> queue = new Queue<int>();
            queue.Enqueue(startTri);
            triangleIsland[startTri] = currentIsland;
            
            while (queue.Count > 0)
            {
                int t = queue.Dequeue();
                for (int v = 0; v < 3; v++)
                {
                    int g = vertexGroup[triangles[t * 3 + v]];
                    foreach (int neighborTri in groupToTris[g])
                    {
                        if (triangleIsland[neighborTri] == -1)
                        {
                            triangleIsland[neighborTri] = currentIsland;
                            queue.Enqueue(neighborTri);
                        }
                    }
                }
            }
            currentIsland++;
        }
        
        if (currentIsland <= 1)
            return new List<Mesh> { sourceMesh };
        
        // Har bir island uchun alohida mesh
        List<Mesh> islands = new List<Mesh>();
        for (int island = 0; island < currentIsland; island++)
        {
            List<Vector3> newVerts = new List<Vector3>();
            List<Vector3> newNormals = new List<Vector3>();
            List<Vector2> newUVs = new List<Vector2>();
            List<int> newTris = new List<int>();
            Dictionary<int, int> remap = new Dictionary<int, int>();
            
            for (int t = 0; t < triangleCount; t++)
            {
                if (triangleIsland[t] != island) continue;
                
                for (int v = 0; v < 3; v++)
                {
                    int oldIdx = triangles[t * 3 + v];
                    if (!remap.ContainsKey(oldIdx))
                    {
                        remap[oldIdx] = newVerts.Count;
                        newVerts.Add(vertices[oldIdx]);
                        if (normals != null && normals.Length > oldIdx) 
                            newNormals.Add(normals[oldIdx]);
                        if (uvs != null && uvs.Length > oldIdx) 
                            newUVs.Add(uvs[oldIdx]);
                    }
                    newTris.Add(remap[oldIdx]);
                }
            }
            
            if (newTris.Count < 12) continue; // Juda kichik bo'laklarni o'tkazib yuborish
            
            Mesh islandMesh = new Mesh();
            islandMesh.vertices = newVerts.ToArray();
            islandMesh.triangles = newTris.ToArray();
            if (newNormals.Count == newVerts.Count) 
                islandMesh.normals = newNormals.ToArray();
            else 
                islandMesh.RecalculateNormals();
            if (newUVs.Count == newVerts.Count) 
                islandMesh.uv = newUVs.ToArray();
            islandMesh.RecalculateBounds();
            
            islands.Add(islandMesh);
        }
        
        return islands.Count > 0 ? islands : new List<Mesh> { sourceMesh };
    }

    // ============================================
    // TRIANGULATION (yopiq shakl uchun, eski kod)
    // ============================================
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