// MetalCutter — EzySlice based plane-cut
// Requires: EzySlice package + EZYSLICE_ENABLED in Scripting Define Symbols

using System.Collections;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

#if EZYSLICE_ENABLED
using EzySlice;
#endif

[RequireComponent(typeof(WeldMaskController))]
public class MetalCutter : MonoBehaviour
{
    [Header("Cutting Mode")]
    public bool cuttingMode = false;

    [Header("References")]
    [Tooltip("Elektrodning uchi — WeldMaskController.weldingPin bilan bir xil")]
    [SerializeField] private Transform electrodeAttachPoint;
    [SerializeField] private Material  crossSectionMaterial;

    [Header("Layer")]
    [Tooltip("Kesish mumkin bo'lgan metallar ushbu layerda bo'lsin")]
    [SerializeField] private LayerMask cuttableLayer;

    [Header("Cut Feel")]
    [SerializeField] private float separationForce   = 1.5f;
    [SerializeField] private float gravityDelay       = 0.4f;
    [SerializeField] private float minCutLength       = 0.02f;

    [Header("Heat Effect")]
    [Tooltip("CutHeatEffect.cs ga ixtiyoriy — null bo'lsa effekt yo'q")]
    [SerializeField] private bool  enableHeatEffect   = true;
    [SerializeField] private float heatCooldownTime   = 5f;

    // ── state ──────────────────────────────────────────────────────────────
    private WeldMaskController _weldMask;
    private Vector3   _cutStart;
    private Vector3   _cutEnd;
    private Vector3   _surfaceNormal;
    private GameObject _targetRoot; // butun objectni destroy qilamiz
    private GameObject _targetMesh; // EzySlice uchun MeshFilter bor object
    private bool      _recording;

    // ── lifecycle ──────────────────────────────────────────────────────────

    void Awake() => _weldMask = GetComponent<WeldMaskController>();

    void OnEnable()
    {
        _weldMask.OnWeldStarted += OnWeldStart;
        _weldMask.OnWeldStopped += OnWeldStop;
    }

    void OnDisable()
    {
        _weldMask.OnWeldStarted -= OnWeldStart;
        _weldMask.OnWeldStopped -= OnWeldStop;
    }

    void Update()
    {
        if (!cuttingMode || !_recording) return;
        // Har frame da oxirgi pozitsiyani yangilab tur
        _cutEnd = electrodeAttachPoint.position;
    }

    // ── weld events ────────────────────────────────────────────────────────

    void OnWeldStart()
    {
        if (!cuttingMode) return;

        // Cuttable layer da biror object bor-yo'qligini tekshir
        Collider[] hits = Physics.OverlapSphere(electrodeAttachPoint.position, 0.018f, cuttableLayer);
        if (hits.Length == 0) return;

        // Root: layerda bo'lgan eng yuqori ancestor
        _targetRoot = FindCuttableRoot(hits[0].gameObject);
        // Mesh: MeshFilter bor object (root yoki child)
        _targetMesh = FindMeshObject(_targetRoot);

        if (_targetMesh == null)
        {
            Debug.LogWarning($"[MetalCutter] '{_targetRoot.name}' da MeshFilter topilmadi.");
            Reset(); return;
        }

        _cutStart      = electrodeAttachPoint.position;
        _cutEnd        = _cutStart;
        _surfaceNormal = GetSurfaceNormal();
        _recording     = true;

        Debug.Log($"[MetalCutter] Kesish boshlandi → '{_targetRoot.name}'  surfaceNormal={_surfaceNormal:F2}");
    }

    void OnWeldStop()
    {
        if (!cuttingMode || !_recording) { _recording = false; return; }
        _recording = false;

        if (_targetMesh == null) { Reset(); return; }

        float len = Vector3.Distance(_cutStart, _cutEnd);
        Debug.Log($"[MetalCutter] Yo'l uzunligi={len:F3}m  start={_cutStart:F2}  end={_cutEnd:F2}");

        if (len < minCutLength)
        {
            Debug.LogWarning($"[MetalCutter] Yo'l juda qisqa ({len:F3}m < {minCutLength}m). Elektrodni uzoqroq suring.");
            Reset(); return;
        }

        PerformCut();
        Reset();
    }

    // ── cut logic ──────────────────────────────────────────────────────────

    void PerformCut()
    {
        // Kesish tekisligi:
        //   • Elektrodning boshlang'ich va oxirgi nuqtasini o'z ichiga oladi
        //   • Metal yuzasiga perpendikulyar (ichiga kiradi)
        Vector3 lineDir     = (_cutEnd - _cutStart).normalized;
        Vector3 planeNormal = Vector3.Cross(lineDir, _surfaceNormal).normalized;
        Vector3 planePoint  = (_cutStart + _cutEnd) * 0.5f;

        if (planeNormal.sqrMagnitude < 0.01f)
        {
            Debug.LogWarning("[MetalCutter] Tekislik normali hisoblashda xato (yo'l va normal parallel).");
            return;
        }

        Debug.Log($"[MetalCutter] Plane: point={planePoint:F2}  normal={planeNormal:F2}");

#if EZYSLICE_ENABLED
        SlicedHull hull = _targetMesh.Slice(planePoint, planeNormal, crossSectionMaterial);

        if (hull == null)
        {
            Debug.LogWarning("[MetalCutter] EzySlice hull null — tekislik meshdan tashqarida bo'lishi mumkin.");
            return;
        }

        GameObject upper = hull.CreateUpperHull(_targetMesh, crossSectionMaterial);
        GameObject lower = hull.CreateLowerHull(_targetMesh, crossSectionMaterial);

        SetupPiece(upper, applyForce: true,  forceDir: planeNormal);
        SetupPiece(lower, applyForce: false, forceDir: Vector3.zero);

        // Kesim nuqtasida qisqa muddatli cho'g' nuri
        if (enableHeatEffect) SpawnCutLight(planePoint);

        Destroy(_targetRoot);
        Debug.Log("[MetalCutter] Kesim muvaffaqiyatli.");
#else
        Debug.LogWarning("[MetalCutter] EzySlice o'rnatilmagan.\n" +
                         "1) Package Manager → Add from git → https://github.com/LandVr/EzySlice.git\n" +
                         "2) Player Settings → Scripting Define Symbols → EZYSLICE_ENABLED");
#endif
    }

