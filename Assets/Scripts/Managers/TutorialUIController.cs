using System;
using UnityEngine;
using UnityEngine.UIElements;

/// <summary>
/// World-Space UI Toolkit panel.
/// Menu → "Qo'llanma" → tanlov oynasi (Welding / Pipe Repair)
/// Tanlangach shu tutorial boshlanadi.
/// </summary>
public class TutorialUIController : MonoBehaviour
{
    [Header("Providers")]
    [Tooltip("TutorialManager drag qiling (welding)")]
    [SerializeField] private MonoBehaviour weldingProviderMB;
    [Tooltip("PipeRepairTutorialManager drag qiling")]
    [SerializeField] private MonoBehaviour pipeProviderMB;

    [Header("Placement")]
    [SerializeField] private Transform vrCamera;
    [SerializeField] private Transform uiTransform;
    [SerializeField] private float     spawnDistance  = 1.2f;
    [SerializeField] private float     verticalOffset = -0.1f;

    [SerializeField] private UIDocument _doc;

    // ── Resolved providers ─────────────────────────────────
    private ITutorialProvider _weldingProvider;
    private ITutorialProvider _pipeProvider;
    private ITutorialProvider _active;          // hozir ulangan provider

    // ── Panel roots ────────────────────────────────────────
    private VisualElement _uiRoot;
    private VisualElement _menuRoot;
    private VisualElement _tutorialSelectRoot;
    private VisualElement _tutorialRoot;
    private VisualElement _startPanel;
    private VisualElement _tutorialPanel;

    // ── UI Elements ────────────────────────────────────────
    private Label         _startTitle;
    private Label         _startIcon;
    private Label         _startDesc;
    private Label         _stepCounter;
    private Label         _stepInstruction;
    private VisualElement _statusDot;
    private Label         _statusText;
    private VisualElement _progressFill;
    private Button        _nextButton;

    private bool _stepCompleted;
    private int  _currentStep;

    // ── Status xabarlari ───────────────────────────────────
    private static readonly string[] WeldWaitingMsg =
    {
        "O'ng qo'l bilan oling...",
        "Chap qo'l bilan oling...",
        "Elektrodni metallga yaqinlashtiring...",
        "Yoyni 3 soniya ushlab turing...",
        "Tezlikni 50–80 mm/s ga moslang..."
    };

    private static readonly string[] WeldDoneMsg =
    {
        "WeldingPin olindi!",
        "Elektrod olindi!",
        "Yoy yondi!",
        "3 soniya saqlandi!",
        "Optimal tezlik!"
    };

    private static readonly string[] PipeWaitingMsg =
    {
        "Teleport nuqtasiga o'ting...",
        "Krannikni aylantiryapsizmi...",
        "Yoriq qidirilmoqda...",
        "Krannikni yoping...",
        "Svarka qilyapsizmi...",
        "Krannikni oching..."
    };

    private static readonly string[] PipeDoneMsg =
    {
        "Yetib keldingiz!",
        "Gaz oqimi ochildi!",
        "Yoriq topildi!",
        "Kran yopildi!",
        "Svarka bajarildi!",
        "Kran ochildi!"
    };

    private string[] _waitingMsg;
    private string[] _doneMsg;

    // ── Lifecycle ──────────────────────────────────────────

    private void Awake()
    {
        _weldingProvider = weldingProviderMB as ITutorialProvider;
        _pipeProvider    = pipeProviderMB    as ITutorialProvider;

        if (_weldingProvider == null) _weldingProvider = FindObjectOfType<TutorialManager>();
        if (_pipeProvider    == null) _pipeProvider    = FindObjectOfType<PipeRepairTutorialManager>();

        if (vrCamera == null && Camera.main != null)
            vrCamera = Camera.main.transform;
    }

    private void Start()
    {
        BindUI();
        Hide();
    }

    private void OnDestroy()
    {
        Unsubscribe(_active);
    }

    // ── Bind ───────────────────────────────────────────────

