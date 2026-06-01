using UnityEngine;
using UnityEngine.InputSystem;
using System.Collections.Generic;
using Parabox.CSG;

public class DrawExtrudeShape : MonoBehaviour
{
    [Header("Sozlamalar")]
    public Camera cam;
    public LayerMask targetLayer;
    public float minPointDistance = 0.05f;

    [Header("Yopish (closed loop)")]
    [Tooltip("Boshi va oxiri shu masofadan yaqin bo'lsa, avtomatik tutashtiriladi")]
    public float closeThreshold = 0.1f;
    [Tooltip("Line o'zini kesib o'tsa, ortiqcha 'dum' qismini kesib tashlash")]
    public bool trimSelfIntersection = true;

    [Header("Extrude")]
    [Tooltip("Yaratilgan mesh balandligi target mesh qalinligiga teng bo'lsin (raycast bilan)")]
    public bool matchTargetHeight = true;
    [Tooltip("Mesh chuqurligi (matchTargetHeight=false bo'lsa yoki qalinlik topilmasa)")]
    public float extrudeDepth = 0.3f;
    [Tooltip("Balandlik bo'ylab segmentlar soni (yon devorga qo'shimcha edge loop)")]
    [Min(1)]
    public int heightSegments = 2;
    [Tooltip("Chizilgan shakl sirtdan biroz ko'tarilsin")]
    public float surfaceOffset = 0.01f;

    [Header("Wall (ochiq line uchun)")]
    [Tooltip("Devor qalinligi (chiziqqa perpendikulyar)")]
    public float wallThickness = 0.05f;

    [Header("Boolean")]
    [Tooltip("Chizilgan mesh bilan target'ni kesish (CSG.Subtract)")]
    public bool performBoolean = true;
    [Tooltip("Kesilgan bo'lak (chizilgan mesh) Rigidbody massasi")]
    public float pieceMass = 1f;
    [Tooltip("Boolean'dan keyin bo'lakni shu nisbatda kichraytirish (teshikka tiqilmasligi uchun)")]
    [Range(0.5f, 1f)]
    public float pieceShrinkFactor = 0.95f;

    [Header("Vizual")]
    public Material shapeMaterial;
    public Color previewColor = Color.cyan;

