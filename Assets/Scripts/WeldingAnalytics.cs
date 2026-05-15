using UnityEngine;
using System.Collections.Generic;

public class WeldingAnalytics : MonoBehaviour
{
    // ── Structs ────────────────────────────────────────────
    public struct SpeedSample
    {
        public float normalizedPos;
        public WeldSeamMeshPainter.SpeedQuality quality;
    }

    public struct AnalyticsResult
    {
        public float totalWeldTime;
        public float totalDistanceMm;
        public int   arcStartCount;
        public float optimalPct;
        public float slowPct;
        public float fastPct;
        public float score;          // 0 – 10
        public float amperage;
        public float voltage;
        public List<SpeedSample> speedSamples;
    }

    // ── Inspector ──────────────────────────────────────────
    [Header("References")]
    [SerializeField] private WeldMaskController  weldController;
    [SerializeField] private WeldSeamMeshPainter seamPainter;
    [SerializeField] private WeldingResultsUI    resultsUI;

    [Header("Machine Parameters")]
    [SerializeField] private float amperage = 120f;
    [SerializeField] private float voltage  = 22f;

    [Header("Heatmap Settings")]
    [SerializeField] private float targetWeldLengthMm = 300f;
    [SerializeField] private float sampleIntervalMm   = 10f;

    // ── Session state ──────────────────────────────────────
    private int   _arcStartCount;
    private float _arcSessionStart;
    private float _totalWeldTime;
    private float _totalDistanceMm;
    private float _distanceSinceLastSample;
    private Vector3 _lastPinPos;
    private bool  _isWelding;

    private WeldSeamMeshPainter.SpeedQuality _currentQuality = WeldSeamMeshPainter.SpeedQuality.TooSlow;
    private readonly List<SpeedSample> _speedSamples = new List<SpeedSample>();

    // ── Lifecycle ──────────────────────────────────────────
    private void Awake()
    {
        if (weldController == null) weldController = FindObjectOfType<WeldMaskController>();
        if (seamPainter    == null) seamPainter    = FindObjectOfType<WeldSeamMeshPainter>();
        if (resultsUI      == null) resultsUI      = FindObjectOfType<WeldingResultsUI>();
    }

    private void OnEnable()
    {
        if (weldController != null)
        {
            weldController.OnWeldStarted += HandleWeldStart;
            weldController.OnWeldStopped += HandleWeldStop;
        }
        if (seamPainter != null)
            seamPainter.OnSpeedQualityChanged += HandleQuality;
    }

    private void OnDisable()
    {
        if (weldController != null)
        {
            weldController.OnWeldStarted -= HandleWeldStart;
            weldController.OnWeldStopped -= HandleWeldStop;
        }
        if (seamPainter != null)
            seamPainter.OnSpeedQualityChanged -= HandleQuality;
    }

    // ── Weld events ────────────────────────────────────────
    private void HandleWeldStart()
    {
        _isWelding               = true;
        _arcStartCount++;
        _arcSessionStart         = Time.time;
        _lastPinPos              = weldController.weldingPin.position;
        _distanceSinceLastSample = 0f;
    }

    private void HandleWeldStop()
    {
        _isWelding      = false;
        _totalWeldTime += Time.time - _arcSessionStart;
    }

    private void HandleQuality(WeldSeamMeshPainter.SpeedQuality q)
    {
        _currentQuality = q;
    }

    // ── Update ─────────────────────────────────────────────
    private void Update()
    {
        if (!_isWelding) return;

        float dist = Vector3.Distance(weldController.weldingPin.position, _lastPinPos);
        if (dist < 0.001f) return;

        float distMm = dist * 1000f;
        _totalDistanceMm         += distMm;
        _distanceSinceLastSample += distMm;
        _lastPinPos = weldController.weldingPin.position;

        if (_distanceSinceLastSample >= sampleIntervalMm)
        {
            _speedSamples.Add(new SpeedSample
            {
                normalizedPos = Mathf.Clamp01(_totalDistanceMm / targetWeldLengthMm),
                quality       = _currentQuality
            });
            _distanceSinceLastSample = 0f;
        }
    }

    // ── Public API ─────────────────────────────────────────
    public void ShowResults()
    {
        if (_isWelding) HandleWeldStop();
        resultsUI?.ShowResults(BuildResult());
    }

    public void ResetSession()
    {
        _arcStartCount           = 0;
        _totalWeldTime           = 0f;
        _totalDistanceMm         = 0f;
        _distanceSinceLastSample = 0f;
        _isWelding               = false;
        _speedSamples.Clear();
        resultsUI?.HideResults();
    }

    // ── Internal ───────────────────────────────────────────
    private AnalyticsResult BuildResult()
    {
        int optCount = 0, slowCount = 0, fastCount = 0;
        foreach (var s in _speedSamples)
        {
            switch (s.quality)
            {
                case WeldSeamMeshPainter.SpeedQuality.Optimal: optCount++;  break;
                case WeldSeamMeshPainter.SpeedQuality.TooSlow: slowCount++; break;
                case WeldSeamMeshPainter.SpeedQuality.TooFast: fastCount++; break;
            }
        }

        int total     = optCount + slowCount + fastCount;
        float optPct  = total > 0 ? optCount  * 100f / total : 0f;
        float slowPct = total > 0 ? slowCount * 100f / total : 0f;
        float fastPct = total > 0 ? fastCount * 100f / total : 0f;

        float qualityScore   = Mathf.Sqrt(optPct / 100f) * 10f;
        float maxPenalty     = qualityScore * 0.4f;
        float restartPenalty = Mathf.Min((_arcStartCount - 1) * 0.5f, maxPenalty);
        float score = Mathf.Clamp(qualityScore - restartPenalty, 0f, 10f);

        return new AnalyticsResult
        {
            totalWeldTime   = _totalWeldTime,
            totalDistanceMm = _totalDistanceMm,
            arcStartCount   = _arcStartCount,
            optimalPct      = optPct,
            slowPct         = slowPct,
            fastPct         = fastPct,
            score           = score,
            amperage        = amperage,
            voltage         = voltage,
            speedSamples    = new List<SpeedSample>(_speedSamples)
        };
    }
}
