using UnityEngine;

public class WeldingArcController : MonoBehaviour
{
    [Header("Arc Visual Components")]
    [SerializeField] private Light arcLight;
    [SerializeField] private GameObject arcGlow; // ArcGlow quad

    [Header("Arc Settings")]
    [SerializeField] private float maxArcIntensity = 3f;
    [SerializeField] private float flickerSpeed = 30f;
    [SerializeField] private float flickerAmount = 0.4f;

    [Header("Glow Settings")]
    [SerializeField] private float minGlowScale = 0.04f;
    [SerializeField] private float maxGlowScale = 0.07f;

    private bool _isWelding;

    private void Awake()
    {

        if (arcLight == null)
            arcLight = GetComponent<Light>();

        // Light sibling yoki parent ichida bo'lishi mumkin
        if (arcLight == null && transform.parent != null)
            arcLight = transform.parent.GetComponentInChildren<Light>();

        if (arcGlow == null)
        {
            Transform t = transform.Find("ArcGlow");
            if (t != null) arcGlow = t.gameObject;
        }


        if (arcLight != null)
            arcLight.enabled = false;

        if (arcGlow != null)
            arcGlow.SetActive(false);
    }

    private void Update()
    {
        if (!_isWelding) return;

        float flicker = Mathf.Sin(Time.time * flickerSpeed) * flickerAmount;
        float noise = Mathf.PerlinNoise(Time.time * 20f, 0f) * 0.3f;

        // Light flicker
        arcLight.intensity = maxArcIntensity + flicker + noise;

        

        // Glow pulsatsiyasi
        if (arcGlow != null)
        {
            float glowSize = Mathf.Lerp(minGlowScale, maxGlowScale,
                (flicker + noise + flickerAmount) / (flickerAmount * 2f + 0.3f));
            arcGlow.transform.localScale = Vector3.one * glowSize;
        }
    }

    public void OnWeldingStart()
    {
        _isWelding = true;


        if (arcLight != null)
        {
            arcLight.enabled = true;
            arcLight.intensity = maxArcIntensity;
        }

        if (arcGlow != null) arcGlow.SetActive(true);
    }

    public void OnWeldingStop()
    {
        _isWelding = false;


        if (arcLight != null)
        {
            arcLight.enabled = false;
            arcLight.intensity = 0f;
        }

        if (arcGlow != null) arcGlow.SetActive(false);
    }

}
