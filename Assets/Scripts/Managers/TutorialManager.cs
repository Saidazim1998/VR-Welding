using System;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

public class TutorialManager : MonoBehaviour, ITutorialProvider
{
    [Header("References")]
    [SerializeField] private XRGrabInteractable  weldingPin;
    [SerializeField] private XRGrabInteractable  weldStick;
    [SerializeField] private WeldMaskController  weldController;
    [SerializeField] private WeldingAnalytics    analytics;
    [SerializeField] private WeldSeamMeshPainter seamPainter;

    [Header("Audio")]
    [SerializeField] private AudioSource audioSource;
    [SerializeField] private AudioClip[] stepAudioClips;   // Steps[] bilan bir xil tartib (6 ta)

    [Header("Tutorial Arrows")]
    [SerializeField] private GameObject weldPinArrow;
    [SerializeField] private GameObject electrodeArrow;
    [SerializeField] private GameObject weldingPinHighlight;

    [Header("Settings")]
    [SerializeField] private bool  autoStart         = false;
    [SerializeField] private bool  manualNext         = true;
    [SerializeField] private float arcHoldRequired   = 3f;
    [SerializeField] private int   requiredHemiCount = 20;    // step 4 uchun kerakli hemisphere soni

    // ── Public Events (TutorialUIController ulaydi) ────────
    public event Action<int, string> OnStepStarted;    // step, instruction
    public event Action<int, float>  OnStepCompleted;  // step, progress 0..1
    public event Action              OnTutorialFinished;

    public int  TotalSteps => Steps.Length - 1; // oxirgi = "Barakalla!" xabari
    public bool ManualNext { get => manualNext; set => manualNext = value; }

    // ── Step Texts ─────────────────────────────────────────
    public static readonly string[] Steps =
    {
        "Payvandlash dastasini o'ng qo'lingiz\nbilan oling",
        "Elektrodni chap qo'lingiz\nbilan oling",
        "Elektrodni metallga\nyaqinlashtiring",
        "Svarka yoyini yoqib,\n3 soniya ushlab turing",
        "Seam bo'ylab siljib,\nsvarka izini chizing",
        "Qoyil!\nSvarka muvaffaqiyatli bajarildi!"
    };

    // ── State ──────────────────────────────────────────────
    private int   _step;
    private bool  _active;
    private bool  _stepCompleted;

    private bool  _pinGrabbed;
    private bool  _stickGrabbed;
    private bool  _isArcOn;
    private float _arcContinuousTime;
    private bool  _optimalAchieved;
    private int   _hemiCountAtStepStart;

    // ── Lifecycle ──────────────────────────────────────────
    private void Awake()
    {
        if (weldController == null) weldController = FindObjectOfType<WeldMaskController>();
        if (analytics      == null) analytics      = FindObjectOfType<WeldingAnalytics>();
        if (seamPainter    == null) seamPainter    = FindObjectOfType<WeldSeamMeshPainter>();

        if (audioSource == null) audioSource = GetComponent<AudioSource>();
        if (audioSource == null) audioSource = gameObject.AddComponent<AudioSource>();
        audioSource.playOnAwake = false;
        audioSource.spatialBlend = 0f;   // 2D — UI ovozi
    }

    private void OnEnable()
    {
        if (weldingPin != null) weldingPin.selectEntered.AddListener(_ => _pinGrabbed  = true);
        if (weldStick  != null) weldStick.selectEntered.AddListener(_ => _stickGrabbed = true);

        if (weldController != null)
        {
            weldController.OnWeldStarted += OnArcOn;
            weldController.OnWeldStopped += OnArcOff;
        }
        if (seamPainter != null)
            seamPainter.OnSpeedQualityChanged += OnQuality;
    }

    private void OnDisable()
    {
        if (weldController != null)
        {
            weldController.OnWeldStarted -= OnArcOn;
            weldController.OnWeldStopped -= OnArcOff;
        }
        if (seamPainter != null)
            seamPainter.OnSpeedQualityChanged -= OnQuality;
    }

    private void Start()
    {
        if (autoStart) StartTutorial();
    }

