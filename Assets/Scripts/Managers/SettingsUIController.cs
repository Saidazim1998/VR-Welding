using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;
using UnityEngine.XR;

public class SettingsUIController : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private TutorialManager tutorialManager;
    [SerializeField] private AudioSource[]   managedAudioSources;

    [Header("Placement")]
    [SerializeField] private Transform vrCamera;
    [SerializeField] private Transform uiTransform;   // MainUI GameObjectning Transform
    [SerializeField] private float     spawnDistance  = 1.2f;
    [SerializeField] private float     verticalOffset = -0.1f;

    [SerializeField] private UIDocument _doc;

    // ── State ──────────────────────────────────────────────
    private bool _audioEnabled = true;
    private bool _manualNext   = true;

    private VisualElement _uiRoot;
    private VisualElement _menuRoot;
    private VisualElement _settingsRoot;
    private VisualElement _audioToggle;
    private VisualElement _manualToggle;
    private Button        _restartButton;
    private Button        _closeButton;

    // ── Lifecycle ──────────────────────────────────────────

    private void Awake()
    {
        if (tutorialManager == null) tutorialManager = FindObjectOfType<TutorialManager>();
        if (vrCamera == null && Camera.main != null) vrCamera = Camera.main.transform;
    }

    private void Start()
    {
        if (tutorialManager != null)
            _manualNext = tutorialManager.ManualNext;

        BindUI();
        Hide();
        RefreshToggles();
    }

    // ── Bind ───────────────────────────────────────────────

    private void BindUI()
    {
        if (_doc == null) return;

        var root = _doc.rootVisualElement;
        if (root == null) return;

        _uiRoot       = root.Q<VisualElement>("ui-root");
        _menuRoot     = root.Q<VisualElement>("menu-root");
        _settingsRoot = root.Q<VisualElement>("settings-root");
        if (_settingsRoot == null)
        {
            Debug.LogError("[SettingsUIController] 'settings-root' topilmadi. MainUI.uxml bog'langanmi?");
            return;
        }

        _audioToggle   = root.Q<VisualElement>("audio-toggle");
        _manualToggle  = root.Q<VisualElement>("manual-toggle");
        _restartButton = root.Q<Button>("restart-button");
        _closeButton   = _settingsRoot.Q<Button>("settings-close");
        var backBtn    = _settingsRoot.Q<Button>("settings-back");

        if (_audioToggle  != null) { _audioToggle .UnregisterCallback<ClickEvent>(OnAudioClick);  _audioToggle .RegisterCallback<ClickEvent>(OnAudioClick);  }
        if (_manualToggle != null) { _manualToggle.UnregisterCallback<ClickEvent>(OnManualClick); _manualToggle.RegisterCallback<ClickEvent>(OnManualClick); }

        if (_restartButton != null) { _restartButton.clicked -= OnRestartClicked; _restartButton.clicked += OnRestartClicked; }
        if (_closeButton   != null) { _closeButton  .clicked -= OnCloseClicked;   _closeButton  .clicked += OnCloseClicked;   }
        if (backBtn        != null) { backBtn       .clicked -= GoToMenu;         backBtn       .clicked += GoToMenu;         }
    }

    // ── Public API ─────────────────────────────────────────

    public void Show()
    {
        PlaceInFrontOfCamera();
        if (_settingsRoot != null)
            _settingsRoot.style.display = DisplayStyle.Flex;
    }

    public void Hide()
    {
        if (_settingsRoot != null)
            _settingsRoot.style.display = DisplayStyle.None;
    }

    // ── Named handlers ─────────────────────────────────────

    private void OnAudioClick(ClickEvent e)  => ToggleAudio();
    private void OnManualClick(ClickEvent e) => ToggleManual();
    private void OnRestartClicked()          => SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
    private void OnCloseClicked()            => Hide();

    private void GoToMenu()
    {
        if (_settingsRoot != null) _settingsRoot.style.display = DisplayStyle.None;
        if (_menuRoot     != null) _menuRoot    .style.display = DisplayStyle.Flex;
    }

    // ── Placement ─────────────────────────────────────────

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

    // ── Toggle: Audio ──────────────────────────────────────

    private void ToggleAudio()
    {
        _audioEnabled = !_audioEnabled;
        foreach (var src in managedAudioSources)
            if (src != null) src.mute = !_audioEnabled;
        AudioListener.volume = _audioEnabled ? 1f : 0f;
        RefreshToggles();
    }

    // ── Toggle: Manual Next ────────────────────────────────

    private void ToggleManual()
    {
        _manualNext = !_manualNext;
        if (tutorialManager != null) tutorialManager.ManualNext = _manualNext;
        RefreshToggles();
    }

    // ── UI Refresh ─────────────────────────────────────────

    private void RefreshToggles()
    {
        SetToggleState(_audioToggle,  _audioEnabled);
        SetToggleState(_manualToggle, _manualNext);
    }

    private void SetToggleState(VisualElement toggle, bool isOn)
    {
        if (toggle == null) return;
        if (isOn) { toggle.RemoveFromClassList("toggle--off"); toggle.AddToClassList("toggle--on");  }
        else      { toggle.RemoveFromClassList("toggle--on");  toggle.AddToClassList("toggle--off"); }
    }
}
