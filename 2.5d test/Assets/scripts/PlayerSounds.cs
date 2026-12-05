using UnityEngine;

// Звуки героини: взмах оружия (звук берётся из WeaponSO) и шаги — свои для каждой локации.
// Вешается на героиню (там же, где PlayerController и PlayerCombat).
public class PlayerSounds : MonoBehaviour
{
    [Header("Удары")]
    [Tooltip("Разброс высоты звука удара, чтобы удары не звучали одинаково (0 = без разброса)")]
    [Range(0f, 0.3f)] public float attackPitchJitter = 0.06f;
    [Tooltip("Не чаще одного звука удара за столько секунд (для быстрого оружия)")]
    public float minAttackInterval = 0.07f;

    [Header("Шаги (длинные петли, играют пока героиня идёт)")]
    [Tooltip("Шаги в лобби и коридорах лобби. Пусто = тишина")]
    public AudioClip lobbySteps;
    [Tooltip("Шаги по веткам: 0 — лес, 1 — джунгли, 2 — пляж")]
    public AudioClip[] branchSteps = new AudioClip[3];
    [Range(0f, 1f)] public float stepsVolume = 0.5f;
    [Tooltip("Как быстро шаги затихают и появляются, секунды")]
    public float stepsFade = 0.12f;

    PlayerController pc;
    PlayerCombat combat;
    Health hp;
    AudioSource steps;
    readonly AudioSource[] attackVoices = new AudioSource[4];   // несколько, чтобы быстрые удары не обрывали друг друга
    int nextVoice;
    float lastAttackSound = -10f;
    bool stepsPaused;

    void Awake()
    {
        pc = GetComponent<PlayerController>();
        combat = GetComponent<PlayerCombat>();
        hp = GetComponent<Health>();
        for (int i = 0; i < attackVoices.Length; i++) attackVoices[i] = MakeSource(false);
        steps = MakeSource(true);
    }

    AudioSource MakeSource(bool loop)
    {
        var s = gameObject.AddComponent<AudioSource>();
        s.playOnAwake = false;
        s.loop = loop;
        s.spatialBlend = 0f;   // героиня всегда рядом с камерой — звук «в ушах»
        return s;
    }

    void OnEnable()
    {
        if (combat) { combat.OnAttack += OnSwing; combat.OnStrike += OnStrike; }
        RunManager.OnLocationChanged += SetLocation;
    }

    void OnDisable()
    {
        if (combat) { combat.OnAttack -= OnSwing; combat.OnStrike -= OnStrike; }
        RunManager.OnLocationChanged -= SetLocation;
    }

    void Start() => SetLocation(RunManager.I ? RunManager.I.CurrentBranch : -1);

    // Начало замаха / момент удара — звук играет в одно из двух, как выбрано в оружии
    void OnSwing(WeaponSO w) { if (w && !w.soundAtHit) PlayAttack(w); }
    void OnStrike(WeaponSO w) { if (w && w.soundAtHit) PlayAttack(w); }

    void PlayAttack(WeaponSO w)
    {
        if (!w.attackSound) return;
        if (Time.time - lastAttackSound < minAttackInterval) return;
        lastAttackSound = Time.time;
        var v = attackVoices[nextVoice];
        nextVoice = (nextVoice + 1) % attackVoices.Length;
        v.Stop();
        v.clip = w.attackSound;
        v.volume = w.attackVolume;
        v.pitch = w.attackPitch + Random.Range(-attackPitchJitter, attackPitchJitter);
        v.time = Mathf.Clamp(w.soundSkip, 0f, w.attackSound.length - 0.01f);   // пропускаем тихое начало
        v.Play();
    }

    // Сменилась локация — сменился звук шагов
    void SetLocation(int branch)
    {
        AudioClip clip = branch >= 0 && branchSteps != null && branch < branchSteps.Length ? branchSteps[branch] : lobbySteps;
        if (steps.clip == clip) return;
        steps.Stop();
        stepsPaused = false;
        steps.clip = clip;
        steps.volume = 0f;
    }

    void Update()
    {
        if (!steps.clip) return;
        // идёт: жмёт WASD, не в рывке, не заблокирована (кубики, диалог), не пауза и жива
        bool walking = pc && pc.HasMoveInput && !pc.IsDashing
                       && !(combat && combat.Locked) && Time.timeScale > 0f && !(hp && hp.IsDead);
        float target = walking ? stepsVolume : 0f;
        float speed = stepsVolume / Mathf.Max(0.01f, stepsFade);
        steps.volume = Mathf.MoveTowards(steps.volume, target, speed * Time.unscaledDeltaTime);
        if (walking && !steps.isPlaying)
        {
            // продолжаем с того же места петли; в первый раз — со случайного места
            if (stepsPaused) steps.UnPause();
            else { steps.time = Random.Range(0f, steps.clip.length * 0.9f); steps.Play(); }
            stepsPaused = false;
        }
        else if (!walking && steps.isPlaying && steps.volume <= 0.001f) { steps.Pause(); stepsPaused = true; }
    }
}
