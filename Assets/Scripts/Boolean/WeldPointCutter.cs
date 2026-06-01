using UnityEngine;
using UnityEngine.InputSystem;
using System.Collections.Generic;
using Parabox.CSG;

public class WeldingPointCutter : MonoBehaviour
{
    [Header("Sozlamalar")]
    public Camera cam;
    public LayerMask targetLayer;
    public Transform topWeldPoint;
    public float contactRadius = 0.015f;
    public float minPointDistance = 0.1f;
    
    [Header("Devor parametrlari")]
    [Tooltip("Devor balandligi (sirtdan tepaga)")]
    public float wallHeight = 1f;
    [Tooltip("Devor qalinligi (chiziqqa perpendikulyar)")]
    public float wallThickness = 0.1f;
    [Tooltip("Devorni surface ostiga ham tushirishmi (foundation)")]
    public bool addFoundation = false;
    public float foundationDepth = 0.2f;
    
    [Tooltip("Boshi va oxiri shu masofada bo'lsa, yopiq deb hisoblanadi")]
    public float closedShapeThreshold = 0.3f;
    public float edgeDetectionDistance = 0.15f;
    
    
    [Header("Yumshatish")]
    [Tooltip("Chiziqni qanchalik silliqlash (0 = silliqlash yo'q)")]
    public int smoothIterations = 1;
    
    [Header("Vizual")]
    public Material wallMaterial;
    public Color previewColor = Color.cyan;
    
    [Header("Boolean cut uchun")]
    [Tooltip("Devor uchlarini qancha uzaytirish (cut uchun)")]
    public float endpointExtension = 0.5f;
    
    [Header("Bo'laklarga fizika")]
    public bool addRigidbodyToPieces = true;
    
    [Header("Island Detection Cleanup")]
    [Tooltip("FullCut paytida kichik 'bridge' uchburchaklarini o'chirish")]
    public bool cleanThinBridges = true;
    [Tooltip("Shu maydondan kichik uchburchaklar o'chiriladi")]
    public float minTriangleArea = 0.0001f;
    [Tooltip("Shu nisbatdan past 'sliver' uchburchaklar o'chiriladi (0-1, kichik = nozikroq)")]
    public float minTriangleQuality = 0.05f;
    [Tooltip("Tozalashdan keyin ham island 1 ta bo'lsa, qayta tekshirish soni")]
    public int maxCleanupAttempts = 3;
    
    [Header("Closed Shape uchun")]
    [Tooltip("Kesilgan bo'lakni saqlash (donut effekti)")]
    public bool keepCutPiece = true;
    [Tooltip("Kesilgan bo'lakka Rigidbody qo'shish")]
    public bool addRigidbodyToCutPiece = true;
    [Tooltip("Kesilgan bo'lak target meshdan biroz kichikroq bo'lsin (sliding uchun)")]
    public float pieceShrinkFactor = 0.95f;
    
    [Header("UV Sozlamalari (Cut Piece uchun)")]
    [Tooltip("UV scale - kichik qiymat = texture katta ko'rinadi")]
    public Vector2 uvScale = new Vector2(1f, 1f);

    [Tooltip("UV offset - texture'ni siljitish")]
    public Vector2 uvOffset = new Vector2(0f, 0f);

    [Tooltip("UV ni yon devorlar uchun ham qo'llash")]
    public bool applyUVToSides = true;

    [Tooltip("Yon devorlar UV tile (chiziq bo'ylab × balandlik)")]
    public Vector2 sideUVScale = new Vector2(1f, 1f);

    private List<Vector3> points = new List<Vector3>();
    private LineRenderer previewLine;
    private Vector3 drawNormal;
    private bool isDrawing = false;
    private int wallCount = 0;
    private GameObject targetMesh;
    
    enum DrawMode { ClosedShape, FullCut, PartialGroove }

    void Start()
    {
        if (cam == null) cam = Camera.main;
        SetupPreviewLine();
    }

    void SetupPreviewLine()
    {
        GameObject lineObj = new GameObject("PreviewLine");
        previewLine = lineObj.AddComponent<LineRenderer>();
        previewLine.startWidth = 0.015f;
        previewLine.endWidth = 0.015f;
        previewLine.material = new Material(Shader.Find("Sprites/Default"));
        previewLine.startColor = previewColor;
        previewLine.endColor = previewColor;
        previewLine.useWorldSpace = true;
        previewLine.positionCount = 0;
    }

