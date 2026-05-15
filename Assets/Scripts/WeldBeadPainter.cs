using UnityEngine;

public class WeldBeadPainter : MonoBehaviour
{
    public enum SpeedQuality { TooSlow, Optimal, TooFast }
    public event System.Action<SpeedQuality> OnSpeedQualityChanged;

    [Header("References")]
    [SerializeField] private Transform weldingPin;
    [SerializeField] private Material beadMaterial; // Custom/WeldBeadUnlit

    [Header("Bead Size")]
    [SerializeField] private float beadWidth  = 0.012f; // Quad kengligi (m)
    [SerializeField] private float beadHeight = 0.003f; // Quad qalinligi (m)

    [Header("Speed Colors")]
    [SerializeField] private Color colorNormal  = new Color(0.2f, 1f,   0.2f); // yashil
    [SerializeField] private Color colorTooFast = new Color(0.2f, 0.4f, 1f);   // ko'k
    [SerializeField] private Color colorTooSlow = new Color(1f,   0.2f, 0.2f); // qizil

    // m/s chegaralar
    private const float SPEED_FAST        = 0.080f;
    private const float SPEED_OPTIMAL_MIN = 0.050f;
    private const float SPEED_SLOW        = 0.030f;

    private static readonly int ColorStartID = Shader.PropertyToID("_ColorStart");
    private static readonly int ColorEndID   = Shader.PropertyToID("_ColorEnd");

    private GameObject _quad;
    private Material   _matInstance;
    private bool         _isWelding;
    private SpeedQuality _lastQuality = SpeedQuality.TooSlow;
    private Vector3      _startPos;
    private Vector3    _startNormal;   // yuzaning normali
    private Vector3    _lastPos;
    private float      _lastTime;
    private Color      _startColor;

    private void Awake()
    {
        _quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
        _quad.name = "WeldBead";
        Destroy(_quad.GetComponent<MeshCollider>());

        _matInstance = new Material(beadMaterial);
        _quad.GetComponent<MeshRenderer>().sharedMaterial = _matInstance;
        _quad.GetComponent<MeshRenderer>().shadowCastingMode =
            UnityEngine.Rendering.ShadowCastingMode.Off;
        _quad.GetComponent<MeshRenderer>().receiveShadows = false;

        _quad.SetActive(false);
    }

    // --- Public API (WeldMaskController chaqiradi) ---

    public void StartWelding()
    {
        _isWelding   = true;
        _startPos    = weldingPin.position;
        _lastPos     = _startPos;
        _lastTime    = Time.time;
        _startColor  = ColorForSpeed(0f); // boshida "sekin" ko'rinadi

        // Yuzaning normalini raycast bilan topamiz
        _startNormal = FindSurfaceNormal();

        _matInstance.SetColor(ColorStartID, _startColor);
        _matInstance.SetColor(ColorEndID,   _startColor);

        // Dastlab nol uzunlikda joylashtiramiz
        PlaceQuad(_startPos, _startPos, _startColor);
        _quad.SetActive(true);
    }

    public void StopWelding()
    {
        _isWelding = false;
    }

    public void ClearBead()
    {
        _quad.SetActive(false);
    }

    // --- Update ---

    private void Update()
    {
        if (!_isWelding) return;

        Vector3 pos  = weldingPin.position;
        float   dist = Vector3.Distance(pos, _lastPos);
        if (dist < 0.001f) return;

        float dt    = Time.time - _lastTime;
        float speed = dt > 0f ? dist / dt : 0f;
        Color endCol = ColorForSpeed(speed);

        SpeedQuality quality = QualityForSpeed(speed);
        if (quality != _lastQuality)
        {
            _lastQuality = quality;
            OnSpeedQualityChanged?.Invoke(quality);
        }

        _matInstance.SetColor(ColorEndID, endCol);
        PlaceQuad(_startPos, pos, endCol);

        _lastPos  = pos;
        _lastTime = Time.time;
    }

    // --- Quad joylashuvi ---

    private void PlaceQuad(Vector3 from, Vector3 to, Color endCol)
    {
        float   length    = Mathf.Max(Vector3.Distance(from, to), 0.001f);
        Vector3 center    = (from + to) * 0.5f;
        Vector3 direction = (to - from).normalized;

        if (direction.sqrMagnitude < 0.01f)
            direction = _quad.transform.right;

        // Quad yuzaga parallel o'tiriladi: forward = weld yo'nalishi, up = yuzaning normali
        Vector3 normal = _startNormal.sqrMagnitude > 0.1f ? _startNormal : Vector3.up;
        Quaternion rot = Quaternion.LookRotation(direction, normal);

        // Quad default XY tekisligida — 90° buramiz, keyin kenglik/uzunlik
        _quad.transform.SetPositionAndRotation(center, rot * Quaternion.Euler(90f, 0f, 0f));
        _quad.transform.localScale = new Vector3(beadWidth, length, beadHeight);
    }

    // Weld pindan yuzaga raycast
    private Vector3 FindSurfaceNormal()
    {
        Ray ray = new Ray(weldingPin.position + Vector3.up * 0.05f, Vector3.down);
        if (Physics.Raycast(ray, out RaycastHit hit, 0.15f))
            return hit.normal;

        // Vertikal yuzani ham tekshirish (old tomonga)
        ray = new Ray(weldingPin.position + weldingPin.forward * 0.05f, -weldingPin.forward);
        if (Physics.Raycast(ray, out hit, 0.15f))
            return hit.normal;

        return Vector3.up;
    }

    private Color ColorForSpeed(float speed)
    {
        if (speed > SPEED_FAST)         return colorTooFast;
        if (speed >= SPEED_OPTIMAL_MIN) return colorNormal;
        return colorTooSlow;
    }

    private SpeedQuality QualityForSpeed(float speed)
    {
        if (speed > SPEED_FAST)         return SpeedQuality.TooFast;
        if (speed >= SPEED_OPTIMAL_MIN) return SpeedQuality.Optimal;
        return SpeedQuality.TooSlow;
    }
}
