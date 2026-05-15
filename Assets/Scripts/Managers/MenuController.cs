using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;
using UnityEngine.XR;

public class MenuController : MonoBehaviour
{
    [Header("Panel Controllers")]
    [SerializeField] private TutorialUIController tutorialCtrl;
    [SerializeField] private WeldingResultsUI     analyticsCtrl;
    [SerializeField] private SettingsUIController settingsCtrl;
    // infoPanel: hozircha placeholder, kerak bo'lganda qo'shiladi

    [Header("Placement")]
    [SerializeField] private Transform vrCamera;
    [SerializeField] private Transform uiTransform;   // MainUI GameObjectning Transform
    [SerializeField] private float     spawnDistance  = 1.2f;
    [SerializeField] private float     verticalOffset = -0.1f;

    [SerializeField] private UIDocument _doc;

    // ── State ──────────────────────────────────────────────
    private bool _visible     = false;
    private bool _lastMenuBtn = false;

    private VisualElement _uiRoot;               // ui-root — master switch
    private VisualElement _menuRoot;
    private VisualElement _analyticsRoot;
    private VisualElement _settingsRoot;
    private VisualElement _tutorialSelectRoot;
    private VisualElement _tutorialRoot;

    private readonly List<InputDevice> _leftDevices = new List<InputDevice>();

    // ── Lifecycle ──────────────────────────────────────────

    private void Awake()
    {
        if (vrCamera == null && Camera.main != null)
            vrCamera = Camera.main.transform;
    }

    private void Start()
    {
        if (_doc == null) { Debug.LogError("[MenuController] _doc null!"); return; }

        var root = _doc.rootVisualElement;
        _uiRoot             = root.Q<VisualElement>("ui-root");
        _menuRoot           = root.Q<VisualElement>("menu-root");
        _analyticsRoot      = root.Q<VisualElement>("analytics-root");
        _settingsRoot       = root.Q<VisualElement>("settings-root");
        _tutorialSelectRoot = root.Q<VisualElement>("tutorial-select-root");
        _tutorialRoot       = root.Q<VisualElement>("tutorial-root");

        if (_menuRoot == null)
        {
            Debug.LogError("[MenuController] 'menu-root' topilmadi. MainUI.uxml bog'langanmi?");
            return;
        }

        // ui-root boshlang'ichda yashirin
        if (_uiRoot != null) _uiRoot.style.display = DisplayStyle.None;

        // Bir marta bog'laymiz — GO doim active, visual tree qayta qurilmaydi
        var btnTutorial  = root.Q<Button>("btn-tutorial");
        var btnAnalytics = root.Q<Button>("btn-analytics");
        var btnInfo      = root.Q<Button>("btn-info");
        var btnSettings  = root.Q<Button>("btn-settings");

        if (btnTutorial  != null) { btnTutorial .clicked -= OnTutorial;  btnTutorial .clicked += OnTutorial;  }
        if (btnAnalytics != null) { btnAnalytics.clicked -= OnAnalytics; btnAnalytics.clicked += OnAnalytics; }
        if (btnInfo      != null) { btnInfo     .clicked -= OnInfo;      btnInfo     .clicked += OnInfo;      }
        if (btnSettings  != null) { btnSettings .clicked -= OnSettings;  btnSettings .clicked += OnSettings;  }

       // OnTutorial();

        HideMenu();
    }

    // ── Named handlers ─────────────────────────────────────

    private void OnTutorial()  { tutorialCtrl?.Show();  CloseMenuCard(); }
    private void OnAnalytics() { analyticsCtrl?.Show(); CloseMenuCard(); }
    private void OnInfo()      {                        CloseMenuCard(); }
    private void OnSettings()  { settingsCtrl?.Show();  CloseMenuCard(); }

    /// Faqat menu kartochkasini yopadi — ui-root va boshqa panellar tegmaydi
    private void CloseMenuCard()
    {
        if (_menuRoot != null)
            _menuRoot.style.display = DisplayStyle.None;
    }

    // ── Input ──────────────────────────────────────────────

    private void Update()
    {
        InputDevices.GetDevicesAtXRNode(XRNode.LeftHand, _leftDevices);
        bool menuPressed = false;
        foreach (var d in _leftDevices)
            d.TryGetFeatureValue(CommonUsages.menuButton, out menuPressed);

        if (menuPressed && !_lastMenuBtn) ToggleMenu();
        _lastMenuBtn = menuPressed;

        if (UnityEngine.InputSystem.Keyboard.current != null &&
            UnityEngine.InputSystem.Keyboard.current.mKey.wasPressedThisFrame)
            ToggleMenu();
    }

    // ── Menu show / hide ───────────────────────────────────

    private void ToggleMenu()
    {
        if (_visible) HideMenu();
        else          ShowMenu();
    }

    private void ShowMenu()
    {
        _visible = true;
        PlaceInFrontOfCamera();

        // ui-root — master switch: Flex
        if (_uiRoot != null) _uiRoot.style.display = DisplayStyle.Flex;

        // Agar ichida birorta panel ochiq bo'lsa — menu-root ni ko'rsatmaymiz
        if (!IsAnyPanelOpen() && _menuRoot != null)
            _menuRoot.style.display = DisplayStyle.Flex;
    }

    private void HideMenu()
    {
        _visible = false;
        // ui-root ni None → hamma narsa ko'rinmay qoladi, lekin child display holatlar saqlanadi
        if (_uiRoot != null) _uiRoot.style.display = DisplayStyle.None;
    }

    /// analytics, settings, tutorial-select yoki tutorial-root dan biri Flex bo'lsa — true
    private bool IsAnyPanelOpen()
    {
        return (_analyticsRoot      != null && _analyticsRoot     .style.display == DisplayStyle.Flex) ||
               (_settingsRoot       != null && _settingsRoot      .style.display == DisplayStyle.Flex) ||
               (_tutorialSelectRoot != null && _tutorialSelectRoot.style.display == DisplayStyle.Flex) ||
               (_tutorialRoot       != null && _tutorialRoot      .style.display == DisplayStyle.Flex);
    }

    // ── Placement ──────────────────────────────────────────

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
    private void HideAllPanels()
    {
        tutorialCtrl?.Hide();
        settingsCtrl?.Hide();
        analyticsCtrl?.HideResults();
    }
}
