using UnityEngine;

// Звук удара врага или босса. Вешается на того же, кто бьёт (Boss1/2/3, брат, EnemyAI).
// Скрипт атаки сам вызывает Play() в момент удара.
// Боссам можно добавить крики (птичий голос): иногда звучат вместе с ударом.
public class AttackSound : MonoBehaviour
{
    [Tooltip("Звук удара (например, punch_hit). Пусто — только крики")]
    public AudioClip clip;
    [Range(0f, 1f)] public float volume = 0.8f;
    [Tooltip("Высота звука: меньше 1 — ниже и тяжелее (боссам подходит 0.7–0.85)")]
    [Range(0.3f, 2f)] public float pitch = 0.8f;
    [Tooltip("Разброс высоты, чтобы удары не звучали одинаково")]
    [Range(0f, 0.3f)] public float pitchJitter = 0.05f;
    [Range(0f, 1f), Tooltip("0 — слышно одинаково везде, 1 — тише, когда далеко от камеры")]
    public float spatial = 0.3f;

    [Header("Крики (голос босса)")]
    [Tooltip("Крики птицы. При ударе звучит случайный из списка. Пусто — без криков")]
    public AudioClip[] cries;
    [Range(0f, 1f), Tooltip("Шанс крика при ударе")]
    public float cryChance = 0.4f;
    [Range(0f, 1f)] public float cryVolume = 0.8f;
    [Tooltip("Не чаще одного крика за столько секунд")]
    public float cryCooldown = 3f;

    AudioSource src, crySrc;
    float nextCry;

    void Awake()
    {
        src = MakeSource();
        crySrc = MakeSource();
    }

    AudioSource MakeSource()
    {
        var s = gameObject.AddComponent<AudioSource>();
        s.playOnAwake = false;
        s.spatialBlend = spatial;
        s.rolloffMode = AudioRolloffMode.Linear;
        s.maxDistance = 40f;
        return s;
    }

    public void Play()
    {
        if (clip && src)
        {
            src.pitch = pitch + Random.Range(-pitchJitter, pitchJitter);
            src.PlayOneShot(clip, volume);
        }
        if (Random.value < cryChance) Cry();
    }

    // крикнуть (если давно не кричал)
    public void Cry()
    {
        if (cries == null || cries.Length == 0 || !crySrc || Time.time < nextCry) return;
        var c = cries[Random.Range(0, cries.Length)];
        if (!c) return;
        nextCry = Time.time + cryCooldown;
        crySrc.pitch = 1f + Random.Range(-0.04f, 0.04f);
        crySrc.PlayOneShot(c, cryVolume);
    }
}
