using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace MidnightMuseum
{
    /// <summary>
    /// 《午夜跑路博物馆》开始界面控制器：
    /// - 固定 16:9 渲染区域（非 16:9 窗口自动留黑边）
    /// - 3D 纸片按钮 → 开始游戏 / 档案夹图鉴 / 登记表设置 / 合上 / 参数调节
    /// - 鼠标移动显示光标，静默超过 3 秒自动隐藏；悬停纸片时保持显示
    /// </summary>
    public class MainMenuController : MonoBehaviour
    {
        public const float TargetAspect = 16f / 9f;
        private const float CursorHideDelay = 3f;
        private const string KeyVolume = "MM_Volume";
        private const string KeySensitivity = "MM_MouseSensitivity";
        private const string VenueScene = "GameScene";

        [Header("Camera / 16:9")]
        public Camera menuCamera;

        [Header("3D Paper Menu")]
        public GameObject[] mainPapers;
        public GameObject[] hideWhenPanelOpen;
        public GameObject panelGallery;
        public GameObject panelSettings;
        public TextMesh textVolume;
        public TextMesh textSensitivity;

        [Header("Custom Cursor")]
        public Texture2D cursorDefault;
        public Texture2D cursorHover;

        [Header("Legacy UGUI (optional)")]
        public Button btnStart;
        public Button btnGallery;
        public Button btnSettings;
        public Button btnGalleryClose;
        public Button btnSettingsClose;
        public Slider sliderVolume;
        public Slider sliderSensitivity;

        private Vector3 _lastMousePos;
        private float _idleTime;
        private Rect _lastRect;
        private bool _settingsReady;
        private bool _paperHover;

        private void Awake()
        {
            if (menuCamera == null) menuCamera = Camera.main;
            ApplyAspect();
        }

        private void Start()
        {
            Cursor.visible = true;
            Cursor.lockState = CursorLockMode.None;
            ApplyCursor(false);
            _lastMousePos = Input.mousePosition;
            _idleTime = 0f;

            BindButtons();
            LoadSettings();
            ClosePanels();
        }

        private void Update()
        {
            if (menuCamera != null && menuCamera.rect != _lastRect)
                ApplyAspect();

            Vector3 mp = Input.mousePosition;
            if (_paperHover || mp != _lastMousePos)
            {
                _lastMousePos = mp;
                _idleTime = 0f;
                if (!Cursor.visible) Cursor.visible = true;
            }
            else
            {
                _idleTime += Time.unscaledDeltaTime;
                if (_idleTime >= CursorHideDelay && Cursor.visible) Cursor.visible = false;
            }

            if (Input.GetKeyDown(KeyCode.Escape))
            {
                ResetCursorIdle();
                OnClosePanel();
            }
        }

        private void ApplyAspect()
        {
            if (menuCamera == null) return;

            menuCamera.aspect = TargetAspect;
            float current = Screen.width > 0 && Screen.height > 0
                ? (float)Screen.width / Screen.height
                : TargetAspect;

            Rect r;
            if (current > TargetAspect)
            {
                float w = TargetAspect / current;
                r = new Rect((1f - w) * 0.5f, 0f, w, 1f);
            }
            else
            {
                float h = current / TargetAspect;
                r = new Rect(0f, (1f - h) * 0.5f, 1f, h);
            }

            menuCamera.rect = r;
            _lastRect = r;
        }

        private void BindButtons()
        {
            if (btnStart != null) btnStart.onClick.AddListener(OnStartGame);
            if (btnGallery != null) btnGallery.onClick.AddListener(OnOpenGallery);
            if (btnSettings != null) btnSettings.onClick.AddListener(OnOpenSettings);
            if (btnGalleryClose != null) btnGalleryClose.onClick.AddListener(OnClosePanel);
            if (btnSettingsClose != null) btnSettingsClose.onClick.AddListener(OnClosePanel);
            if (sliderVolume != null) sliderVolume.onValueChanged.AddListener(v => AdjustVolume(v - AudioListener.volume));
            if (sliderSensitivity != null) sliderSensitivity.onValueChanged.AddListener(SetSensitivityValue);
            _settingsReady = true;
        }

        public void SetPaperHover(bool hover)
        {
            if (hover && !_paperHover) MenuAudio.Instance?.PlayPaperHover();
            _paperHover = hover;
            if (hover) ResetCursorIdle();
            ApplyCursor(hover);
        }

        private void ApplyCursor(bool hover)
        {
            Texture2D tex = hover && cursorHover != null ? cursorHover : cursorDefault;
            if (tex != null) Cursor.SetCursor(tex, new Vector2(4f, 4f), CursorMode.Auto);
        }

        public void OnStartGame()
        {
            ResetCursorIdle();
            MenuAudio.Instance?.PlayStartStamp();
            MenuAudio.Instance?.BeginRadioOff();

            // 每次点击开始游戏：先在主菜单弹出交接便签，点便签上的「接班」按钮后才跳转 GameScene
            IntroNote note = FindObjectOfType<IntroNote>();
            if (note != null)
            {
                note.Show(LoadVenueScene);
                return;
            }

            LoadVenueScene();
        }

        private void LoadVenueScene()
        {
            SceneManager.LoadScene(VenueScene, LoadSceneMode.Single);
        }

        /// <summary>供交接便签保持光标可见，避免菜单 3 秒静默自动隐藏。</summary>
        public void KeepCursorVisible()
        {
            ResetCursorIdle();
        }

        public void OnOpenGallery()
        {
            ResetCursorIdle();
            MenuAudio.Instance?.PlayFolderOpen();
            MenuAudio.Instance?.SetPanelOpen(true);
            SetMenuHiddenForPanel(true);
            if (panelSettings != null) panelSettings.SetActive(false);
            if (panelGallery != null) panelGallery.SetActive(true);
        }

        public void OnOpenSettings()
        {
            ResetCursorIdle();
            MenuAudio.Instance?.PlayPunchClock();
            MenuAudio.Instance?.SetPanelOpen(true);
            SetMenuHiddenForPanel(true);
            if (panelGallery != null) panelGallery.SetActive(false);
            LoadSettings();
            if (panelSettings != null) panelSettings.SetActive(true);
        }

        public void OnClosePanel()
        {
            if (IsPanelOpen()) MenuAudio.Instance?.PlayFolderClose();
            ResetCursorIdle();
            ClosePanels();
        }

        private bool IsPanelOpen()
        {
            return (panelGallery != null && panelGallery.activeSelf)
                || (panelSettings != null && panelSettings.activeSelf);
        }

        private void ClosePanels()
        {
            MenuAudio.Instance?.SetPanelOpen(false);
            if (panelGallery != null) panelGallery.SetActive(false);
            if (panelSettings != null) panelSettings.SetActive(false);
            SetMenuHiddenForPanel(false);
        }

        private void SetMenuHiddenForPanel(bool hidden)
        {
            if (mainPapers != null)
                foreach (GameObject go in mainPapers)
                    if (go != null) go.SetActive(!hidden);
            if (hideWhenPanelOpen != null)
                foreach (GameObject go in hideWhenPanelOpen)
                    if (go != null) go.SetActive(!hidden);
        }

        private void ResetCursorIdle()
        {
            _idleTime = 0f;
            Cursor.visible = true;
            _lastMousePos = Input.mousePosition;
        }

        public void AdjustVolume(float delta)
        {
            MenuAudio.Instance?.PlayKnob(delta >= 0f ? 1 : -1);
            float v = Mathf.Clamp01(AudioListener.volume + delta);
            AudioListener.volume = v;
            PlayerPrefs.SetFloat(KeyVolume, v);
            PlayerPrefs.Save();
            RefreshLabels();
            ResetCursorIdle();
        }

        public void AdjustSensitivity(float delta)
        {
            MenuAudio.Instance?.PlayKnob(delta >= 0f ? 1 : -1);
            SetSensitivityValue(PlayerPrefs.GetFloat(KeySensitivity, 2f) + delta);
            RefreshLabels();
            ResetCursorIdle();
        }

        private void SetSensitivityValue(float v)
        {
            v = Mathf.Clamp(v, 0.5f, 5f);
            PlayerPrefs.SetFloat(KeySensitivity, v);
            PlayerPrefs.Save();
            RefreshLabels();
        }

        private void LoadSettings()
        {
            float volume = PlayerPrefs.HasKey(KeyVolume) ? PlayerPrefs.GetFloat(KeyVolume) : 1f;
            float sensitivity = PlayerPrefs.HasKey(KeySensitivity) ? PlayerPrefs.GetFloat(KeySensitivity) : 2f;

            AudioListener.volume = Mathf.Clamp01(volume);
            PlayerPrefs.SetFloat(KeySensitivity, Mathf.Clamp(sensitivity, 0.5f, 5f));
            PlayerPrefs.Save();

            if (_settingsReady)
            {
                if (sliderVolume != null) sliderVolume.SetValueWithoutNotify(AudioListener.volume);
                if (sliderSensitivity != null) sliderSensitivity.SetValueWithoutNotify(PlayerPrefs.GetFloat(KeySensitivity, 2f));
            }
            RefreshLabels();
        }

        private void RefreshLabels()
        {
            if (textVolume != null)
                textVolume.text = "音量  " + Mathf.RoundToInt(AudioListener.volume * 100f) + "%";
            if (textSensitivity != null)
                textSensitivity.text = "鼠标灵敏度  " + PlayerPrefs.GetFloat(KeySensitivity, 2f).ToString("0.0");
        }
    }
}
