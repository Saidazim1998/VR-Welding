using UnityEngine;
using UnityEngine.UIElements;
using System.Collections.Generic;

public class WeldingResultsUI : MonoBehaviour
{
    [SerializeField] private UIDocument _doc;

    // ── Panel roots ────────────────────────────────────────
    private VisualElement _uiRoot;        // master switch
    private VisualElement _menuRoot;
    private VisualElement _analyticsRoot;

    private Label         _scoreValue;
    private Label         _gradeText;
    private VisualElement _scoreBadge;
    private Label         _weldTime;
    private Label         _distance;
    private Label         _arcCount;
    private Label         _optimalPct;
    private Label         _slowPct;
    private Label         _fastPct;
    private Label         _amperage;
    private Label         _voltage;
    private VisualElement _heatmapBar;

    private static readonly Color ColOptimal = new Color(46/255f,  210/255f,  46/255f);
    private static readonly Color ColTooSlow = new Color(235/255f,  55/255f,  55/255f);
    private static readonly Color ColTooFast = new Color(60/255f,  120/255f, 255/255f);
    private static readonly Color ColNoData  = new Color(50/255f,   50/255f,  50/255f);

    // ── Lifecycle ──────────────────────────────────────────

    private void Start()
    {
        BindUI();
        HideResults();
    }

    // ── Bind ───────────────────────────────────────────────

    private void BindUI()
    {
        if (_doc == null) return;

        var root = _doc.rootVisualElement;
        if (root == null) return;

        // Shared UIDocument — kerakli rootlarni topamiz
        _uiRoot        = root.Q<VisualElement>("ui-root");
        _menuRoot      = root.Q<VisualElement>("menu-root");
        _analyticsRoot = root.Q<VisualElement>("analytics-root");
        if (_analyticsRoot == null)
        {
            Debug.LogError("[WeldingResultsUI] 'analytics-root' topilmadi. MainUI.uxml bog'langanmi?");
            return;
        }

        _scoreValue = root.Q<Label>("score-value");
        _gradeText  = root.Q<Label>("grade-text");
        _scoreBadge = root.Q<VisualElement>("score-badge");
        _weldTime   = root.Q<Label>("weld-time");
        _distance   = root.Q<Label>("distance");
        _arcCount   = root.Q<Label>("arc-count");
        _optimalPct = root.Q<Label>("optimal-pct");
        _slowPct    = root.Q<Label>("slow-pct");
        _fastPct    = root.Q<Label>("fast-pct");
        _amperage   = root.Q<Label>("amperage");
        _voltage    = root.Q<Label>("voltage");
        _heatmapBar = root.Q<VisualElement>("heatmap-bar");

        // analytics-close tugmasi faqat analytics paneli ichida
        var closeBtn = _analyticsRoot.Q<Button>("analytics-close");
        if (closeBtn != null)
        {
            closeBtn.clicked -= HideResults;
            closeBtn.clicked += HideResults;
        }

        var backBtn = _analyticsRoot.Q<Button>("analytics-back");
        if (backBtn != null)
        {
            backBtn.clicked -= GoToMenu;
            backBtn.clicked += GoToMenu;
        }

    }

    // ── Public API ─────────────────────────────────────────

    public void ShowResults(WeldingAnalytics.AnalyticsResult data)
    {
        if (_analyticsRoot == null) BindUI();
        if (_analyticsRoot == null)
        {
            Debug.LogError("[WeldingResultsUI] analytics-root null!");
            return;
        }

        // ui-root ham ko'rinsin (tutorial auto-show holatida ham ishlaydi)
        if (_uiRoot != null) _uiRoot.style.display = DisplayStyle.Flex;
        _analyticsRoot.style.display = DisplayStyle.Flex;

        if (_scoreValue != null) _scoreValue.text = data.score.ToString("F1");
        if (_gradeText  != null) _gradeText.text  = GetGrade(data.score);
        ApplyScoreColor(data.score);

        if (_weldTime   != null) _weldTime.text   = $"{data.totalWeldTime:F1} s";
        if (_distance   != null) _distance.text   = $"{data.totalDistanceMm:F0} mm";
        if (_arcCount   != null) _arcCount.text   = $"{data.arcStartCount} marta";

        if (_optimalPct != null) _optimalPct.text = $"{data.optimalPct:F0}%";
        if (_slowPct    != null) _slowPct.text    = $"{data.slowPct:F0}%";
        if (_fastPct    != null) _fastPct.text    = $"{data.fastPct:F0}%";

        if (_amperage   != null) _amperage.text   = $"{data.amperage:F0} A";
        if (_voltage    != null) _voltage.text    = $"{data.voltage:F1} V";

        if (_heatmapBar != null) BuildHeatmap(data.speedSamples);
    }

    public void HideResults()
    {
        if (_analyticsRoot != null)
            _analyticsRoot.style.display = DisplayStyle.None;
    }

    private void GoToMenu()
    {
        if (_analyticsRoot != null) _analyticsRoot.style.display = DisplayStyle.None;
        if (_menuRoot      != null) _menuRoot     .style.display = DisplayStyle.Flex;
    }

    public void Show()
    {
        if (_analyticsRoot != null)
            _analyticsRoot.style.display = DisplayStyle.Flex;
    }

    // ── Heatmap ────────────────────────────────────────────

    private void BuildHeatmap(List<WeldingAnalytics.SpeedSample> samples)
    {
        _heatmapBar.Clear();

        const int segments = 30;
        var buckets = new int[segments, 3];

        foreach (var s in samples)
        {
            int b = Mathf.Clamp(Mathf.FloorToInt(s.normalizedPos * segments), 0, segments - 1);
            buckets[b, (int)s.quality]++;
        }

        for (int i = 0; i < segments; i++)
        {
            int slow    = buckets[i, (int)WeldSeamMeshPainter.SpeedQuality.TooSlow];
            int optimal = buckets[i, (int)WeldSeamMeshPainter.SpeedQuality.Optimal];
            int fast    = buckets[i, (int)WeldSeamMeshPainter.SpeedQuality.TooFast];

            Color col;
            if (slow + optimal + fast == 0) col = ColNoData;
            else if (optimal >= slow && optimal >= fast) col = ColOptimal;
            else if (slow >= fast) col = ColTooSlow;
            else col = ColTooFast;

            var seg = new VisualElement();
            seg.AddToClassList("heat-seg");
            seg.style.backgroundColor = col;
            _heatmapBar.Add(seg);
        }
    }

    // ── Helpers ────────────────────────────────────────────

    private void ApplyScoreColor(float score)
    {
        Color c = score >= 7f ? ColOptimal
                : score >= 5f ? new Color(1f, 0.76f, 0.08f)
                : ColTooSlow;

        if (_scoreBadge != null)
        {
            _scoreBadge.style.borderTopColor    = c;
            _scoreBadge.style.borderBottomColor = c;
            _scoreBadge.style.borderLeftColor   = c;
            _scoreBadge.style.borderRightColor  = c;
        }
        if (_gradeText != null)
            _gradeText.style.color = c;
    }

    private static string GetGrade(float score)
    {
        if (score >= 9f) return "A'lo";
        if (score >= 7f) return "Yaxshi";
        if (score >= 5f) return "Qoniqarli";
        return "Yomon";
    }
}
