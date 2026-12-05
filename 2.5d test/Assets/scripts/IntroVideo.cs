using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityEngine.Video;

// Заставка при запуске: видео на белом фоне, потом загружается игра.
// Любая клавиша или клик — пропустить.
public class IntroVideo : MonoBehaviour
{
    public VideoPlayer player;
    [Tooltip("Картинка, на которой показывается видео. Скрыта до первого кадра, чтобы не мелькнул чёрный квадрат")]
    public RawImage screen;
    [Range(0.5f, 4f), Tooltip("Скорость видео: 1 = как записано, 2 = в два раза быстрее")]
    public float playbackSpeed = 1.75f;
    [Tooltip("Какую сцену загрузить после видео (имя из Build Profiles → Scene List)")]
    public string nextScene = "Game";
    [Tooltip("Можно ли пропустить заставку клавишей или кликом")]
    public bool skippable = true;
    [Tooltip("Первые секунды пропуск не работает, чтобы случайное нажатие при запуске не пропустило видео")]
    public float skipDelay = 0.3f;
    [Tooltip("Если видео не запустилось за столько секунд — сразу в игру")]
    public float failSafe = 5f;

    bool loading;
    float startedAt;

    void Start()
    {
        startedAt = Time.unscaledTime;
        if (screen) screen.enabled = false;
        Cursor.visible = false;
        if (!player) player = GetComponent<VideoPlayer>();
        if (!player || !player.clip) { Load(); return; }
        Time.timeScale = 1f;                                           // на случай, если пришли из паузы
        player.timeUpdateMode = VideoTimeUpdateMode.UnscaledGameTime;   // видео идёт по реальному времени
        player.playbackSpeed = Mathf.Max(0.1f, playbackSpeed);
        player.loopPointReached += _ => Load();        // видео закончилось
        player.errorReceived += (_, msg) => { Debug.LogWarning("Intro video error: " + msg); Load(); };
        if (!player.isPlaying) player.Play();
    }

    void Update()
    {
        if (loading) return;
        if (screen && !screen.enabled && player && player.frame >= 1) screen.enabled = true;   // первый кадр готов
        float t = Time.unscaledTime - startedAt;
        if (t > failSafe && player && player.frame <= 0) { Load(); return; }   // так и не заиграло
        if (!skippable || t < skipDelay) return;
        var kb = Keyboard.current; var mouse = Mouse.current;
        if ((kb != null && kb.anyKey.wasPressedThisFrame) || (mouse != null && mouse.leftButton.wasPressedThisFrame)) Load();
    }

    void Load()
    {
        if (loading) return;
        loading = true;
        LoadingScreen.Load(nextScene);
    }
}