    private void BindUI()
    {
        if (_doc == null) return;
        var root = _doc.rootVisualElement;
        if (root == null) return;

        _uiRoot              = root.Q<VisualElement>("ui-root");
        _menuRoot            = root.Q<VisualElement>("menu-root");
        _tutorialSelectRoot  = root.Q<VisualElement>("tutorial-select-root");
        _tutorialRoot        = root.Q<VisualElement>("tutorial-root");
        _startPanel          = root.Q<VisualElement>("start-panel");
        _tutorialPanel       = root.Q<VisualElement>("tutorial-panel");

        _startTitle      = root.Q<Label>("start-title");
        _startIcon       = root.Q<Label>("start-icon");
        _startDesc       = root.Q<Label>("start-desc");
        _stepCounter     = root.Q<Label>("step-counter");
        _stepInstruction = root.Q<Label>("step-instruction");
        _statusDot       = root.Q<VisualElement>("status-dot");
        _statusText      = root.Q<Label>("status-text");
        _progressFill    = root.Q<VisualElement>("progress-fill");
        _nextButton      = root.Q<Button>("next-button");

        if (_nextButton != null)
        {
            _nextButton.clicked -= OnNextClicked;
            _nextButton.clicked += OnNextClicked;
            _nextButton.SetEnabled(false);
        }

        // Tanlov oynasi tugmalari
        var weldBtn    = root.Q<Button>("btn-welding-select");
        var pipeBtn    = root.Q<Button>("btn-pipe-select");
        var selectBack = root.Q<Button>("tut-select-back");

        if (weldBtn    != null) { weldBtn   .clicked -= SelectWelding; weldBtn   .clicked += SelectWelding; }
        if (pipeBtn    != null) { pipeBtn   .clicked -= SelectPipe;    pipeBtn   .clicked += SelectPipe;    }
        if (selectBack != null) { selectBack.clicked -= GoToMenu;      selectBack.clicked += GoToMenu;      }

        // Tutorial start oynasi
        var startBtn  = root.Q<Button>("start-button");
        if (startBtn != null) { startBtn.clicked -= OnStartClicked; startBtn.clicked += OnStartClicked; }

        var backStart = root.Q<Button>("tutorial-back-start");
        var backStep  = root.Q<Button>("tutorial-back-step");
        if (backStart != null) { backStart.clicked -= GoToSelect; backStart.clicked += GoToSelect; }
        if (backStep  != null) { backStep .clicked -= GoToMenu;   backStep .clicked += GoToMenu;   }

        if (_tutorialSelectRoot == null)
            Debug.LogError("[TutorialUIController] 'tutorial-select-root' topilmadi.");
    }

    // ── Public API ─────────────────────────────────────────

    /// MenuController chaqiradi — tanlov oynasini ochadi
    public void Show()
    {
        if (_tutorialSelectRoot == null) return;
        PlaceInFrontOfCamera();
        if (_uiRoot != null) _uiRoot.style.display = DisplayStyle.Flex;
        _tutorialSelectRoot.style.display = DisplayStyle.Flex;
    }

    public void Hide()
    {
        if (_tutorialSelectRoot != null) _tutorialSelectRoot.style.display = DisplayStyle.None;
        if (_tutorialRoot       != null) _tutorialRoot      .style.display = DisplayStyle.None;
    }

    // ── Provider tanlash ───────────────────────────────────

    private void SelectWelding() => ActivateProvider(_weldingProvider, isPipe: false);
    private void SelectPipe()    => ActivateProvider(_pipeProvider,    isPipe: true);

    private void ActivateProvider(ITutorialProvider provider, bool isPipe)
    {
        if (provider == null)
        {
            Debug.LogWarning("[TutorialUIController] Provider null — Inspector da drag qiling.");
            return;
        }

        // Eski providerdan obonik
        Unsubscribe(_active);

        // Yangi provider
        _active      = provider;
        _waitingMsg  = isPipe ? PipeWaitingMsg : WeldWaitingMsg;
        _doneMsg     = isPipe ? PipeDoneMsg    : WeldDoneMsg;

        Subscribe(_active);

        // Start oynasini providerga mos tarzda yangilaymiz
        if (isPipe)
        {
            if (_startIcon  != null) _startIcon .text = "🔩";
            if (_startTitle != null) _startTitle.text = "TRUBA TA'MIRLASH";
            if (_startDesc  != null) _startDesc .text =
                "Trubaga teleport qiling.\n" +
                "Krannikni aylantirib gaz oching.\n" +
                "Yoriqni svarka qiling.\n" +
                "Krannikni qayta ochib tekshiring.";
        }
        else
        {
            if (_startIcon  != null) _startIcon .text = "🔧";
            if (_startTitle != null) _startTitle.text = "VR SVARKA QO'LLANMASI";
            if (_startDesc  != null) _startDesc .text =
                "WeldingPin va elektrodni oling.\n" +
                "Elektrodni metallga yaqinlashtiring.\n" +
                "Yoyni 3 soniya ushlab turing.\n" +
                "Optimal tezlikda (50–80 mm/s) harakatlaning.";
        }

        if (_nextButton != null) _nextButton.SetEnabled(false);

        // Tanlov oynasini yashirib, tutorial start oynasini ochadi
        if (_tutorialSelectRoot != null) _tutorialSelectRoot.style.display = DisplayStyle.None;
        if (_tutorialRoot       != null) _tutorialRoot      .style.display = DisplayStyle.Flex;
        ShowStartScreen();
    }