    void Update()
{
    if (topWeldPoint == null) return;

    bool touching = Physics.CheckSphere(topWeldPoint.position, contactRadius, targetLayer);

    if (touching && !isDrawing)
        StartCutDrawing();
    else if (touching && isDrawing)
        ContinueCutDrawing();
    else if (!touching && isDrawing)
        FinishDrawing();
}

void StartCutDrawing()
{
    // Tegayotgan collider'ni topish
    Collider[] hits = Physics.OverlapSphere(topWeldPoint.position, contactRadius, targetLayer);
    if (hits.Length == 0) return;

    // Eng yaqin collider
    Collider nearest = hits[0];
    float minDist = Vector3.Distance(hits[0].ClosestPoint(topWeldPoint.position), topWeldPoint.position);
    for (int i = 1; i < hits.Length; i++)
    {
        float d = Vector3.Distance(hits[i].ClosestPoint(topWeldPoint.position), topWeldPoint.position);
        if (d < minDist) { minDist = d; nearest = hits[i]; }
    }

    targetMesh = nearest.gameObject;

    // Sirt normal va nuqtasini topish
    Vector3 surfacePoint, surfaceNormal;
    if (!GetSurfaceHit(out surfacePoint, out surfaceNormal)) return;

    drawNormal = surfaceNormal;
    points.Clear();
    points.Add(surfacePoint);
    isDrawing = true;

    previewLine.positionCount = 1;
    previewLine.SetPosition(0, surfacePoint);
}

void ContinueCutDrawing()
{
    Vector3 surfacePoint, surfaceNormal;
    if (!GetSurfaceHit(out surfacePoint, out surfaceNormal)) return;

    if (Vector3.Distance(surfacePoint, points[points.Count - 1]) > minPointDistance)
    {
        points.Add(surfacePoint);
        previewLine.positionCount = points.Count;
        previewLine.SetPosition(points.Count - 1, surfacePoint);
    }
}

// topWeldPoint pozitsiyasidan cuttingLayer ga raycast — sirt nuqtasi va normal olish
bool GetSurfaceHit(out Vector3 hitPoint, out Vector3 hitNormal)
{
    hitPoint = topWeldPoint.position;
    hitNormal = Vector3.up;

    // Weld pin odatda pastga qaraydi — bir necha yo'nalishda urinib ko'ramiz
    Vector3[] dirs = { -topWeldPoint.up, Vector3.down, topWeldPoint.forward, -topWeldPoint.forward };

    foreach (Vector3 dir in dirs)
    {
        // Biroz orqadan yuboramiz — sirtni o'tkazib yubormaslik uchun
        Vector3 origin = topWeldPoint.position - dir * 0.05f;
        if (Physics.Raycast(origin, dir, out RaycastHit rh, 0.15f, targetLayer))
        {
            if (targetMesh != null && rh.collider.gameObject != targetMesh) continue;
            hitPoint = rh.point;
            hitNormal = rh.normal;
            return true;
        }
    }

    // Hech narsa topilmadi — ClosestPoint'dan foydalanish
    if (targetMesh != null)
    {
        Collider col = targetMesh.GetComponent<Collider>();
        if (col != null)
        {
            hitPoint = col.ClosestPoint(topWeldPoint.position);
            hitNormal = drawNormal; // oxirgi ma'lum normal
            return true;
        }
    }

    return false;
}

