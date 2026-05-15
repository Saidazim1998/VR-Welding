using UnityEngine;

/// <summary>
/// Arc modelini N ta teng bo'limga ajratadi.
/// Svarka paytida elektrod qaysi bo'lim ustida bo'lsa, o'sha bo'lim "welded" deb belgilanadi.
/// Har bo'lim uchun alohida smoke particle boshqariladi.
/// </summary>
public class ArcSectionTracker : MonoBehaviour
{
    [Header("Arc Definition")]
    [Tooltip("Arc markazi (odatda arc modelning o'zi yoki uning pivot)")]
    public Transform arcCenter;
    [Tooltip("Arc radiusi — markazdan tepa yuzagacha masofa (m)")]
    public float arcRadius = 0.15f;
    [Tooltip("Arc boshlanish burchagi (degrees, lokal X-Z tekislikda)")]
    public float arcStartAngle = 0f;
    [Tooltip("Arc tugash burchagi (degrees)")]
    public float arcEndAngle   = 180f;
    [Tooltip("Arc yo'nalishi: arc qaysi tekislikda yotadi (lokal up = arc normali)")]
    public Vector3 arcAxisLocal = Vector3.up;

    [Header("Sections")]
    [Tooltip("Bo'limlar soni")]
    public int sectionCount = 6;
    [Tooltip("Elektrod tip shu radiusda bo'lsa — bo'lim welded deb hisoblanadi")]
    public float detectionRadius = 0.05f;

    [Header("Per-Section Smoke Particles")]
    [Tooltip("Har bo'lim uchun 1 ta ParticleSystem (sectionCount ga teng bo'lsin)")]
    public ParticleSystem[] sectionSmokes;

    [Header("References")]
    public Transform        electrodeTip;
    public WeldMaskController weldController;

    [Header("Master Switch")]
    [Tooltip("false → barcha smoke lar to'xtaydi; true → weld qilinmagan bo'limlar yana o'ynaydi")]
    public bool smokesActive = true;

    [Header("Hinge Control")]
    [Tooltip("Hinge Joint burchagi asosida smokesActive boshqariladi")]
    public HingeJoint hingeJoint;

    public AudioSource smokeSound;

    // ── State ─────────────────────────────────────────────
    private bool[]    _welded;
    private Vector3[] _sectionCenters; // world space
    private bool      _lastSmokesActive = true;

    // ── Gizmo colors
    private static readonly Color COL_UNWELDED = new Color(1f, 0.3f, 0.3f, 0.7f);
    private static readonly Color COL_WELDED   = new Color(0.3f, 1f, 0.3f, 0.7f);

    // ── Unity ─────────────────────────────────────────────

    void Awake()
    {
        _welded        = new bool[sectionCount];
        _sectionCenters = new Vector3[sectionCount];

        if (weldController == null)
            weldController = FindObjectOfType<WeldMaskController>();
        if (electrodeTip == null && weldController != null)
            electrodeTip = weldController.weldingPin;
    }

    void Start()
    {
        RebuildSectionCenters();
        UpdateSmokes();
    }

    void Update()
    {
        // Hinge — har doim ishlaydi, welding ga bog'liq emas
        if (hingeJoint != null)
        {
            float angle = hingeJoint.angle;
            if (angle > 170f && angle < 180f)
                smokesActive = true;
            else if (angle > -90f && angle < -80f)
                smokesActive = false;
        }

        // smokesActive o'zgarganda react qil
        if (smokesActive != _lastSmokesActive)
        {
            _lastSmokesActive = smokesActive;
            UpdateSmokes();
        }

        // Weld detection — faqat svarka paytida
        if (electrodeTip == null) return;
        if (weldController == null || !weldController.IsWelding) return;

        RebuildSectionCenters();

        bool anyChange = false;
        for (int i = 0; i < sectionCount; i++)
        {
            if (_welded[i]) continue;

            float dist = Vector3.Distance(electrodeTip.position, _sectionCenters[i]);
            if (dist <= detectionRadius)
            {
                _welded[i] = true;
                anyChange  = true;
            }
        }

        if (anyChange) UpdateSmokes();
    }

    // ── Public API ────────────────────────────────────────

    /// <summary>Barcha bo'limlar weld qilinganmi?</summary>
    public bool IsFullyWelded()
    {
        foreach (var w in _welded)
            if (!w) return false;
        return true;
    }

    /// <summary>Necha foiz weld qilingan (0..1).</summary>
    public float WeldProgress()
    {
        int count = 0;
        foreach (var w in _welded) if (w) count++;
        return sectionCount > 0 ? (float)count / sectionCount : 0f;
    }

    /// <summary>Barcha bo'limlarni reset qiladi.</summary>
    public void ResetSections()
    {
        for (int i = 0; i < sectionCount; i++) _welded[i] = false;
        UpdateSmokes();
    }

    // ── Internal ─────────────────────────────────────────

    void RebuildSectionCenters()
    {
        if (arcCenter == null) arcCenter = transform;

        float totalAngle = arcEndAngle - arcStartAngle;
        float step       = totalAngle / sectionCount;

        // Arc tekisligini lokal o'qdan world space ga o'tkazamiz
        Vector3 axisW  = arcCenter.TransformDirection(arcAxisLocal).normalized;
        // Arc tekisligida radius yo'nalishi uchun perpendikulyar vektor
        Vector3 perpW  = Vector3.Cross(axisW, Vector3.up);
        if (perpW.sqrMagnitude < 0.01f)
            perpW = Vector3.Cross(axisW, Vector3.forward);
        perpW = perpW.normalized;

        for (int i = 0; i < sectionCount; i++)
        {
            float angle  = arcStartAngle + step * (i + 0.5f); // bo'lim markazi
            float rad    = angle * Mathf.Deg2Rad;

            // perpW atrofida axisW o'qi bo'yicha aylantirish
            Vector3 dir  = Quaternion.AngleAxis(angle, axisW) * perpW;
            _sectionCenters[i] = arcCenter.position + dir * arcRadius;
        }
    }

    void UpdateSmokes()
    {
        if (sectionSmokes == null) return;

        for (int i = 0; i < sectionCount; i++)
        {
            if (i >= sectionSmokes.Length || sectionSmokes[i] == null) continue;

            bool shouldPlay = smokesActive && !_welded[i];

            if (shouldPlay && !sectionSmokes[i].isPlaying)
            {
                sectionSmokes[i].Play();
                smokeSound.Play();
            }
            else if (!shouldPlay && sectionSmokes[i].isPlaying)
            {
                sectionSmokes[i].Stop();
                smokeSound.Stop();
            }
        }
    }

    // ── Editor Gizmos ────────────────────────────────────

    void OnDrawGizmos()
    {
        if (sectionCount <= 0) return;

        if (_sectionCenters == null || _sectionCenters.Length != sectionCount)
            _sectionCenters = new Vector3[sectionCount];

        RebuildSectionCenters();

        for (int i = 0; i < sectionCount; i++)
        {
            Gizmos.color = (_welded != null && i < _welded.Length && _welded[i])
                           ? COL_WELDED : COL_UNWELDED;
            Gizmos.DrawSphere(_sectionCenters[i], detectionRadius * 0.5f);
            if (arcCenter != null)
                Gizmos.DrawLine(arcCenter.position, _sectionCenters[i]);
        }
    }
}
