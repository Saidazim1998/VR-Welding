using System.Collections.Generic;
using UnityEngine;

public class WeldSeamMeshPainter : MonoBehaviour
{
    public enum SpeedQuality { TooSlow, Optimal, TooFast }
    public event System.Action<SpeedQuality> OnSpeedQualityChanged;

    [Header("References")]
    [SerializeField] private Transform electrodeTip;
    [SerializeField] private Material  seamMaterial;
    [SerializeField] private LayerMask surfaceLayer;

    [Header("Hemisphere Shape")]
    [SerializeField] private float radiusWidth  = 0.008f;  // eniga radius (yo'nalishga perpendikulyar)
    [SerializeField] private float radiusLength = 0.005f;  // bo'yiga radius (harakat yo'nalishi)
    [SerializeField] private float radiusHeight = 0.004f;  // balandlik
    [SerializeField] private int   hemiRings    = 8;       // latitude qatlamlari
    [SerializeField] private int   hemiSegments = 16;      // longitude bo'limlari

    [Header("Sampling")]
    [SerializeField] private float minPointDist  = 0.003f;  // har 3mm da bir yarim shar
    [SerializeField] private int   maxHemis      = 500;
    [SerializeField] private float startDelay    = 0.5f;    // elektrod tekkandan keyin kutish vaqti (s)

    [Header("Permission")]
    public bool allowPainting = false;

    [Header("Speed Thresholds (m/s)")]
    [SerializeField] private float speedFast        = 0.080f;
    [SerializeField] private float speedOptimalMin  = 0.050f;

    private GameObject    _go;
    private Mesh          _mesh;
    private List<Vector3> _verts = new List<Vector3>();
    private List<int>     _tris  = new List<int>();
    private List<Vector2> _uvs   = new List<Vector2>();

    private bool         _isWelding;
    private Vector3      _lastPos;
    private Vector3      _lastDir;
    private int          _hemiCount;
    private float        _weldStartTime;
    private Vector3      _speedLastPos;
    private float        _speedLastTime;
    private SpeedQuality _lastQuality = SpeedQuality.TooSlow;

    public int          HemiCount    => _hemiCount;
    public SpeedQuality CurrentSpeed => _lastQuality;

    private void Awake()
    {
        _go = new GameObject("WeldSeamMesh");
        _go.transform.SetParent(null);

        _mesh = new Mesh { name = "WeldSeam" };
        _mesh.MarkDynamic();

        _go.AddComponent<MeshFilter>().mesh = _mesh;
        var mr = _go.AddComponent<MeshRenderer>();
        mr.sharedMaterial    = seamMaterial;
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        mr.receiveShadows    = false;

        _go.SetActive(false);
    }

    public void StartWelding()
    {
        _isWelding     = true;
        _weldStartTime = Time.time;
        _speedLastPos  = electrodeTip.position;
        _speedLastTime = Time.time;

        if (!allowPainting) return;
        FindSurface(electrodeTip.position, out _lastPos, out _);
        _lastDir = electrodeTip.forward;
        _go.SetActive(true);
    }

    public void StopWelding()
    {
        _isWelding = false;
        _lastQuality = SpeedQuality.TooSlow;
    }

    public void ClearSeam()
    {
        _mesh.Clear();
        _verts.Clear();
        _tris.Clear();
        _uvs.Clear();
        _hemiCount = 0;
        _go.SetActive(false);
    }

    private void Update()
    {
        if (!_isWelding) return;

        // Tezlik hisoblash (har doim, painting bo'lmasa ham)
        TrackSpeed();

        if (!allowPainting || _hemiCount >= maxHemis) return;

        // startDelay o'tmaguncha chizishni boshlama
        if (Time.time - _weldStartTime < startDelay) return;

        FindSurface(electrodeTip.position, out Vector3 pos, out _);

        // Birinchi hemisphere — delay tugagandan keyingi birinchi frame
        if (_hemiCount == 0)
        {
            _lastPos = pos;
            AddHemisphere(pos, _lastDir);
            RebuildMesh();
            return;
        }

        if (Vector3.Distance(pos, _lastPos) < minPointDist) return;

        _lastDir = (pos - _lastPos).normalized;
        _lastPos = pos;
        AddHemisphere(pos, _lastDir);
        RebuildMesh();
    }

    private void TrackSpeed()
    {
        float dist = Vector3.Distance(electrodeTip.position, _speedLastPos);
        if (dist < 0.001f) return;

        float dt    = Time.time - _speedLastTime;
        float speed = dt > 0f ? dist / dt : 0f;

        SpeedQuality q = speed > speedFast       ? SpeedQuality.TooFast  :
                         speed >= speedOptimalMin ? SpeedQuality.Optimal  :
                                                    SpeedQuality.TooSlow;
        if (q != _lastQuality)
        {
            _lastQuality = q;
            OnSpeedQualityChanged?.Invoke(q);
        }

        _speedLastPos  = electrodeTip.position;
        _speedLastTime = Time.time;
    }