    // Kichik va nozik uchburchaklarni o'chirish
Mesh RemoveDegenerateTriangles(Mesh sourceMesh, float minArea, float minQuality)
{
    Vector3[] vertices = sourceMesh.vertices;
    int[] triangles = sourceMesh.triangles;
    Vector3[] normals = sourceMesh.normals;
    Vector2[] uvs = sourceMesh.uv;
    
    List<int> validTriangles = new List<int>();
    int removedCount = 0;
    
    for (int t = 0; t < triangles.Length; t += 3)
    {
        Vector3 a = vertices[triangles[t]];
        Vector3 b = vertices[triangles[t + 1]];
        Vector3 c = vertices[triangles[t + 2]];
        
        // 1. Maydonni hisoblash
        float area = Vector3.Cross(b - a, c - a).magnitude * 0.5f;
        
        if (area < minArea)
        {
            removedCount++;
            continue;  // Juda kichik - tashlab yuborish
        }
        
        // 2. Sifat (quality) - eng qisqa balandlik / eng uzun yon nisbati
        // Sliver triangle aniqlash uchun
        float ab = Vector3.Distance(a, b);
        float bc = Vector3.Distance(b, c);
        float ca = Vector3.Distance(c, a);
        
        float maxSide = Mathf.Max(ab, bc, ca);
        float minSide = Mathf.Min(ab, bc, ca);
        
        // Agar eng qisqa yon eng uzunidan juda kichik bo'lsa - bu sliver
        float quality = (maxSide > 0) ? (minSide / maxSide) : 0;
        
        if (quality < minQuality)
        {
            removedCount++;
            continue;
        }
        
        // Yaxshi uchburchak - saqlaymiz
        validTriangles.Add(triangles[t]);
        validTriangles.Add(triangles[t + 1]);
        validTriangles.Add(triangles[t + 2]);
    }
    
    Debug.Log($"O'chirilgan degenerate uchburchaklar: {removedCount}");
    
    if (removedCount == 0) return sourceMesh; // O'zgarish yo'q
    
    Mesh cleaned = new Mesh();
    cleaned.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
    cleaned.vertices = vertices;
    cleaned.triangles = validTriangles.ToArray();
    if (normals != null && normals.Length > 0) cleaned.normals = normals;
    if (uvs != null && uvs.Length > 0) cleaned.uv = uvs;
    cleaned.RecalculateBounds();
    
    return cleaned;
}
// Target mesh qalinligini drawNormal yo'nalishi bo'yicha topish
float GetTargetMeshThickness(Vector3 fromPoint)
{
    // Nuqtadan -drawNormal yo'nalishida raycast yuborib, target meshning orqa tomonini topamiz
    // Avval kichik offset bilan boshlaymiz (sirtni o'tkazib yuborish uchun)
    Vector3 rayStart = fromPoint + drawNormal * 0.01f;
    Vector3 rayDir = -drawNormal;
    
    // Birinchi raycast - mesh ichiga kirish
    // Uzoq masofaga raycast yuboramiz va target meshning ikkala tomonini topamiz
    RaycastHit[] hits = Physics.RaycastAll(rayStart, rayDir, 100f, targetLayer);
    
    // Faqat targetMesh ga tegganlarini olamiz
    List<RaycastHit> targetHits = new List<RaycastHit>();
    foreach (var h in hits)
    {
        if (h.collider.gameObject == targetMesh)
            targetHits.Add(h);
    }
    
    if (targetHits.Count == 0)
    {
        // Hech narsaga tegmadi - default qiymat qaytaramiz
        Debug.LogWarning("Target mesh qalinligi aniqlanmadi, default 1.0 ishlatildi");
        return 1f;
    }
    
    // Eng uzoq nuqtaga masofa - bu mesh qalinligi
    float maxDistance = 0;
    foreach (var h in targetHits)
    {
        if (h.distance > maxDistance) maxDistance = h.distance;
    }
    
    return maxDistance;
}
    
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
        shape.transform.position = center - drawNormal * (wallHeight * 0.5f);
        
        var mf = shape.AddComponent<MeshFilter>();
        var mr = shape.AddComponent<MeshRenderer>();
        mf.sharedMesh = mesh;
        mr.material = wallMaterial != null ? wallMaterial : new Material(Shader.Find("Standard"));
        
