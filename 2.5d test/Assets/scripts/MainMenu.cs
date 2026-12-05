using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using UnityEngine.Video;

// Главное меню: видео на фоне, заголовок и кнопки.
// Start и Exit работают через SceneButton, Settings и Extras открывают свои панели.
public class MainMenu : MonoBehaviour
{
    [Tooltip("Видео на фоне (VideoPlayer на камере)")]
    public VideoPlayer video;
    public Button settingsButton;
    public Button extrasButton;
    [Tooltip("Панель настроек (скрыта при старте)")]
    public GameObject settingsPanel;
    [Tooltip("Панель Extras (скрыта при старте)")]
    public GameObject extrasPanel;
    [Tooltip("Ползунок громкости в панели настроек")]
    public Slider volumeSlider;
    [Tooltip("Подложки панелей: клик мимо окна закрывает панель")]
    public Button[] closeButtons;

    void Start()
    {
        Time.timeScale = 1f;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        CloseAll();

        if (settingsButton) settingsButton.onClick.AddListener(() => Toggle(settingsPanel));
        if (extrasButton) extrasButton.onClick.AddListener(() => Toggle(extrasPanel));
        if (closeButtons != null)
            foreach (var b in closeButtons) if (b) b.onClick.AddListener(CloseAll);

        // громкость общая с меню паузы
        float vol = PlayerPrefs.GetFloat("opt_volume", 1f);
        AudioListener.volume = vol;
        if (volumeSlider)
        {
            volumeSlider.SetValueWithoutNotify(vol);
            volumeSlider.onValueChanged.AddListener(v => { AudioListener.volume = v; PlayerPrefs.SetFloat("opt_volume", v); });
        }

        if (video)
        {
            video.isLooping = true;
            video.timeUpdateMode = VideoTimeUpdateMode.UnscaledGameTime;
            if (!video.isPlaying) video.Play();
        }
    }

    void Update()
    {
        var kb = Keyboard.current;
        if (kb != null && kb.escapeKey.wasPressedThisFrame) CloseAll();
    }

    void Toggle(GameObject panel)
    {
        if (!panel) return;
        bool open = !panel.activeSelf;
        CloseAll();
        panel.SetActive(open);
    }

    void CloseAll()
    {
        if (settingsPanel) settingsPanel.SetActive(false);
        if (extrasPanel) extrasPanel.SetActive(false);
    }
}