    // ── piece setup ────────────────────────────────────────────────────────

    void SetupPiece(GameObject piece, bool applyForce, Vector3 forceDir)
    {
        if (piece == null) return;

        // Layer — keyingi kesishlarda ham ishlaydi
        int layerIdx = LayerMaskToIndex(cuttableLayer);
        if (layerIdx >= 0) piece.layer = layerIdx;

        // MeshCollider
        MeshFilter mf = piece.GetComponent<MeshFilter>();
        MeshCollider mc = piece.AddComponent<MeshCollider>();
        if (mf != null) mc.sharedMesh = mf.sharedMesh;
        try { mc.convex = true; }
        catch
        {
            Destroy(mc);
            piece.AddComponent<BoxCollider>();
        }

        // Heat glow effekti
        if (enableHeatEffect)
        {
            var heat = piece.AddComponent<CutHeatEffect>();
            heat.Init(heatCooldownTime);
        }

        // Rigidbody — avval kinematic, keyin fizika
        Rigidbody rb = piece.AddComponent<Rigidbody>();
        rb.isKinematic = true;

        // XRGrabInteractable
        var grab = piece.AddComponent<XRGrabInteractable>();
        grab.throwOnDetach = true;

        StartCoroutine(EnablePhysicsAndForce(rb, applyForce, forceDir));
    }

    IEnumerator EnablePhysicsAndForce(Rigidbody rb, bool applyForce, Vector3 forceDir)
    {
        yield return new WaitForSeconds(gravityDelay);
        if (rb == null) yield break;

        rb.isKinematic = false;

        if (applyForce && forceDir.sqrMagnitude > 0.01f)
            rb.AddForce(forceDir * separationForce, ForceMode.Impulse);
    }

    // ── heat light ─────────────────────────────────────────────────────────

    // Kesim nuqtasida qisqa muddatli cho'g' nuri — kesilishni dramatik ko'rsatadi
    void SpawnCutLight(Vector3 worldPos)
    {
        var go    = new GameObject("_CutFlash");
        go.transform.position = worldPos;

        var lt          = go.AddComponent<Light>();
        lt.type         = LightType.Point;
        lt.color        = new Color(1f, 0.55f, 0.1f);
        lt.intensity    = 4f;
        lt.range        = 0.7f;
        lt.shadows      = LightShadows.None;

        StartCoroutine(FadeCutLight(go, lt, duration: 0.8f));
    }

    IEnumerator FadeCutLight(GameObject go, Light lt, float duration)
    {
        float start = lt.intensity;
        float t = 0f;
        while (t < 1f)
        {
            t += Time.deltaTime / duration;
            if (lt != null) lt.intensity = Mathf.Lerp(start, 0f, t);
            yield return null;
        }
        Destroy(go);
    }

    // ── helpers ────────────────────────────────────────────────────────────

    // Surface normal: elektrodni pastga raycast qilib topamiz
    Vector3 GetSurfaceNormal()
    {
        Vector3 origin = electrodeAttachPoint.position + electrodeAttachPoint.up * 0.05f;

        // Avval pastga (gorizontal yuzalar uchun)
        if (Physics.Raycast(origin, Vector3.down, out RaycastHit hit, 0.2f, cuttableLayer))
            return hit.normal;

        // Keyin oldinga (vertikal yuzalar uchun)
        if (Physics.Raycast(origin, electrodeAttachPoint.forward, out hit, 0.2f, cuttableLayer))
            return hit.normal;

        // Eng yaqin Collider ga normal
        Collider[] cols = Physics.OverlapSphere(electrodeAttachPoint.position, 0.03f, cuttableLayer);
        if (cols.Length > 0)
        {
            Vector3 closest = cols[0].ClosestPoint(electrodeAttachPoint.position);
            Vector3 dir = (electrodeAttachPoint.position - closest);
            if (dir.sqrMagnitude > 0.0001f) return dir.normalized;
        }

        return Vector3.up;
    }

    // Layerda bo'lgan eng yuqori ancestor
    GameObject FindCuttableRoot(GameObject from)
    {
        GameObject root = from;
        Transform  t    = from.transform.parent;
        while (t != null)
        {
            if (((1 << t.gameObject.layer) & cuttableLayer.value) != 0)
                root = t.gameObject;
            t = t.parent;
        }
        return root;
    }

    // MeshFilter bor objectni topish (o'zi yoki child)
    static GameObject FindMeshObject(GameObject from)
    {
        MeshFilter mf = from.GetComponent<MeshFilter>();
        if (mf != null) return from;

        foreach (var c in from.GetComponentsInChildren<MeshFilter>(true))
        {
            if (c == null) continue;
            try { if (c.sharedMesh != null) return c.gameObject; }
            catch { continue; }
        }
        return null;
    }

    void Reset()
    {
        _targetRoot = null;
        _targetMesh = null;
    }

    static int LayerMaskToIndex(LayerMask mask)
    {
        for (int i = 0; i < 32; i++)
            if ((mask.value & (1 << i)) != 0) return i;
        return -1;
    }
}
