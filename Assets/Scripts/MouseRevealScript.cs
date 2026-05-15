using UnityEngine;

[RequireComponent(typeof(SpriteRenderer))]
public class MouseRevealSprite : MonoBehaviour
{
    [Header("Speed Thresholds (units/sec)")]
    public float slowMax = 3f;   // 0 - slowMax    = yashil-sariq
    public float midMax  = 8f;   // slowMax - midMax = ko'k
                                 // midMax+          = qizil

    private SpriteRenderer sr;
    private Texture2D revealTex;
    private Sprite originalSprite;

    private int texWidth;
    private int texHeight;

    private Vector3 lastMouseWorld;
    private float mouseSpeed;

    private Color green = new Color(0.18f, 0.80f, 0.44f, 1f);
    private Color blue  = new Color(0.20f, 0.60f, 1.00f, 1f);
    private Color red   = new Color(1.00f, 0.25f, 0.25f, 1f);

    void Start()
    {
        sr = GetComponent<SpriteRenderer>();
        originalSprite = sr.sprite;

        texWidth  = (int)originalSprite.rect.width;
        texHeight = (int)originalSprite.rect.height;

        revealTex = new Texture2D(texWidth, texHeight, TextureFormat.RGBA32, false);
        revealTex.filterMode = FilterMode.Bilinear;

        // Boshida hammasi transparent
        Color[] pixels = new Color[texWidth * texHeight];
        for (int i = 0; i < pixels.Length; i++)
            pixels[i] = Color.clear;
        revealTex.SetPixels(pixels);
        revealTex.Apply();

        sr.sprite = Sprite.Create(
            revealTex,
            new Rect(0, 0, texWidth, texHeight),
            new Vector2(0.5f, 0.5f),
            originalSprite.pixelsPerUnit
        );

        lastMouseWorld = GetMouseWorld();
    }

    void Update()
    {
        Vector3 mouseWorld = GetMouseWorld();

        // Tezlik hisoblash
        float delta = (mouseWorld - lastMouseWorld).magnitude;
        mouseSpeed = delta / Time.deltaTime;
        lastMouseWorld = mouseWorld;

        // O'sha momentdagi tezlik rangini aniqlash
        Color speedColor = SpeedToColor(mouseSpeed);

        // Mouse X pozitsiyasini texture X ga o'girish
        Bounds bounds = sr.bounds;
        float normalizedX = (mouseWorld.x - bounds.min.x) / bounds.size.x;
        int pixelX = Mathf.RoundToInt(normalizedX * texWidth);

        if (pixelX < 0 || pixelX >= texWidth) return;

        // Faqat o'SHA ustunni, O'SHA rang bilan bo'yash (eski rang saqlanadi)
        for (int y = 0; y < texHeight; y++)
        {
            revealTex.SetPixel(pixelX, y, speedColor);
        }

        revealTex.Apply();
    }

    Color SpeedToColor(float speed)
    {
        if (speed < slowMax)
            return green;
        else if (speed < midMax)
            return blue;
        else
            return red;
    }

    Vector3 GetMouseWorld()
    {
        Vector3 mp = Input.mousePosition;
        mp.z = -Camera.main.transform.position.z;
        return Camera.main.ScreenToWorldPoint(mp);
    }

    public void ResetReveal()
    {
        Color[] pixels = new Color[texWidth * texHeight];
        for (int i = 0; i < pixels.Length; i++)
            pixels[i] = Color.clear;
        revealTex.SetPixels(pixels);
        revealTex.Apply();
    }
}