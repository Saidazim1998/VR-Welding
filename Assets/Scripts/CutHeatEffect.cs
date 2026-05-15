using UnityEngine;

// CutHeatEffect — kesilgan yuzani issiq cho'g' bilan ko'rsatadi, keyin sovitadi.
// MetalCutter.cs bu komponentni har bir bo'lakka avtomatik qo'shadi.
public class CutHeatEffect : MonoBehaviour
{
    [Header("Cooling")]
    [Tooltip("To'liq sovish vaqti (sekund)")]
    [SerializeField] private float cooldownDuration = 5f;

    [Header("Glow Light")]
    [SerializeField] private bool  addPointLight    = true;
    [SerializeField] private float lightMaxIntensity = 1.8f;
    [SerializeField] private float lightRange        = 0.55f;

    // ── shader property ──────────────────────────────────────────────────────
    private static readonly int HeatAmountID = Shader.PropertyToID("_HeatAmount");

    // ── state ────────────────────────────────────────────────────────────────
    private Material[] _heatMats;   // faqat HeatGlow materiallar (instanced)
    private Light      _glowLight;
    private float      _elapsed;

    // MetalCutter.cs chaqiradi: cooldown muddatini tashqaridan berish uchun
    public void Init(float duration)
    {
        cooldownDuration = duration;
    }

    void Start()
    {
        // MeshRenderer dan HeatGlow materiallarini topamiz va instance qilamiz
        var mr = GetComponent<MeshRenderer>();
        if (mr == null) { enabled = false; return; }

        // mr.materials → Unity avtomatik instance yaratadi
        Material[] mats = mr.materials;
        bool       any  = false;

        for (int i = 0; i < mats.Length; i++)
        {
            if (mats[i] != null && mats[i].HasProperty(HeatAmountID))
            {
                mats[i].SetFloat(HeatAmountID, 1f);
                any = true;
            }
        }
        mr.materials = mats;

        if (!any) { enabled = false; return; }

        // _heatMats: faqat HeatGlow bo'lganlarni saqlaymiz
        _heatMats = System.Array.FindAll(mr.materials,
            m => m != null && m.HasProperty(HeatAmountID));

        // Point light
        if (addPointLight)
        {
            var go = new GameObject("_HeatGlow");
            go.transform.SetParent(transform, worldPositionStays: false);
            _glowLight           = go.AddComponent<Light>();
            _glowLight.type      = LightType.Point;
            _glowLight.color     = new Color(1f, 0.48f, 0.08f);
            _glowLight.intensity = lightMaxIntensity;
            _glowLight.range     = lightRange;
            _glowLight.shadows   = LightShadows.None; // Quest 2 performance
        }
    }

    void Update()
    {
        _elapsed += Time.deltaTime;
        float t    = Mathf.Clamp01(_elapsed / cooldownDuration);

        // heat: boshlang'ichda tez tushadi (issiq metal tez qorayadi),
        // oxirida sekin (qizil ember uzoq qoladi)
        float heat = Mathf.Pow(1f - t, 0.65f);

        // Shader
        foreach (var mat in _heatMats)
            if (mat != null) mat.SetFloat(HeatAmountID, heat);

        // Light: kvadratik → ko'zni qamashtirmaslik uchun
        if (_glowLight != null)
            _glowLight.intensity = heat * heat * lightMaxIntensity;

        // Sovish tugadi
        if (t >= 1f)
        {
            if (_glowLight != null) Destroy(_glowLight.gameObject);
            enabled = false;
        }
    }
}
