using System;
using UnityEngine;
using Unity.XR.CoreUtils;

/// <summary>
/// Pipe ta'mirlash tutorial — 6 bosqich:
///   0  Trubaga teleport qiling
///   1  Krannikni aylantirib gaz oching
///   2  Gaz chiqayotgan yoriqni toping  (avto-taymer)
///   3  Krannikni yoping
///   4  Yoriqni svarka qiling
///   5  Krannikni ochib tekshiring  →  muvaffaqiyat
/// </summary>
public class PipeRepairTutorialManager : MonoBehaviour, ITutorialProvider
{
    // ── Scene References ───────────────────────────────────
    [Header("Valve (HingeJoint)")]
    [SerializeField] private HingeJoint valve;
    [Tooltip("HingeJoint.angle shu qiymatdan katta bo'lsa — kran ochiq (masalan 160)")]
    [SerializeField] private float valveOpenMin  = 160f;
    [Tooltip("Ochiq holat yuqori chegarasi (masalan 180)")]
    [SerializeField] private float valveOpenMax  = 180f;
    [Tooltip("HingeJoint.angle shu qiymatdan kichik bo'lsa — kran yopiq (masalan -10)")]
    [SerializeField] private float valveCloseMax = -10f;
    [Tooltip("Yopiq holat quyi chegarasi (masalan -90)")]
    [SerializeField] private float valveCloseMin = -90f;

    [Header("Teleport")]
    [Tooltip("Pipe yonidagi teleport nuqtasi (TeleportAnchor yoki oddiy Transform)")]
    [SerializeField] private Transform pipeAnchor;
    [Tooltip("XR Origin / XR Rig Transform")]
    [SerializeField] private Transform xrRig;
    [SerializeField] private float     arrivalRadius = 2f;

    [Header("Welding")]
    [SerializeField] private WeldMaskController  weldController;
    [SerializeField] private WeldSeamMeshPainter seamPainter;
    [Tooltip("Svarka toliq hisoblanganda kerakli hemisphere soni")]
    [SerializeField] private int requiredHemiCount = 20;

    [Header("Settings")]
    [Tooltip("Yoriqni ko'rish uchun avto-taymer (soniya)")]
    [SerializeField] private float crackViewTime = 3f;
    [SerializeField] private bool  manualNext    = true;
    [SerializeField] private bool  autoStart     = false;

    // ── Audio ──────────────────────────────────────────────
    [Header("Audio")]
    [SerializeField] private AudioSource audioSource;
    [SerializeField] private AudioClip[] stepAudioClips;

    // ── ITutorialProvider ──────────────────────────────────
    public event Action<int, string> OnStepStarted;
    public event Action<int, float>  OnStepCompleted;
    public event Action              OnTutorialFinished;

    public int  TotalSteps => Steps.Length - 1;
    public bool ManualNext { get => manualNext; set => manualNext = value; }

    // ── Step texts ─────────────────────────────────────────
    public static readonly string[] Steps =
    {
        "Trubaga yaqin\nteleport nuqtasiga o'ting",
        "Qizil krannikni aylantirib\ngaz oqimini oching",
        "Gaz chiqayotgan\nyoriqni toping",
        "Krannikni yopib\nsvarkaga tayyorlaning",
        "Yoriqni\nsvarka qiling",
        "Krannikni ochib\nsvarkani tekshiring",
        "Qoyil!\nTruba muvaffaqiyatli ta'mirlandi!"
    };

    // ── Internal state ─────────────────────────────────────
    private int   _step;
    private bool  _active;
    private bool  _stepCompleted;

    private float _crackViewTimer;
    private int   _weldCountAtStepStart;

    // ── Lifecycle ──────────────────────────────────────────

