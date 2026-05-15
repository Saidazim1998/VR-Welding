using UnityEngine;
using UnityEngine.UIElements;

public class LevelingUIController : MonoBehaviour
{
    [Header("UI Document")]
    public UIDocument uiDocument;

    [Header("Parametrlar (default)")]
    public float R = 80f;
    public float L = 800f;
    public float W = 900f;
    public int G1 = 20;
    public int G2 = 15;
    public int countsPerRev = 10000;

    // Slider va Label elementlar
    private Slider _diskAngleSlider;
    private Slider _rSlider;
    private Slider _lSlider;
    private Slider _wSlider;

    private Label _diskAngleVal;
    private Label _rVal;
    private Label _lVal;
    private Label _wVal;

    private Label _hVal;
    private Label _pitchVal;
    private Label _rollVal;

    private IntegerField _g1Field;
    private IntegerField _g2Field;

    private Label _totalRatio;
    private Label _motorRot;
    private Label _encCount;

    private Label _pitchMax;
    private Label _rollMax;
    private Label _motorMax;
    private Label _countMax;

    private Label _statusLabel;

    // Hisoblangan qiymatlar (boshqa skriptlardan foydalanish uchun)
    public float CurrentPitch { get; private set; }
    public float CurrentRoll  { get; private set; }
    public float CurrentH     { get; private set; }
    public int   MotorCountLeft  { get; private set; }
    public int   MotorCountRight { get; private set; }

    void OnEnable()
    {
        var root = uiDocument.rootVisualElement;

        // Sliderlar
        _diskAngleSlider = root.Q<Slider>("disk-angle-slider");
        _rSlider         = root.Q<Slider>("r-slider");
        _lSlider         = root.Q<Slider>("l-slider");
        _wSlider         = root.Q<Slider>("w-slider");

        // Slider qiymat labellari
        _diskAngleVal = root.Q<Label>("disk-angle-val");
        _rVal         = root.Q<Label>("r-val");
        _lVal         = root.Q<Label>("l-val");
        _wVal         = root.Q<Label>("w-val");

        // Natija labellari
        _hVal     = root.Q<Label>("h-val");
        _pitchVal = root.Q<Label>("pitch-val");
        _rollVal  = root.Q<Label>("roll-val");

        // Gear fieldlar
        _g1Field = root.Q<IntegerField>("g1-field");
        _g2Field = root.Q<IntegerField>("g2-field");

        // Formula labellari
        _totalRatio = root.Q<Label>("total-ratio");
        _motorRot   = root.Q<Label>("motor-rot");
        _encCount   = root.Q<Label>("enc-count");

        // Max diapazon
        _pitchMax  = root.Q<Label>("pitch-max");
        _rollMax   = root.Q<Label>("roll-max");
        _motorMax  = root.Q<Label>("motor-max");
        _countMax  = root.Q<Label>("count-max");

        _statusLabel = root.Q<Label>("status-label");

        // Default qiymatlar
        _rSlider.value         = R;
        _lSlider.value         = L;
        _wSlider.value         = W;
        _g1Field.value         = G1;
        _g2Field.value         = G2;
        _diskAngleSlider.value = 0f;

        // Eventlar
        _diskAngleSlider.RegisterValueChangedCallback(_ => Recalculate());
        _rSlider.RegisterValueChangedCallback(_ => Recalculate());
        _lSlider.RegisterValueChangedCallback(_ => Recalculate());
        _wSlider.RegisterValueChangedCallback(_ => Recalculate());
        _g1Field.RegisterValueChangedCallback(_ => Recalculate());
        _g2Field.RegisterValueChangedCallback(_ => Recalculate());

        Recalculate();
    }

    void Recalculate()
    {
        float theta = _diskAngleSlider.value;
        R = _rSlider.value;
        L = _lSlider.value;
        W = _wSlider.value;
        G1 = _g1Field.value;
        G2 = _g2Field.value;

        // Slider labellarini yangilash
        _diskAngleVal.text = $"{theta:F0}°";
        _rVal.text         = $"{R:F0} mm";
        _lVal.text         = $"{L:F0} mm";
        _wVal.text         = $"{W:F0} mm";

        // h hisoblash
        float h = R * Mathf.Sin(theta * Mathf.Deg2Rad);

        // Pitch va Roll
        float pitch = Mathf.Atan(Mathf.Abs(h) / L) * Mathf.Rad2Deg * Mathf.Sign(h);
        float roll  = Mathf.Atan(Mathf.Abs(h) / W) * Mathf.Rad2Deg * Mathf.Sign(h);

        // Motor hisob
        int totalRatio    = G1 * G2;
        float motorRotF   = (Mathf.Abs(theta) / 360f) * totalRatio;
        int encCount      = Mathf.RoundToInt(motorRotF * countsPerRev);

        // Public propertylar
        CurrentPitch = pitch;
        CurrentRoll  = roll;
        CurrentH     = h;

        // Encoder count (pitch + roll kombinatsiyasi uchun)
        float thetaL = pitch + roll;
        float thetaR = pitch - roll;
        MotorCountLeft  = AngleToCount(thetaL, totalRatio);
        MotorCountRight = AngleToCount(thetaR, totalRatio);

        // UI yangilash
        _hVal.text     = $"{h:F1}";
        _pitchVal.text = $"{pitch:F2}";
        _rollVal.text  = $"{roll:F2}";

        _totalRatio.text = totalRatio.ToString();
        _motorRot.text   = $"{motorRotF:F1}";
        _encCount.text   = encCount.ToString("N0");

        // Maksimal diapazon (disk 90 gradusda)
        float hMax     = R;
        float pitchMax = Mathf.Atan(hMax / L) * Mathf.Rad2Deg;
        float rollMax  = Mathf.Atan(hMax / W) * Mathf.Rad2Deg;
        float motorMax = (90f / 360f) * totalRatio;
        int   cntMax   = Mathf.RoundToInt(motorMax * countsPerRev);

        _pitchMax.text = $"±{pitchMax:F2}°";
        _rollMax.text  = $"±{rollMax:F2}°";
        _motorMax.text = $"{motorMax:F1} marta";
        _countMax.text = cntMax.ToString("N0");
    }

    int AngleToCount(float angleDeg, int totalRatio)
    {
        angleDeg = Mathf.Clamp(angleDeg, -90f, 90f);
        float motorRot = (angleDeg / 360f) * totalRatio;
        return Mathf.RoundToInt(motorRot * countsPerRev);
    }

    // Boshqa skriptlardan chaqirish uchun
    // Masalan: tankSimulator.GetComponent<LevelingUIController>().SetStatus(true)
    public void SetStatus(bool online)
    {
        if (_statusLabel == null) return;
        if (online)
        {
            _statusLabel.text = "● ONLINE";
            _statusLabel.RemoveFromClassList("status-offline");
            _statusLabel.AddToClassList("status-online");
        }
        else
        {
            _statusLabel.text = "● OFFLINE";
            _statusLabel.RemoveFromClassList("status-online");
            _statusLabel.AddToClassList("status-offline");
        }
    }

    // Tank pitch/roll ni tashqaridan berish (EtherCAT bridge uchun)
    public void SetPitchRoll(float pitchDeg, float rollDeg)
    {
        if (_diskAngleSlider == null) return;

        // Pitch ni disk burchagiga qaytarish (faqat pitch uchun)
        float h = L * Mathf.Tan(pitchDeg * Mathf.Deg2Rad);
        h = Mathf.Clamp(h, -R, R);
        float diskAngle = Mathf.Asin(h / R) * Mathf.Rad2Deg;
        _diskAngleSlider.value = diskAngle;
    }
}