    // ── Event sub/unsub ────────────────────────────────────

    private void Subscribe(ITutorialProvider p)
    {
        if (p == null) return;
        p.OnStepStarted      += HandleStepStarted;
        p.OnStepCompleted    += HandleStepCompleted;
        p.OnTutorialFinished += HandleFinished;
    }

    private void Unsubscribe(ITutorialProvider p)
    {
        if (p == null) return;
        p.OnStepStarted      -= HandleStepStarted;
        p.OnStepCompleted    -= HandleStepCompleted;
        p.OnTutorialFinished -= HandleFinished;
    }

    // ── Event Handlers ─────────────────────────────────────

    private void HandleStepStarted(int step, string instruction)
    {
        _currentStep   = step;
        _stepCompleted = false;
        if (_nextButton != null) _nextButton.SetEnabled(false);

        bool isComplete = step >= _active.TotalSteps;

        if (isComplete)
        {
            if (_stepCounter != null)
            {
                _stepCounter.text = "✓  TUGADI";
                _stepCounter.AddToClassList("step-counter--complete");
            }
            if (_stepInstruction != null) _stepInstruction.text = instruction;
            SetStatus(done: true, "Tabriklaymiz!");
            SetProgress(1f);
            Invoke(nameof(Hide), 6f);
        }
        else
        {
            if (_stepCounter != null)
            {
                _stepCounter.RemoveFromClassList("step-counter--complete");
                _stepCounter.text = $"{step + 1}  /  {_active.TotalSteps}";
            }
            if (_stepInstruction != null) _stepInstruction.text = instruction;
            SetStatus(done: false,
                (_waitingMsg != null && step < _waitingMsg.Length) ? _waitingMsg[step] : "Kutilmoqda...");
        }
    }

    private void HandleStepCompleted(int step, float progress)
    {
        _stepCompleted = true;
        SetStatus(done: true,
            (_doneMsg != null && step < _doneMsg.Length) ? _doneMsg[step] : "Bajarildi!");
        SetProgress(progress);
        if (_nextButton != null) _nextButton.SetEnabled(true);
    }

    private void HandleFinished() { /* HandleStepStarted(TotalSteps) covers it */ }

    // ── Button Handlers ────────────────────────────────────

    private void OnStartClicked()
    {
        ShowTutorialScreen();
        _active?.StartTutorial();
    }

    private void OnNextClicked()
    {
        if (_stepCompleted) _active?.NextStep();
    }

    // ── Navigation ─────────────────────────────────────────

    private void GoToMenu()
    {
        Hide();
        if (_menuRoot != null) _menuRoot.style.display = DisplayStyle.Flex;
    }

    private void GoToSelect()
    {
        if (_tutorialRoot       != null) _tutorialRoot      .style.display = DisplayStyle.None;
        if (_tutorialSelectRoot != null) _tutorialSelectRoot.style.display = DisplayStyle.Flex;
    }

    // ── Helpers ────────────────────────────────────────────

    private void SetStatus(bool done, string message)
    {
        if (_statusDot != null)
        {
            if (done) { _statusDot.RemoveFromClassList("status-dot--waiting"); _statusDot.AddToClassList("status-dot--done"); }
            else      { _statusDot.RemoveFromClassList("status-dot--done");    _statusDot.AddToClassList("status-dot--waiting"); }
        }
        if (_statusText != null)
        {
            if (done) _statusText.AddToClassList("status-text--done");
            else      _statusText.RemoveFromClassList("status-text--done");
            _statusText.text = message;
        }
    }

    private void SetProgress(float t)
    {
        if (_progressFill != null)
            _progressFill.style.width = new StyleLength(Length.Percent(Mathf.Clamp01(t) * 100f));
    }

    private void ShowStartScreen()
    {
        if (_startPanel    != null) _startPanel   .style.display = DisplayStyle.Flex;
        if (_tutorialPanel != null) _tutorialPanel.style.display = DisplayStyle.None;
    }

    private void ShowTutorialScreen()
    {
        if (_startPanel    != null) _startPanel   .style.display = DisplayStyle.None;
        if (_tutorialPanel != null) _tutorialPanel.style.display = DisplayStyle.Flex;
    }

    // ── Placement ──────────────────────────────────────────

    private void PlaceInFrontOfCamera()
    {
        if (vrCamera == null || uiTransform == null) return;

        Vector3 forward = vrCamera.forward;
        forward.y = 0f;
        if (forward.sqrMagnitude < 0.001f) forward = Vector3.forward;
        forward.Normalize();

        uiTransform.position = vrCamera.position + forward * spawnDistance + Vector3.up * verticalOffset;
        uiTransform.rotation = Quaternion.LookRotation(forward);
    }
}