    private void AddHemisphere(Vector3 center, Vector3 dir)
    {
        FindSurface(center, out center, out Vector3 N);

        // T = harakat yo'nalishi (oval bo'yiga), B = eniga
        Vector3 T = Vector3.ProjectOnPlane(dir, N).normalized;
        if (T.sqrMagnitude < 0.01f)
        {
            T = Vector3.Cross(N, Vector3.right).normalized;
            if (T.sqrMagnitude < 0.01f)
                T = Vector3.Cross(N, Vector3.forward).normalized;
        }
        Vector3 B = Vector3.Cross(N, T).normalized;

        float Rlen = Mathf.Max(radiusLength, 0.0001f); // bo'yiga (T yo'nalishi)
        float Rwid = Mathf.Max(radiusWidth,  0.0001f); // eniga  (B yo'nalishi)
        float Ry   = Mathf.Max(radiusHeight, 0.0001f); // balandlik
        int   rings = hemiRings;
        int   segs  = hemiSegments;

        int baseV  = _verts.Count;
        int topIdx = baseV;

        // Tepa vertex
        _verts.Add(center + N * Ry);
        _uvs.Add(new Vector2(0.5f, 1f));

        // Latitude qatlamlari: ring 1..rings
        for (int r = 1; r <= rings; r++)
        {
            float phi  = (Mathf.PI * 0.5f) * r / rings;
            float y    = Ry * Mathf.Cos(phi);
            float sinP = Mathf.Sin(phi);

            for (int s = 0; s <= segs; s++)
            {
                float theta = 2f * Mathf.PI * s / segs;
                // cos(theta) → T (bo'yiga, Rlen), sin(theta) → B (eniga, Rwid)
                Vector3 v = center
                          + T * (Rlen * sinP * Mathf.Cos(theta))
                          + B * (Rwid * sinP * Mathf.Sin(theta))
                          + N * y;
                _verts.Add(v);
                _uvs.Add(new Vector2((float)s / segs, 1f - (float)r / rings));
            }
        }

        // Triangles: tepa → ring 1 (fan)
        for (int s = 0; s < segs; s++)
        {
            int a = baseV + 1 + s;
            int b = baseV + 1 + s + 1;
            _tris.Add(topIdx); _tris.Add(a); _tris.Add(b);
        }

        // Quads: ring r → ring r+1
        for (int r = 1; r < rings; r++)
        {
            int cur  = baseV + 1 + (r - 1) * (segs + 1);
            int next = baseV + 1 +  r      * (segs + 1);

            for (int s = 0; s < segs; s++)
            {
                int a = cur  + s,     b = cur  + s + 1;
                int c = next + s,     d = next + s + 1;
                _tris.Add(a); _tris.Add(c); _tris.Add(b);
                _tris.Add(b); _tris.Add(c); _tris.Add(d);
            }
        }

        _hemiCount++;
    }

    private void RebuildMesh()
    {
        _mesh.Clear();
        _mesh.SetVertices(_verts);
        _mesh.SetUVs(0, _uvs);
        _mesh.SetTriangles(_tris, 0);
        _mesh.RecalculateNormals();
        _mesh.RecalculateTangents();
        _mesh.RecalculateBounds();
    }

    // Elektrod uchi yaqinidagi eng yaqin yuzani topadi.
    // Masofani pinPos → h.point orqali o'lchaymiz (offset emas) — aniqroq.
    private void FindSurface(Vector3 pinPos, out Vector3 point, out Vector3 normal)
    {
        // Elektrod mahalliy o'qlari ustuvor — dunyo o'qlari faqat fallback
        Vector3[] dirs = {
            -electrodeTip.up,
             electrodeTip.up,
            -electrodeTip.forward,
             electrodeTip.forward,
            -electrodeTip.right,
             electrodeTip.right,
             Vector3.down,
        };

        float   bestDist = float.MaxValue;
        point  = pinPos;
        normal = electrodeTip.up;

        const float offset   = 0.04f;
        const float maxRange = 0.10f;

        foreach (Vector3 dir in dirs)
        {
            Vector3 origin = pinPos - dir * offset;
            if (!Physics.Raycast(origin, dir, out RaycastHit h, maxRange, surfaceLayer))
                continue;

            // pinPos dan h.point gacha haqiqiy masofa — eng muhim o'lchov
            float distToTip = Vector3.Distance(pinPos, h.point);
            if (distToTip < bestDist)
            {
                bestDist = distToTip;
                point    = h.point;
                normal   = h.normal;
            }
        }
    }
}