    private List<Vector3> points = new List<Vector3>();
    private LineRenderer previewLine;
    private Vector3 drawNormal;
    private bool isDrawing = false;
    private int shapeCount = 0;
    private GameObject targetMesh;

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
            drawNormal = hit.normal;
            targetMesh = hit.collider.gameObject;
            points.Add(hit.point + drawNormal * surfaceOffset);
            isDrawing = true;
            previewLine.positionCount = 1;
            previewLine.SetPosition(0, points[0]);
        }
    }

    void ContinueDrawing()
    {
        Ray ray = cam.ScreenPointToRay(Mouse.current.position.ReadValue());
        if (Physics.Raycast(ray, out RaycastHit hit, 100f, targetLayer))
        {
            Vector3 newPoint = hit.point + drawNormal * surfaceOffset;
            if (Vector3.Distance(newPoint, points[points.Count - 1]) > minPointDistance)
            {
                points.Add(newPoint);
                previewLine.positionCount = points.Count;
                previewLine.SetPosition(points.Count - 1, newPoint);
            }
        }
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

        bool closed = CloseLoop();

        if (closed)
        {
            // Yopiq shakl → ichi to'ldirilib extrude qilingan mesh
            if (points.Count < 3)
            {
                Debug.LogWarning("Yopilgandan keyin yetarli nuqta qolmadi!");
                return;
            }
            CreateExtrudedMesh();
        }
        else
        {
            // Ochiq line → chiziq bo'ylab devor (wall)
            CreateWallMesh();
        }
    }

    // Line o'zini kesib o'tsa "dum"ni kesadi (closed=true); bo'lmasa boshi/oxiri yaqin
    // bo'lsa tutashtiradi (closed=true). Ikkalasi ham bo'lmasa false qaytaradi (ochiq line).
    bool CloseLoop()
    {
        if (trimSelfIntersection && TryTrimSelfIntersection())
            return true;

        // Self-intersection yo'q — boshi va oxiri yaqin bo'lsa tutashtiramiz
        if (Vector3.Distance(points[0], points[points.Count - 1]) <= closeThreshold)
        {
            // Oxirgi nuqta boshiga juda yaqin bo'lsa, takror qirrani oldini olish uchun olib tashlaymiz
            if (Vector3.Distance(points[0], points[points.Count - 1]) < minPointDistance)
                points.RemoveAt(points.Count - 1);
            return true;
        }

        // Kesishish ham, yaqinlik ham yo'q — ochiq line, wall hosil qilinadi
        return false;
    }

    // Chizilgan yo'l o'zini kesib o'tgan joyni topib, halqani (loop) ajratib oladi.
    bool TryTrimSelfIntersection()
    {
        GetPlaneBasis(out Vector3 right, out Vector3 up);

        Vector2[] p2 = new Vector2[points.Count];
        for (int i = 0; i < points.Count; i++)
            p2[i] = new Vector2(Vector3.Dot(points[i], right), Vector3.Dot(points[i], up));

        int count = points.Count;
        for (int i = 0; i < count - 1; i++)
        {
            for (int j = i + 2; j < count - 1; j++)
            {
                if (SegmentsIntersect(p2[i], p2[i + 1], p2[j], p2[j + 1], out Vector2 ip))
                {
                    // Halqa = kesishish nuqtasi + points[i+1 .. j]
                    float planeOffset = Vector3.Dot(points[i], drawNormal);
                    Vector3 ipWorld = right * ip.x + up * ip.y + drawNormal * planeOffset;

                    List<Vector3> loop = new List<Vector3> { ipWorld };
                    for (int k = i + 1; k <= j; k++)
                        loop.Add(points[k]);

                    points = loop;
                    return true;
                }
            }
        }
        return false;
    }

    void GetPlaneBasis(out Vector3 right, out Vector3 up)
    {
        right = Vector3.Cross(drawNormal, Vector3.up).normalized;
        if (right.magnitude < 0.01f) right = Vector3.Cross(drawNormal, Vector3.right).normalized;
        up = Vector3.Cross(right, drawNormal).normalized;
    }

    // 2D segment-segment kesishish (a-b va c-d)
    bool SegmentsIntersect(Vector2 a, Vector2 b, Vector2 c, Vector2 d, out Vector2 point)
    {
        point = Vector2.zero;
        Vector2 r = b - a;
        Vector2 s = d - c;
        float denom = r.x * s.y - r.y * s.x;
        if (Mathf.Abs(denom) < 1e-8f) return false; // parallel

        Vector2 ac = c - a;
        float t = (ac.x * s.y - ac.y * s.x) / denom;
        float u = (ac.x * r.y - ac.y * r.x) / denom;
        if (t >= 0f && t <= 1f && u >= 0f && u <= 1f)
        {
            point = a + t * r;
            return true;
        }
        return false;
    }

    void CreateExtrudedMesh()
    {
        // Markaz va sirt tekisligi koordinatalari
        Vector3 center = Vector3.zero;
        foreach (var p in points) center += p;
        center /= points.Count;

        GetPlaneBasis(out Vector3 right, out Vector3 up);

        // 3D -> 2D proyeksiya
        Vector2[] points2D = new Vector2[points.Count];
        for (int i = 0; i < points.Count; i++)
        {
            Vector3 local = points[i] - center;
            points2D[i] = new Vector2(Vector3.Dot(local, right), Vector3.Dot(local, up));
        }

        // Winding'ni doim CCW ga keltiramiz — chizish yo'nalishidan (CW/CCW)
        // qat'i nazar cap va yon devor normallari deterministik bo'lsin
        if (Area(points2D) < 0f)
            System.Array.Reverse(points2D);

        int[] capTriangles = Triangulate(points2D);
        if (capTriangles == null || capTriangles.Length == 0)
        {
            Debug.LogError("Triangulyatsiya muvaffaqiyatsiz!");
            return;
        }

        float depth = GetExtrudeDepth(center);
        Mesh mesh = BuildExtrudedMesh(points2D, capTriangles, right, up, drawNormal, depth);

        shapeCount++;
        GameObject shape = new GameObject("ExtrudedShape_" + shapeCount);
        shape.transform.position = center;

        var mf = shape.AddComponent<MeshFilter>();
        var mr = shape.AddComponent<MeshRenderer>();
        var mc = shape.AddComponent<MeshCollider>();

        mf.sharedMesh = mesh;
        mr.material = shapeMaterial != null ? shapeMaterial : new Material(Shader.Find("Standard"));
        mc.sharedMesh = mesh;

        FinalizeDrawnObject(shape, keepAsPiece: true);
    }

    // Ochiq line → chiziq bo'ylab devor (wall). Balandlik = GetExtrudeDepth (matchTargetHeight
    // bo'lsa target qalinligi + 2*surfaceOffset), qalinlik = wallThickness. matchTargetHeight
    // bo'lsa wall object ichidan o'tadi (tepa+past offset), aks holda sirtdan tepaga ko'tariladi.
    void CreateWallMesh()
    {
        int count = points.Count;
        int segs = Mathf.Max(1, heightSegments);
        List<Vector3> vertices = new List<Vector3>();
        List<int> triangles = new List<int>();

        float halfThickness = wallThickness * 0.5f;
        Vector3[] perpendiculars = CalculatePerpendiculars();

        // Markaz orqali target qalinligini topib, balandlik sifatida ishlatamiz
        Vector3 wallCenter = Vector3.zero;
        foreach (var p in points) wallCenter += p;
        wallCenter /= count;
        float depth = GetExtrudeDepth(wallCenter);

        // matchTargetHeight bo'lsa: chizilgan line = tepa (sirt+offset), wall object ichidan
        // pastga o'tib ostidan ham offset chiqib turadi (yopiq mesh bilan bir xil mantiq).
        // Aks holda: line = past, wall sirtdan tepaga ko'tariladi (eski xatti-harakat).
        float baseOffset = matchTargetHeight ? -depth : 0f;

        // Vertexlar: har level r (0=past .. segs=tepa), har nuqta i: out, in
        // Indeks: Out(i,r) = r*stride + i*2 ; In(i,r) = r*stride + i*2 + 1
        int stride = count * 2;
        for (int r = 0; r <= segs; r++)
        {
            float t = (float)r / segs;
            Vector3 hOffset = drawNormal * (depth * t + baseOffset);
            for (int i = 0; i < count; i++)
            {
                Vector3 p = points[i];
                Vector3 perp = perpendiculars[i];
                vertices.Add(p + perp * halfThickness + hOffset); // out
                vertices.Add(p - perp * halfThickness + hOffset); // in
            }
        }

        // Yon devorlar — har segment, har level (balandlik bo'ylab edge loop'lar)
        for (int i = 0; i < count - 1; i++)
        {
            for (int r = 0; r < segs; r++)
            {
                int outBL = r * stride + i * 2;
                int outBR = r * stride + (i + 1) * 2;
                int outTL = (r + 1) * stride + i * 2;
                int outTR = (r + 1) * stride + (i + 1) * 2;
                int inBL = outBL + 1, inBR = outBR + 1, inTL = outTL + 1, inTR = outTR + 1;

                // Tashqi yon
                triangles.AddRange(new int[] { outBL, outTL, outTR });
                triangles.AddRange(new int[] { outBL, outTR, outBR });
                // Ichki yon
                triangles.AddRange(new int[] { inBL, inBR, inTR });
                triangles.AddRange(new int[] { inBL, inTR, inTL });
            }
        }

        // Tepa cap (eng yuqori level, +normal ga qaraydi)
        int topBase = segs * stride;
        for (int i = 0; i < count - 1; i++)
        {
            int outTi = topBase + i * 2, inTi = outTi + 1;
            int outTn = topBase + (i + 1) * 2, inTn = outTn + 1;
            triangles.AddRange(new int[] { outTi, inTi, inTn });
            triangles.AddRange(new int[] { outTi, inTn, outTn });
        }

        // Past cap (eng quyi level, -normal ga qaraydi — tepa cap'ning teskari winding'i)
        for (int i = 0; i < count - 1; i++)
        {
            int outBi = i * 2, inBi = outBi + 1;
            int outBn = (i + 1) * 2, inBn = outBn + 1;
            triangles.AddRange(new int[] { outBi, inBn, inBi });
            triangles.AddRange(new int[] { outBi, outBn, inBn });
        }

        // Uchki cap'lar — har level
        int last = count - 1;
        for (int r = 0; r < segs; r++)
        {
            // Boshlanish (point 0)
            int o0b = r * stride, i0b = o0b + 1;
            int o0t = (r + 1) * stride, i0t = o0t + 1;
            triangles.AddRange(new int[] { o0b, i0b, i0t });
            triangles.AddRange(new int[] { o0b, i0t, o0t });

            // Tugash (point last)
            int olb = r * stride + last * 2, ilb = olb + 1;
            int olt = (r + 1) * stride + last * 2, ilt = olt + 1;
            triangles.AddRange(new int[] { olb, olt, ilt });
            triangles.AddRange(new int[] { olb, ilt, ilb });
        }

        Mesh mesh = new Mesh();
        mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
        mesh.vertices = vertices.ToArray();
        mesh.triangles = triangles.ToArray();
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();

        shapeCount++;
        GameObject wall = new GameObject("WallShape_" + shapeCount);

        var mf = wall.AddComponent<MeshFilter>();
        var mr = wall.AddComponent<MeshRenderer>();
        var mc = wall.AddComponent<MeshCollider>();

        mf.sharedMesh = mesh;
        mr.material = shapeMaterial != null ? shapeMaterial : new Material(Shader.Find("Standard"));
        mc.sharedMesh = mesh;

        FinalizeDrawnObject(wall, keepAsPiece: false);
    }

    // Boolean: chizilgan mesh bilan target'ni kesadi (CSG.Subtract). keepAsPiece=true bo'lsa
    // chizilgan meshga convex MeshCollider + Rigidbody beradi (tushadigan bo'lak). false bo'lsa
    // (wall) chizilgan mesh faqat kesish uchun ishlatilib, boolean'dan keyin o'chiriladi.
    void FinalizeDrawnObject(GameObject drawnObj, bool keepAsPiece)
    {
        bool booleanDone = false;
        if (performBoolean && targetMesh != null)
        {
            Model result = CSG.Subtract(targetMesh, drawnObj);
            if (result != null)
            {
                // Target'ni kesilgan natija bilan almashtiramiz (mesh world-space, identity transform)
                GameObject newTarget = new GameObject(targetMesh.name);
                newTarget.layer = targetMesh.layer;
                newTarget.tag = targetMesh.tag;

                var nmf = newTarget.AddComponent<MeshFilter>();
                var nmr = newTarget.AddComponent<MeshRenderer>();
                var nmc = newTarget.AddComponent<MeshCollider>();
                nmf.sharedMesh = result.mesh;
                nmr.sharedMaterials = result.materials.ToArray();
                nmc.sharedMesh = result.mesh;

                Destroy(targetMesh);
                booleanDone = true;
            }
            else
            {
                Debug.LogWarning("CSG natijasi null — boolean bajarilmadi");
            }
        }

        // Wall faqat kesish uchun ishlatildi — boolean bo'lgach o'chiramiz
        if (!keepAsPiece && booleanDone)
        {
            Destroy(drawnObj);
            return;
        }

        // Boolean'dan keyin bo'lakni biroz kichraytiramiz — teshikka tiqilib qolmasligi uchun.
        // localScale o'rniga vertex'larni bounds markazi atrofida kichraytiramiz (wall pivot=origin).
        if (performBoolean && pieceShrinkFactor < 0.9999f)
            ShrinkMeshAroundCenter(drawnObj, pieceShrinkFactor);

        // Chizilgan meshga convex MeshCollider + Rigidbody
        var mc = drawnObj.GetComponent<MeshCollider>();
        if (mc == null) mc = drawnObj.AddComponent<MeshCollider>();
        mc.convex = true;
        mc.sharedMesh = drawnObj.GetComponent<MeshFilter>().sharedMesh;

        if (drawnObj.GetComponent<Rigidbody>() == null)
        {
            var rb = drawnObj.AddComponent<Rigidbody>();
            rb.mass = pieceMass;
        }
    }

    // Mesh vertex'larini o'z bounds markazi atrofida factor nisbatda kichraytiradi (transform tegmaydi)
    void ShrinkMeshAroundCenter(GameObject obj, float factor)
    {
        var mf = obj.GetComponent<MeshFilter>();
        if (mf == null || mf.sharedMesh == null) return;

        Mesh mesh = mf.sharedMesh;
        Vector3 c = mesh.bounds.center;
        Vector3[] verts = mesh.vertices;
        for (int i = 0; i < verts.Length; i++)
            verts[i] = c + (verts[i] - c) * factor;

        mesh.vertices = verts;
        mesh.RecalculateBounds();
    }

    // Extrude chuqurligi: matchTargetHeight bo'lsa target mesh qalinligi, aks holda extrudeDepth
    float GetExtrudeDepth(Vector3 worldPoint)
    {
        if (!matchTargetHeight) return extrudeDepth;

        float thickness = GetTargetMeshThickness(worldPoint);
        if (thickness <= 0.0001f) return extrudeDepth;

        // Front cap allaqachon surfaceOffset tepaga ko'tarilgan; pastdan ham surfaceOffset
        // chiqib turishi uchun chuqurlikka 2*surfaceOffset qo'shamiz (tepa + past)
        return thickness + 2f * surfaceOffset;
    }

    // Target mesh qalinligini collider/renderer bounds'ining drawNormal o'qi bo'ylab kengligidan topadi.
    // Bu har qanday collider turi (Box, convex, MeshCollider) uchun ishonchli ishlaydi.
    float GetTargetMeshThickness(Vector3 fromPoint)
    {
        if (targetMesh == null) return 0f;

        Bounds bounds;
        var col = targetMesh.GetComponent<Collider>();
        var rend = targetMesh.GetComponent<Renderer>();
        if (col != null) bounds = col.bounds;
        else if (rend != null) bounds = rend.bounds;
        else
        {
            Debug.LogWarning("Target'da Collider/Renderer yo'q — extrudeDepth ishlatildi");
            return 0f;
        }

        // AABB ning drawNormal o'qi bo'ylab to'liq kengligi (proyeksiya)
        Vector3 n = drawNormal.normalized;
        Vector3 ext = bounds.extents;
        float thickness = 2f * (Mathf.Abs(ext.x * n.x) + Mathf.Abs(ext.y * n.y) + Mathf.Abs(ext.z * n.z));

        return thickness;
    }

    // Har nuqta uchun chiziqqa perpendikulyar (sirt tekisligida) vektor
    Vector3[] CalculatePerpendiculars()
    {
        int count = points.Count;
        Vector3[] perps = new Vector3[count];
        for (int i = 0; i < count; i++)
        {
            Vector3 tangent;
            if (i == 0)
                tangent = (points[1] - points[0]).normalized;
            else if (i == count - 1)
                tangent = (points[i] - points[i - 1]).normalized;
            else
            {
                Vector3 prev = (points[i] - points[i - 1]).normalized;
                Vector3 next = (points[i + 1] - points[i]).normalized;
                tangent = (prev + next).normalized;
            }
            perps[i] = Vector3.Cross(drawNormal, tangent).normalized;
        }
        return perps;
    }

    Mesh BuildExtrudedMesh(Vector2[] shape, int[] capTriangles, Vector3 right, Vector3 up, Vector3 normal, float depth)
    {
        int n = shape.Length;
        List<Vector3> vertices = new List<Vector3>();
        List<int> triangles = new List<int>();

        // Front cap (sirt ustida) — vertexlar shape markaziga nisbatan local
        for (int i = 0; i < n; i++)
            vertices.Add(right * shape[i].x + up * shape[i].y);
        // Back cap (ichkariga, normal bo'ylab pastga)
        for (int i = 0; i < n; i++)
            vertices.Add(right * shape[i].x + up * shape[i].y - normal * depth);

        // Front yuza (sirt tomon)
        for (int i = 0; i < capTriangles.Length; i += 3)
        {
            triangles.Add(capTriangles[i]);
            triangles.Add(capTriangles[i + 1]);
            triangles.Add(capTriangles[i + 2]);
        }
        // Back yuza (teskari winding)
        for (int i = 0; i < capTriangles.Length; i += 3)
        {
            triangles.Add(capTriangles[i + 2] + n);
            triangles.Add(capTriangles[i + 1] + n);
            triangles.Add(capTriangles[i] + n);
        }
        // Yon devorlar — balandlik bo'ylab heightSegments ta segment (qo'shimcha edge loop'lar)
        int segs = Mathf.Max(1, heightSegments);
        int sideBase = vertices.Count;

        // Har bir halqa (ring) uchun n ta vertex: ring 0 = sirt (depth 0), ring segs = orqa (depth -depth)
        for (int r = 0; r <= segs; r++)
        {
            float t = (float)r / segs;
            Vector3 depthOffset = -normal * (depth * t);
            for (int i = 0; i < n; i++)
                vertices.Add(right * shape[i].x + up * shape[i].y + depthOffset);
        }

        // Qo'shni halqalarni quad bilan bog'lash (cap winding bilan bir xil tartib)
        for (int r = 0; r < segs; r++)
        {
            int ringTop = sideBase + r * n;
            int ringBot = sideBase + (r + 1) * n;
            for (int i = 0; i < n; i++)
            {
                int next = (i + 1) % n;
                triangles.Add(ringTop + i);
                triangles.Add(ringTop + next);
                triangles.Add(ringBot + i);
                triangles.Add(ringTop + next);
                triangles.Add(ringBot + next);
                triangles.Add(ringBot + i);
            }
        }

        Mesh mesh = new Mesh();
        mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
        mesh.vertices = vertices.ToArray();
        mesh.triangles = triangles.ToArray();
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return mesh;
    }

    // ---- Ear-clipping triangulation ----
    float Area(Vector2[] pts)
    {
        float a = 0;
        for (int p = pts.Length - 1, q = 0; q < pts.Length; p = q++)
            a += pts[p].x * pts[q].y - pts[q].x * pts[p].y;
        return a * 0.5f;
    }

    int[] Triangulate(Vector2[] pts)
    {
        List<int> indices = new List<int>();
        int n = pts.Length;
        if (n < 3) return null;

        List<int> V = new List<int>();
        if (Area(pts) > 0)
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
            if (Snip(pts, u, v, w, nv, V))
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

    bool Snip(Vector2[] pts, int u, int v, int w, int n, List<int> V)
    {
        Vector2 A = pts[V[u]], B = pts[V[v]], C = pts[V[w]];
        if (Mathf.Epsilon > (((B.x - A.x) * (C.y - A.y)) - ((B.y - A.y) * (C.x - A.x))))
            return false;
        for (int p = 0; p < n; p++)
        {
            if (p == u || p == v || p == w) continue;
            if (InsideTriangle(A, B, C, pts[V[p]])) return false;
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
