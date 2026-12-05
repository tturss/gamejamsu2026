using System.Collections;
using UnityEngine;

// Музыка: в лобби и обычных комнатах — музыка лобби, в комнате босса — его тема.
// Переходы плавные (одна дорожка затихает, другая нарастает).
// Висит на отдельном объекте в сцене, например «Music».
public class MusicManager : MonoBehaviour
{
    public static MusicManager I;

    [Tooltip("Музыка лобби и обычных комнат")]
    public AudioClip lobbyMusic;
    [Tooltip("Музыка боссов по веткам: 0 — лес, 1 — джунгли, 2 — пляж. Пусто = продолжает играть музыка лобби")]
    public AudioClip[] bossMusic = new AudioClip[3];
    [Range(0f, 1f)] public float volume = 0.6f;
    [Tooltip("Сколько секунд длится плавный переход между треками")]
    public float fadeTime = 1.2f;

    AudioSource current, other;
    Coroutine fade;

    void Awake()
    {
        I = this;
        current = MakeSource();
        other = MakeSource();
    }

    AudioSource MakeSource()
    {
        var s = gameObject.AddComponent<AudioSource>();
        s.loop = true;
        s.playOnAwake = false;
        s.spatialBlend = 0f;        // звучит одинаково везде, не зависит от положения
        s.volume = 0f;
        return s;
    }

    void OnEnable()
    {
        EncounterRoom.OnRoomStarted += RoomStarted;
        EncounterRoom.OnRoomCleared += RoomCleared;
    }

    void OnDisable()
    {
        EncounterRoom.OnRoomStarted -= RoomStarted;
        EncounterRoom.OnRoomCleared -= RoomCleared;
    }

    void OnDestroy() { if (I == this) I = null; }

    void Start() => Play(lobbyMusic);

    // громкость можно крутить прямо во время игры
    void Update() { if (fade == null && current.clip) current.volume = volume; }

    void RoomStarted(EncounterRoom room)
    {
        if (!room.isBoss || bossMusic == null || room.branch < 0 || room.branch >= bossMusic.Length) return;
        if (bossMusic[room.branch]) Play(bossMusic[room.branch]);
    }

    void RoomCleared(EncounterRoom room)
    {
        if (room.isBoss) Play(lobbyMusic);
    }

    // Сменить трек с плавным переходом. Тот же трек не перезапускается
    public void Play(AudioClip clip)
    {
        if (current.clip == clip && current.isPlaying) return;
        if (fade != null) StopCoroutine(fade);
        // меняем местами: новая дорожка становится текущей
        var old = current; current = other; other = old;
        current.clip = clip;
        current.volume = 0f;
        if (clip) current.Play();
        fade = StartCoroutine(Crossfade());
    }

    IEnumerator Crossfade()
    {
        float startOld = other.volume;
        // время без учёта паузы и замедления (кубики останавливают время)
        for (float t = 0f; t < fadeTime; t += Time.unscaledDeltaTime)
        {
            float k = t / Mathf.Max(0.01f, fadeTime);
            current.volume = volume * k;
            other.volume = startOld * (1f - k);
            yield return null;
        }
        current.volume = current.clip ? volume : 0f;
        other.volume = 0f;
        other.Stop();
        fade = null;
    }
}