    // ── Public API ─────────────────────────────────────────
    public void StartTutorial()
    {
        _step              = 0;
        _active            = true;
        _stepCompleted     = false;
        _pinGrabbed        = false;
        _stickGrabbed      = false;
        _isArcOn           = false;
        _arcContinuousTime = 0f;
        _optimalAchieved   = false;
        FireStepStarted();
    }

    /// UI controller "Next" tugmasi bosganida chaqiradi
    public void NextStep()
    {
        if (_stepCompleted && _active)
            Advance();
    }

    // ── Update ─────────────────────────────────────────────
    private void Update()
    {
        if (!_active || _stepCompleted) return;

        switch (_step)
        {
            case 0: if (_pinGrabbed)   CompleteStep(); break;
            case 1: if (_stickGrabbed) CompleteStep(); break;
            case 2: if (_isArcOn)      CompleteStep(); break;
            case 3:
                if (_isArcOn)
                {
                    _arcContinuousTime += Time.deltaTime;
                    if (_arcContinuousTime >= arcHoldRequired) CompleteStep();
                }
                break;
            case 4:
                if (seamPainter != null)
                {
                    int painted = seamPainter.HemiCount - _hemiCountAtStepStart;
                    float progress = Mathf.Clamp01((float)painted / requiredHemiCount);
                    OnStepCompleted?.Invoke(_step, progress);
                    if (painted >= requiredHemiCount) CompleteStep();
                }
                else
                {
                    if (_optimalAchieved) CompleteStep();
                }
                break;
        }
    }

    // ── Internal ───────────────────────────────────────────
    private void CompleteStep()
    {
        _stepCompleted = true;
        UpdateArrows();
        float progress = (float)(_step + 1) / TotalSteps;
        OnStepCompleted?.Invoke(_step, progress);

        if (!manualNext)
            Advance();
    }

    private void Advance()
    {
        // Step 3 tugaganda painting yoqiladi
        if (_step == 3 && seamPainter != null)
        {
            seamPainter.allowPainting  = true;
            _hemiCountAtStepStart      = seamPainter.HemiCount;
        }

        _step++;
        _stepCompleted     = false;
        _arcContinuousTime = 0f;

        if (_step >= TotalSteps)
        {
            _active = false;
            FireStepStarted();
            analytics?.ShowResults();
            OnTutorialFinished?.Invoke();
        }
        else
        {
            FireStepStarted();
        }
    }

    private void FireStepStarted()
    {
        int idx = Mathf.Min(_step, Steps.Length - 1);
        OnStepStarted?.Invoke(_step, Steps[idx]);
        PlayStepAudio(idx);
        UpdateArrows();
    }

    private void UpdateArrows()
    {
        if (weldPinArrow       != null) weldPinArrow.SetActive(_step == 0 && !_stepCompleted);
        if (electrodeArrow     != null) electrodeArrow.SetActive(_step == 1 && !_stepCompleted);
        if (weldingPinHighlight != null) weldingPinHighlight.SetActive(_step == 2 && !_stepCompleted);
    }

    private void PlayStepAudio(int idx)
    {
        if (audioSource == null) return;
        if (stepAudioClips == null || idx >= stepAudioClips.Length) return;
        var clip = stepAudioClips[idx];
        if (clip == null) return;

        audioSource.Stop();
        audioSource.clip = clip;
        audioSource.Play();
    }

    /// Davom etayotgan audio gapni to'xtatadi (masalan, foydalanuvchi tezroq o'tganda)
    public void StopStepAudio() => audioSource?.Stop();

    // ── Arc / Quality Event Handlers ───────────────────────
    private void OnArcOn()
    {
        _isArcOn           = true;
        _arcContinuousTime = 0f;
    }

    private void OnArcOff()
    {
        _isArcOn           = false;
        _arcContinuousTime = 0f;
    }

    private void OnQuality(WeldSeamMeshPainter.SpeedQuality q)
    {
        if (q == WeldSeamMeshPainter.SpeedQuality.Optimal)
            _optimalAchieved = true;
    }
}
