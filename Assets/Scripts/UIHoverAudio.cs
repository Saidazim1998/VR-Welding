using UnityEngine;
using UnityEngine.UIElements;

/// <summary>
/// UIDocument dagi barcha Button larга hover (PointerEnter) sound ulaydi.
/// MainUI GameObject ga add qiling, UIDocument va hoverClip drag qiling.
/// </summary>
public class UIHoverAudio : MonoBehaviour
{
    [SerializeField] private UIDocument  _doc;
    [SerializeField] private AudioClip   hoverClip;
    [SerializeField] private AudioSource audioSource;

    private void Awake()
    {
        if (audioSource == null) audioSource = GetComponent<AudioSource>();
        if (audioSource == null) audioSource = gameObject.AddComponent<AudioSource>();
        audioSource.playOnAwake  = false;
        audioSource.spatialBlend = 0f;   // 2D UI ovozi
    }

    private void Start()
    {
        if (_doc == null) { Debug.LogWarning("[UIHoverAudio] _doc null!"); return; }

        // Visual tree tayyor bo'lishini kutamiz
        _doc.rootVisualElement.RegisterCallback<GeometryChangedEvent>(OnReady);
    }

    private void OnReady(GeometryChangedEvent _)
    {
        _doc.rootVisualElement.UnregisterCallback<GeometryChangedEvent>(OnReady);
        RegisterAll(_doc.rootVisualElement);
    }

    private void RegisterAll(VisualElement root)
    {
        root.Query<Button>().ForEach(btn =>
        {
            btn.RegisterCallback<PointerEnterEvent>(_ => PlayHover(), TrickleDown.TrickleDown);
        });
    }

    private void PlayHover()
    {
        if (audioSource == null || hoverClip == null) return;
        audioSource.PlayOneShot(hoverClip);
    }
}