    private void Awake()
    {
        if (xrRig == null)
        {
            var xrOrigin = FindObjectOfType<XROrigin>();
            if (xrOrigin != null) xrRig = xrOrigin.transform;
            else if (Camera.main != null) xrRig = Camera.main.transform; // editor fallback
        }
        if (audioSource == null) audioSource = GetComponent<AudioSource>();
        if (audioSource == null) audioSource = gameObject.AddComponent<AudioSource>();
        audioSource.playOnAwake  = false;
        audioSource.spatialBlend = 0f;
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
        _crackViewTimer    = 0f;
        _weldCountAtStepStart = 0;

        if (seamPainter != null) seamPainter.allowPainting = false;

        FireStepStarted();
    }

    public void NextStep()
    {
        if (_stepCompleted && _active) Advance();
    }

    // ── Update ─────────────────────────────────────────────

    private void Update()
    {
        if (!_active || _stepCompleted) return;

        switch (_step)
        {
            // ── 0: Teleport ──────────────────────────────
            case 0:
                if (IsNearPipeAnchor()) CompleteStep();
                break;

            // ── 1: Open valve ────────────────────────────
            case 1:
                if (IsValveOpen()) CompleteStep();
                break;

            // ── 2: See crack (auto-timer) ─────────────────
            case 2:
                _crackViewTimer += Time.deltaTime;
                float viewPct = Mathf.Clamp01(_crackViewTimer / crackViewTime);
                OnStepCompleted?.Invoke(_step, viewPct);
                if (_crackViewTimer >= crackViewTime) CompleteStep();
                break;

            // ── 3: Close valve ────────────────────────────
            case 3:
                if (IsValveClosed()) CompleteStep();
                break;

            // ── 4: Weld the crack ─────────────────────────
            case 4:
                if (seamPainter != null)
                {
                    int   done     = seamPainter.HemiCount - _weldCountAtStepStart;
                    float weldPct  = Mathf.Clamp01((float)done / requiredHemiCount);
                    OnStepCompleted?.Invoke(_step, weldPct);
                    if (done >= requiredHemiCount) CompleteStep();
                }
                break;

            // ── 5: Reopen valve to verify ─────────────────
            case 5:
                if (IsValveOpen()) CompleteStep();
                break;
        }
    }

    // ── Internal ───────────────────────────────────────────

    private void CompleteStep()
    {
        _stepCompleted = true;
        float prog = (float)(_step + 1) / TotalSteps;
        OnStepCompleted?.Invoke(_step, prog);
        if (!manualNext) Advance();
    }

    private void Advance()
    {
        // Step 3 tugasa svarka yoqiladi
        if (_step == 3 && seamPainter != null)
        {
            seamPainter.allowPainting = true;
            _weldCountAtStepStart     = seamPainter.HemiCount;
        }

        _step++;
        _stepCompleted  = false;
        _crackViewTimer = 0f;

        if (_step >= TotalSteps)
        {
            _active = false;
            FireStepStarted();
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
        PlayAudio(idx);
    }

    // ── Helpers ────────────────────────────────────────────

    private bool IsValveOpen()
    {
        if (valve == null) return false;
        float angle = valve.angle;
        return angle >= valveOpenMin && angle <= valveOpenMax;
    }

    private bool IsValveClosed()
    {
        if (valve == null) return false;
        float angle = valve.angle;
        return angle >= valveCloseMin && angle <= valveCloseMax;
    }

    private bool IsNearPipeAnchor()
    {
        if (xrRig == null || pipeAnchor == null) return false;
        float dist = Vector3.Distance(
            new Vector3(xrRig.position.x, 0, xrRig.position.z),
            new Vector3(pipeAnchor.position.x, 0, pipeAnchor.position.z));
        return dist <= arrivalRadius;
    }

    private void PlayAudio(int idx)
    {
        if (audioSource == null) return;
        if (stepAudioClips == null || idx >= stepAudioClips.Length) return;
        var clip = stepAudioClips[idx];
        if (clip == null) return;
        audioSource.Stop();
        audioSource.clip = clip;
        audioSource.Play();
    }

    public void StopStepAudio() => audioSource?.Stop();
}
