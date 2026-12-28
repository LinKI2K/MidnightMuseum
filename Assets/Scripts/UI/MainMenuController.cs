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
        private const string KeyQuality = "MM_QualityLevel";
        private const string VenueScene = "Whitebox";

        [Header("Camera / 16:9")]
        public Camera menuCamera;

        [Header("3D Paper Menu")]
        public GameObject[] mainPapers;
        public GameObject[] hideWhenPanelOpen;
        public GameObject panelGallery;
        public GameObject panelSettings;
        public TextMesh textVolume;
        public TextMesh textSensitivity;
        public TextMesh textQuality;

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
        public Dropdown dropdownQuality;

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
                ClosePanels();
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
            if (dropdownQuality != null) dropdownQuality.onValueChanged.AddListener(SetQuality);
            _settingsReady = true;
        }

        public void SetPaperHover(bool hover)
        {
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
            SceneManager.LoadScene(VenueScene, LoadSceneMode.Single);
        }

        public void OnOpenGallery()
        {
            ResetCursorIdle();
            SetMenuHiddenForPanel(true);
            if (panelSettings != null) panelSettings.SetActive(false);
            if (panelGallery != null) panelGallery.SetActive(true);
        }

        public void OnOpenSettings()
        {
            ResetCursorIdle();
            SetMenuHiddenForPanel(true);
            if (panelGallery != null) panelGallery.SetActive(false);
            LoadSettings();
            if (panelSettings != null) panelSettings.SetActive(true);
        }

        public void OnClosePanel()
        {
            ResetCursorIdle();
            ClosePanels();
        }

        private void ClosePanels()
        {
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
            float v = Mathf.Clamp01(AudioListener.volume + delta);
            AudioListener.volume = v;
            PlayerPrefs.SetFloat(KeyVolume, v);
            PlayerPrefs.Save();
            RefreshLabels();
            ResetCursorIdle();
        }

        public void AdjustSensitivity(float delta)
        {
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

        public void SetQuality(int index)
        {
            int max = Mathf.Max(0, QualitySettings.names.Length - 1);
            index = Mathf.Clamp(index, 0, max);
            QualitySettings.SetQualityLevel(index, true);
            PlayerPrefs.SetInt(KeyQuality, index);
            PlayerPrefs.Save();
            RefreshLabels();
            ResetCursorIdle();
        }

        private void LoadSettings()
        {
            float volume = PlayerPrefs.HasKey(KeyVolume) ? PlayerPrefs.GetFloat(KeyVolume) : 1f;
            float sensitivity = PlayerPrefs.HasKey(KeySensitivity) ? PlayerPrefs.GetFloat(KeySensitivity) : 2f;
            int quality = PlayerPrefs.HasKey(KeyQuality)
                ? PlayerPrefs.GetInt(KeyQuality)
                : QualitySettings.GetQualityLevel();

            AudioListener.volume = Mathf.Clamp01(volume);
            QualitySettings.SetQualityLevel(Mathf.Clamp(quality, 0, Mathf.Max(0, QualitySettings.names.Length - 1)), true);
            PlayerPrefs.SetFloat(KeySensitivity, Mathf.Clamp(sensitivity, 0.5f, 5f));
            PlayerPrefs.Save();

            if (_settingsReady)
            {
                if (sliderVolume != null) sliderVolume.SetValueWithoutNotify(AudioListener.volume);
                if (sliderSensitivity != null) sliderSensitivity.SetValueWithoutNotify(PlayerPrefs.GetFloat(KeySensitivity, 2f));
                if (dropdownQuality != null) dropdownQuality.SetValueWithoutNotify(QualitySettings.GetQualityLevel());
            }
            RefreshLabels();
        }

        private void RefreshLabels()
        {
            if (textVolume != null)
                textVolume.text = "音量  " + Mathf.RoundToInt(AudioListener.volume * 100f) + "%";
            if (textSensitivity != null)
                textSensitivity.text = "鼠标灵敏度  " + PlayerPrefs.GetFloat(KeySensitivity, 2f).ToString("0.0");
            if (textQuality != null)
            {
                int q = QualitySettings.GetQualityLevel();
                string[] names = QualitySettings.names;
                textQuality.text = "画质  " + (q >= 0 && q < names.Length ? names[q] : q.ToString());
            }
        }
    }
}