        return shape;
    }
    Mesh BuildExtrudedMesh(Vector2[] shape, int[] capTriangles, Vector3 right, Vector3 up, Vector3 normal)
    {
        int n = shape.Length;
        List<Vector3> vertices = new List<Vector3>();
        List<int> triangles = new List<int>();

        for (int i = 0; i < n; i++)
            vertices.Add(right * shape[i].x + up * shape[i].y + normal * wallHeight);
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

    void PerformBoolean(GameObject wall, DrawMode mode)
{
    Model result = CSG.Subtract(targetMesh, wall);
    if (result == null)
    {
        Debug.LogWarning("CSG natijasi null!");
        Destroy(wall);
        return;
    }

    Material[] mats = result.materials.ToArray();
    Mesh resultMesh = result.mesh;

    if (mode == DrawMode.FullCut)
    {
        // FullCut - oldingi mantiq
        List<Mesh> islands = SeparateMeshIslands(resultMesh);
        Debug.Log($"Topilgan island'lar soni: {islands.Count}");

        if (islands.Count > 1)
        {
            foreach (var island in islands)
                CreatePieceFromMesh(island, mats, isPiece: true);
        }
        else
        {
            CreatePieceFromMesh(resultMesh, mats, isPiece: false);
        }
    }
    else if (mode == DrawMode.ClosedShape && keepCutPiece)
    {
        // YANGI: ClosedShape - kesilgan bo'lakni ham saqlash
        
        // 1. Avval target meshdan teshik o'yilgan natijani saqlaymiz
        CreatePieceFromMesh(resultMesh, mats, isPiece: false);
        
        // 2. Chizgan shakl asosida alohida "donut piece" yaratamiz
        CreateCutPiece(wall, mats);
    }
    else
    {
        // PartialGroove yoki keepCutPiece=false bo'lgan ClosedShape
        CreatePieceFromMesh(resultMesh, mats, isPiece: false);
    }

    Destroy(targetMesh);
    Destroy(wall);
}

// Kesilgan bo'lak yaratish - target mesh height'ida, materiali bilan
void CreateCutPiece(GameObject wallShape, Material[] targetMaterials)
{
    // Chiziq markazini hisoblash (target mesh qalinligi uchun)
    Vector3 center = Vector3.zero;
    foreach (var p in points) center += p;
    center /= points.Count;
    
    // Target mesh qalinligini topish
    float thickness = GetTargetMeshThickness(center)*10;
    Debug.Log($"Target mesh qalinligi: {thickness}");
    
    // Yangi mesh yaratamiz - wallShape kabi, lekin to'g'ri height bilan
    Mesh cutMesh = CreateExtrudedShapeMesh(thickness);
    if (cutMesh == null) return;
    
    GameObject cutPiece = new GameObject("CutPiece_" + wallCount);
    
    var mf = cutPiece.AddComponent<MeshFilter>();
    var mr = cutPiece.AddComponent<MeshRenderer>();
    var mc = cutPiece.AddComponent<MeshCollider>();
    
    mf.sharedMesh = cutMesh;
    mr.sharedMaterials = targetMaterials; // Target mesh materiali
    
    // Pivot'ni markazga ko'chirish
    CenterPivot(cutPiece);
    mc.sharedMesh = cutPiece.GetComponent<MeshFilter>().sharedMesh;
    
    if (addRigidbodyToCutPiece)
    {
        mc.convex = true;
        var rb = cutPiece.AddComponent<Rigidbody>();
        rb.mass = 1f;
    }
}

// Closed shape uchun extrude mesh yaratish (target qalinligida) - UV bilan
Mesh CreateExtrudedShapeMesh(float thickness)
{
    Vector3 center = Vector3.zero;
    foreach (var p in points) center += p;
    center /= points.Count;
    
    Vector3 right = Vector3.Cross(drawNormal, Vector3.up).normalized;
    if (right.magnitude < 0.01f) 
        right = Vector3.Cross(drawNormal, Vector3.right).normalized;
    Vector3 up = Vector3.Cross(right, drawNormal).normalized;
    
    // 3D -> 2D
    Vector2[] points2D = new Vector2[points.Count];
    for (int i = 0; i < points.Count; i++)
    {
        Vector3 local = points[i] - center;
        points2D[i] = new Vector2(Vector3.Dot(local, right), Vector3.Dot(local, up));
    }
    
    for (int i = 0; i < points2D.Length; i++)
        points2D[i] *= pieceShrinkFactor;
    
    int[] capTriangles = Triangulate(points2D);
    if (capTriangles == null || capTriangles.Length == 0)
    {
        Debug.LogError("Cut piece triangulation muvaffaqiyatsiz");
        return null;
    }
    
    int n = points2D.Length;
    List<Vector3> vertices = new List<Vector3>();
    List<int> triangles = new List<int>();
    List<Vector2> uvs = new List<Vector2>();
    
    // ============================================
    // CAP VERTEX'LAR (FRONT & BACK)
    // UV - 2D koordinatalardan, scale va offset qo'llanadi
    // ============================================
    
    // Front cap
    for (int i = 0; i < n; i++)
    {
        Vector3 worldPos = center + right * points2D[i].x + up * points2D[i].y;
        vertices.Add(worldPos);
        
        // UV: 2D pozitsiyaga scale va offset qo'llaymiz
        Vector2 uv = new Vector2(
            points2D[i].x * uvScale.x + uvOffset.x,
            points2D[i].y * uvScale.y + uvOffset.y
        );
        uvs.Add(uv);
    }
    
    // Back cap
    for (int i = 0; i < n; i++)
    {
        Vector3 worldPos = center + right * points2D[i].x + up * points2D[i].y - drawNormal * thickness;
        vertices.Add(worldPos);
        
        Vector2 uv = new Vector2(
            points2D[i].x * uvScale.x + uvOffset.x,
            points2D[i].y * uvScale.y + uvOffset.y
        );
        uvs.Add(uv);
    }
    
    // ============================================
    // FRONT YUZA UCHBURCHAKLAR
    // ============================================
    for (int i = 0; i < capTriangles.Length; i += 3)
    {
        triangles.Add(capTriangles[i]);
        triangles.Add(capTriangles[i + 1]);
        triangles.Add(capTriangles[i + 2]);
    }
    
    // ============================================
    // BACK YUZA UCHBURCHAKLAR (teskari yo'nalish)
    // ============================================
    for (int i = 0; i < capTriangles.Length; i += 3)
    {
        triangles.Add(capTriangles[i + 2] + n);
        triangles.Add(capTriangles[i + 1] + n);
        triangles.Add(capTriangles[i] + n);
    }
    
    // ============================================
    // YON DEVORLAR
    // Alohida vertex'lar yaratamiz - cap UV'lari bilan bog'lanmasin
    // Bu yon devorlar uchun alohida UV'lar berish imkonini beradi
    // ============================================
    
    int sideStartIdx = vertices.Count;
    float perimeterLength = 0f;  // Chiziq bo'ylab umumiy uzunlik (UV uchun)
    
    if (applyUVToSides)
    {
        // Har segment uchun 4 ta yangi vertex
        for (int i = 0; i < n; i++)
        {
            int next = (i + 1) % n;
            
            Vector3 frontCurrent = vertices[i];
            Vector3 frontNext = vertices[next];
            Vector3 backCurrent = vertices[i + n];
            Vector3 backNext = vertices[next + n];
            
            // Segment uzunligi
            float segLength = Vector3.Distance(frontCurrent, frontNext);
            float uvStart = perimeterLength * sideUVScale.x;
            float uvEnd = (perimeterLength + segLength) * sideUVScale.x;
            
            // 4 ta vertex (front-current, front-next, back-current, back-next)
            int baseIdx = vertices.Count;
            
            vertices.Add(frontCurrent);
            uvs.Add(new Vector2(uvStart, thickness * sideUVScale.y));  // top-left
            
            vertices.Add(frontNext);
            uvs.Add(new Vector2(uvEnd, thickness * sideUVScale.y));    // top-right
            
            vertices.Add(backCurrent);
            uvs.Add(new Vector2(uvStart, 0));                          // bottom-left
            
            vertices.Add(backNext);
            uvs.Add(new Vector2(uvEnd, 0));                            // bottom-right
            
            // 2 ta uchburchak
            triangles.Add(baseIdx);
            triangles.Add(baseIdx + 1);
            triangles.Add(baseIdx + 2);
            
            triangles.Add(baseIdx + 1);
            triangles.Add(baseIdx + 3);
            triangles.Add(baseIdx + 2);
            
            perimeterLength += segLength;
        }
    }
    else
    {
        // applyUVToSides = false - eski usul (cap vertex'larini qayta ishlatadi)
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
    }
    
    Mesh mesh = new Mesh();
    mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
    mesh.vertices = vertices.ToArray();
    mesh.triangles = triangles.ToArray();
    mesh.uv = uvs.ToArray();
    mesh.RecalculateNormals();
    mesh.RecalculateTangents();
    mesh.RecalculateBounds();
    
    return mesh;
}

// Bridge'larni tozalab, qayta ajratishga urinish
List<Mesh> TryCleanAndSeparate(Mesh originalMesh)
{
    Mesh currentMesh = originalMesh;
    float currentMinArea = minTriangleArea;
    float currentMinQuality = minTriangleQuality;
    
    for (int attempt = 0; attempt < maxCleanupAttempts; attempt++)
    {
        // Degenerate uchburchaklarni o'chirish
        Mesh cleaned = RemoveDegenerateTriangles(currentMesh, currentMinArea, currentMinQuality);
        
        // Qayta ajratishga urinish
        List<Mesh> islands = SeparateMeshIslands(cleaned);
        
        if (islands.Count > 1)
        {
            Debug.Log($"Urinish #{attempt + 1}: muvaffaqiyatli, {islands.Count} ta island");
            return islands;
        }
        
        // Hali bo'linmadi - threshold'ni oshirib qayta sinab ko'ramiz
        currentMinArea *= 5f;
        currentMinQuality *= 1.5f;
        currentMesh = cleaned;
        
        Debug.Log($"Urinish #{attempt + 1}: hali 1 ta island, threshold oshiriladi");
    }
    
    // Hech narsa yordam bermadi
    return new List<Mesh> { currentMesh };
}
    // ============================================
    // 1-HOLAT: YOPIQ SHAKL (oldingi mantiq)
    // ============================================
    void HandleClosedShape()
    {
        GameObject shapeMesh = CreateExtrudedMesh();
        if (shapeMesh == null) return;
        PerformBoolean(shapeMesh,DrawMode.ClosedShape);
    }

    // ============================================
    // 2-HOLAT: TO'LIQ KESMA - mesh ikkiga bo'linadi
    // ============================================
    void HandleFullCut()
    {
        ExtendLineEndpoints(edgeDetectionDistance);
        GameObject blade = CreateWall();
       PerformBoolean(blade, DrawMode.FullCut);
    }
    // ============================================
    // 3-HOLAT: QISMAN YORIQ - faqat kesma, bo'linish yo'q
    // ============================================
    void HandlePartialGroove()
    {
        
        ExtendLineEndpoints(edgeDetectionDistance);
        GameObject blade = CreateWall();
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
        
        //CenterPivot(obj);
        mc.sharedMesh = obj.GetComponent<MeshFilter>().sharedMesh;
        
        //obj.transform.position = targetMesh.transform.position;
        //obj.transform.rotation = targetMesh.transform.rotation;
        //obj.transform.localScale = targetMesh.transform.localScale;

        // Bo'laklarga Rigidbody
        if (isPiece && addRigidbodyToPieces)
        {
            mc.convex = true;
            var rb = obj.AddComponent<Rigidbody>();
            rb.mass = 1f;
        }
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

    void FinishDrawing()
    {
        isDrawing = false;
        previewLine.positionCount = 0;
        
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

    
    // Chiziqning ikkala uchini tashqariga uzaytirish
    void ExtendLineEndpoints(float extensionDistance)
    {
        if (points.Count < 2 || extensionDistance <= 0) return;
    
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

    GameObject CreateWall()
    {
        // Devor mesh'ini quramiz
        // Har bir nuqta uchun 4 ta vertex:
        //   - tashqi past (out-bottom)
        //   - ichki past (in-bottom)  
        //   - tashqi tepa (out-top)
        //   - ichki tepa (in-top)
        
        List<Vector3> vertices = new List<Vector3>();
        List<int> triangles = new List<int>();
        List<Vector2> uvs = new List<Vector2>();
        
        float halfThickness = wallThickness * 0.5f;
        float topOffset = wallHeight;
        float bottomOffset = addFoundation ? -foundationDepth : 0f;
        
        Vector3[] perpendiculars = CalculatePerpendiculars();
        
        // Vertex'larni yaratish
        // Har nuqta uchun 4 ta: 0=out-bot, 1=in-bot, 2=out-top, 3=in-top
        float totalLength = 0f;
        float currentLength = 0f;
        
        for (int i = 0; i < points.Count; i++)
        {
            Vector3 p = points[i];
            Vector3 perp = perpendiculars[i];
            
            Vector3 outSide = p + perp * halfThickness;
            Vector3 inSide = p - perp * halfThickness;
            Vector3 bottomDir = drawNormal * bottomOffset;
            Vector3 topDir = drawNormal * topOffset;
            
            vertices.Add(outSide + bottomDir);  // 0: out-bottom
            vertices.Add(inSide + bottomDir);   // 1: in-bottom
            vertices.Add(outSide + topDir);     // 2: out-top
            vertices.Add(inSide + topDir);      // 3: in-top
            
            // UV mapping - chiziq bo'ylab davom etadi
            if (i > 0)
                currentLength += Vector3.Distance(points[i], points[i - 1]);
            
            uvs.Add(new Vector2(currentLength, 0));      // bottom
            uvs.Add(new Vector2(currentLength, 0));
            uvs.Add(new Vector2(currentLength, 1));      // top
            uvs.Add(new Vector2(currentLength, 1));
        }
        
        // Uchburchaklarni yaratish - har segment uchun
        for (int i = 0; i < points.Count - 1; i++)
        {
            int b = i * 4;        // joriy nuqta vertex base
            int n = (i + 1) * 4;  // keyingi nuqta vertex base
            
            // Tashqi yon devor (out side - perpendicular tomon)
            triangles.AddRange(new int[] { b + 0, b + 2, n + 2 });
            triangles.AddRange(new int[] { b + 0, n + 2, n + 0 });
            
            // Ichki yon devor (in side)
            triangles.AddRange(new int[] { b + 1, n + 1, n + 3 });
            triangles.AddRange(new int[] { b + 1, n + 3, b + 3 });
            
            // Tepa (top)
            triangles.AddRange(new int[] { b + 2, b + 3, n + 3 });
            triangles.AddRange(new int[] { b + 2, n + 3, n + 2 });
            
            // Past (bottom) - faqat foundation bo'lsa
            if (addFoundation)
            {
                triangles.AddRange(new int[] { b + 0, n + 0, n + 1 });
                triangles.AddRange(new int[] { b + 0, n + 1, b + 1 });
            }
        }
        
        // Boshlanish va tugash uchun cap (devor uchlarini berkitish)
        // Boshlanish cap
        triangles.AddRange(new int[] { 0, 1, 3 });
        triangles.AddRange(new int[] { 0, 3, 2 });
        
        // Tugash cap
        int last = (points.Count - 1) * 4;
        triangles.AddRange(new int[] { last + 0, last + 2, last + 3 });
        triangles.AddRange(new int[] { last + 0, last + 3, last + 1 });
        
        // Mesh hosil qilish
        Mesh mesh = new Mesh();
        mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
        mesh.vertices = vertices.ToArray();
        mesh.triangles = triangles.ToArray();
        mesh.uv = uvs.ToArray();
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        
        // GameObject yaratish
        wallCount++;
        GameObject wall = new GameObject("Wall_" + wallCount);
        
        var mf = wall.AddComponent<MeshFilter>();
        var mr = wall.AddComponent<MeshRenderer>();
        var mc = wall.AddComponent<MeshCollider>();
        
        mf.sharedMesh = mesh;
        mc.sharedMesh = mesh;
        
        if (wallMaterial != null)
            mr.material = wallMaterial;
        else
            mr.material = new Material(Shader.Find("Standard"));
        
        // Pivot'ni markazga ko'chirish
        return centerPivotGameObject(wall);
        //BooelanSubstract(wall);
    }

    private void BooelanSubstract(GameObject mesh)
    {
        Model result = CSG.Subtract(targetMesh, mesh);
        // Create a gameObject to render the result
        var composite = new GameObject();
        composite.AddComponent<MeshFilter>().sharedMesh = result.mesh;
        composite.AddComponent<MeshRenderer>().sharedMaterials = result.materials.ToArray();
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
            {
                // O'rtadagi nuqtalar uchun - silliq burchaklar
                Vector3 prev = (points[i] - points[i - 1]).normalized;
                Vector3 next = (points[i + 1] - points[i]).normalized;
                tangent = (prev + next).normalized;
            }
            
            // Perpendicular = drawNormal × tangent
            perps[i] = Vector3.Cross(drawNormal, tangent).normalized;
        }
        
        return perps;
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
        
        // Collider'ni ham yangilash
        var mc = obj.GetComponent<MeshCollider>();
        if (mc != null) mc.sharedMesh = mesh;
    }
    
    GameObject centerPivotGameObject(GameObject obj)
    {
        Mesh mesh = obj.GetComponent<MeshFilter>().sharedMesh;
        Vector3 center = mesh.bounds.center;
        
        Vector3[] vertices = mesh.vertices;
        for (int i = 0; i < vertices.Length; i++)
            vertices[i] -= center;
        
        mesh.vertices = vertices;
        mesh.RecalculateBounds();
        
        obj.transform.position += obj.transform.TransformVector(center);
        
        // Collider'ni ham yangilash
        var mc = obj.GetComponent<MeshCollider>();
        if (mc != null) mc.sharedMesh = mesh;
        
        return obj;
    }
    float Area(Vector2[] points)
    {
        float a = 0;
        for (int p = points.Length - 1, q = 0; q < points.Length; p = q++)
            a += points[p].x * points[q].y - points[q].x * points[p].y;
        return a * 0.5f;
    }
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