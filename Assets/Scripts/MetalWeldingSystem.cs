using UnityEngine;

/// <summary>
/// Sahnada bitta bo'lishi kerak.
/// WeldMaskController ning isWelding holatini o'qiydi (layer ga bog'liq emas) —
/// WeldableObject komponenti bo'lgan har qanday metall, qaysi layerda bo'lishidan
/// qat'iy nazar svarka qilinadi.
/// </summary>
public class MetalWeldingSystem : MonoBehaviour
{
    public static MetalWeldingSystem Instance { get; private set; }

    [Header("References")]
    public WeldMaskController   weldMaskController;
    public Transform            weldingPin;
    public AngleWeldMeshBuilder meshBuilder;

    [Header("Detection")]
    [Tooltip("Pin atrofida qancha radiusda WeldableObject axtariladi (m)")]
    public float detectionRadius = 0.03f;

    [Header("Debug")]
    public bool debugLog = true;

    [Header("Completion")]
    [Tooltip("Svarka tugashi uchun kerak bo'lgan minimal yurish masofasi (m)")]
    public float requiredWeldLength = 0.08f;
    [Tooltip("Pointlar orasidagi minimal masofa — jitter filtri")]
    public float minPointSpacing = 0.005f;

    // ── Events ────────────────────────────────────────────────────────
    public event System.Action<WeldableObject, WeldableObject, float> OnWeldProgress;
    public event System.Action<WeldableObject, WeldableObject>        OnWeldComplete;

    // ── State ─────────────────────────────────────────────────────────
    private WeldableObject _targetA;
    private WeldableObject _targetB;
    private float          _weldLength;
    private Vector3        _lastPoint;
    private bool           _wasWelding;

    public WeldableObject ActiveTargetA => _targetA;
    public WeldableObject ActiveTargetB => _targetB;
    public float ActiveProgress =>
        _targetA != null ? Mathf.Clamp01(_weldLength / requiredWeldLength) : 0f;

    // ── Unity ─────────────────────────────────────────────────────────

    void Awake()
    {
        Instance = this;

        // weldingPin berilmagan bo'lsa WeldMaskController dan olamiz
        if (weldingPin == null && weldMaskController != null)
            weldingPin = weldMaskController.weldingPin;
    }

    void Update()
    {
        if (weldingPin == null)
        {
            if (debugLog) Debug.LogError("[MetalWeldingSystem] weldingPin null! Inspector da ulang.");
            return;
        }
        // WeldMaskController ning isWelding holatini reflection o'rniga
        // uning OnWeldStarted/Stopped eventlari orqali emas,
        // balki to'g'ridan o'qiymiz — lekin u private.
        // Shuning uchun pin atrofida WeldableObject borligini o'zimiz tekshiramiz.
        bool pinNearWeldable = IsPinNearAnyWeldable();

        // Start
        if (pinNearWeldable && !_wasWelding)
        {
            _wasWelding = true;
            _lastPoint  = weldingPin.position;
            if (_targetA == null) _weldLength = 0f;
            if (debugLog) Debug.Log("[MetalWeldingSystem] Svarka boshlandi");
        }

        // Stop
        if (!pinNearWeldable && _wasWelding)
        {
            _wasWelding = false;
            if (debugLog) Debug.Log("[MetalWeldingSystem] Svarka to'xtadi");
        }

        if (!pinNearWeldable) return;

        Vector3 pinPos = weldingPin.position;
        float   dist   = Vector3.Distance(pinPos, _lastPoint);
        if (dist < minPointSpacing) return;

        // Ikkita WeldableObject topamiz
        Collider[]     hits = Physics.OverlapSphere(pinPos, detectionRadius);
        WeldableObject a = null, b = null;

        foreach (var col in hits)
        {
            var w = col.GetComponentInParent<WeldableObject>();
            if (w == null)           continue;
            if (a == null)           { a = w; continue; }
            if (w != a && b == null) { b = w; break; }
        }

        if (debugLog && a != null && b == null)
            Debug.Log($"[MetalWeldingSystem] Faqat 1 ta WeldableObject topildi: {a.name} — ikkitasi kerak");

        if (a == null || b == null) return;
        if (a.IsWeldedTo(b))        return;

        if (_targetA == null)
        {
            _targetA = a;
            _targetB = b;
        }
        else
        {
            bool samePair = (_targetA == a && _targetB == b)
                         || (_targetA == b && _targetB == a);
            if (!samePair) return;
        }

        _weldLength += dist;
        _lastPoint   = pinPos;

        float progress = Mathf.Clamp01(_weldLength / requiredWeldLength);
        OnWeldProgress?.Invoke(_targetA, _targetB, progress);

        if (_weldLength >= requiredWeldLength)
            CompleteWeld();
    }

    // ── Helpers ───────────────────────────────────────────────────────

    // Layer filtrsiz — WeldableObject komponenti marker bo'lib xizmat qiladi
    bool IsPinNearAnyWeldable()
    {
        var hits = Physics.OverlapSphere(weldingPin.position, 0.015f);
        if (debugLog && hits.Length == 0)
            Debug.Log($"[MetalWeldingSystem] OverlapSphere hech narsa topmadi. Pin: {weldingPin.position}");

        foreach (var col in hits)
        {
            var w = col.GetComponentInParent<WeldableObject>();
            if (debugLog)
                Debug.Log($"[MetalWeldingSystem] Hit: {col.name} | WeldableObject: {(w != null ? w.name : "YOQ")}");
            if (w != null) return true;
        }
        return false;
    }

    void CompleteWeld()
    {
        var a = _targetA;
        var b = _targetB;
        _targetA    = null;
        _targetB    = null;
        _weldLength = 0f;
        _wasWelding = false;

        a.WeldTo(b);
        meshBuilder?.BuildSeam(a, b);

        OnWeldComplete?.Invoke(a, b);
        Debug.Log($"[MetalWeldingSystem] Welded: {a.name} ↔ {b.name}");
    }
}
