using System;
using System.Collections;
using UnityEngine;

// Комната с боем. Когда герой заходит в триггер, ворота за ним закрываются,
// появляются враги и кидаются кубы характеристик. После победы ворота открываются.
[RequireComponent(typeof(BoxCollider))]
public class EncounterRoom : MonoBehaviour
{
    public int branch;                     // 0, 1, 2 — какая дверь лобби ведёт сюда
    public bool isBoss;
    public WeaponSO bossReward;            // оружие за победу над боссом
    [Tooltip("Ульта за победу над боссом (Q)")]
    public UltimateSO bossUlt;
    [Tooltip("Имя босса на полоске здоровья вверху справа")]
    public string bossName = "PLACEHOLDER";
    [Tooltip("Портрет босса рядом с полоской")]
    public Sprite bossPortrait;
    [Tooltip("Урон босса для полоски вверху справа («ATK : 2»). 0 = не показывать")]
    public float bossAttack;
    [Tooltip("Скорость босса для полоски («SPD : 4.5»). 0 = не показывать")]
    public float bossSpeed;

    public Transform[] spawnPoints;
    public GameObject[] enemyPrefabs;      // на каждую точку — случайный из списка
    [Tooltip("Сколько волн врагов. Следующая волна появляется, когда убита предыдущая (у босса — 1)")]
    [Min(1)] public int waves = 1;
    [Tooltip("Пауза перед следующей волной, секунды")]
    public float waveDelay = 1.5f;

    public GameObject[] closeOnStart;      // ворота: включаются при входе (закрыто). С TreeGate — ёлки вырастают
    public GameObject[] openOnClear;       // ворота: выключаются после победы (открыто). С TreeGate — ёлки уходят вниз
    public GameObject[] showOnClear;       // например, портал обратно в лобби

    [Header("Диалоги (можно оставить пустыми)")]
    [Tooltip("Разговор сразу при входе в комнату — до кубиков и до появления врагов. Пусто у босса — берётся с префаба босса (BossDialogue)")]
    public DialogueSO introDialogue;
    [Tooltip("Разговор после победы в комнате")]
    public DialogueSO clearDialogue;

    // Для музыки и других систем: комната началась / зачищена
    public static event Action<EncounterRoom> OnRoomStarted;
    public static event Action<EncounterRoom> OnRoomCleared;
    // Босс появился (для полоски босса вверху справа)
    public static event Action<EncounterRoom, Health> OnBossSpawned;
    public Health Boss { get; private set; }

    public bool Started { get; private set; }
    public bool IsCleared { get; private set; }
    // какая волна сейчас идёт (1, 2, ...)
    public int Wave { get; private set; }
    int alive;

    void Reset() => GetComponent<BoxCollider>().isTrigger = true;

    void OnTriggerEnter(Collider c)
    {
        if (Started || !c.CompareTag("Player")) return;
        Started = true;
        foreach (var g in closeOnStart)
            if (g) { if (g.TryGetComponent(out TreeGate tg)) tg.Close(); else g.SetActive(true); }
        OnRoomStarted?.Invoke(this);
        StartCoroutine(Begin());
    }

    IEnumerator Begin()
    {
        // сначала разговор (героиня стоит), потом бой.
        // Поле комнаты пустое — берём разговор с префаба босса (компонент BossDialogue)
        var intro = introDialogue;
        if (!intro && isBoss) { var bd = BossDialogue.FindIn(enemyPrefabs); if (bd) intro = bd.introDialogue; }
        if (intro && DialogueUI.I)
        {
            DialogueUI.I.Play(intro);
            while (DialogueUI.IsOpen) yield return null;
        }
        if (RunManager.I) RunManager.I.BeginEncounter(this);
        else SpawnEnemies();
    }

    public void SpawnEnemies()
    {
        Wave++;
        alive = 0;
        foreach (var p in spawnPoints)
        {
            if (!p || enemyPrefabs.Length == 0) continue;
            var prefab = enemyPrefabs[UnityEngine.Random.Range(0, enemyPrefabs.Length)];
            var e = Instantiate(prefab, p.position, p.rotation, transform);
            if (e.TryGetComponent(out Health h))
            {
                alive++; h.OnDied += OnEnemyDied;
                if (isBoss && !Boss) Boss = h;
            }
        }
        if (Boss) OnBossSpawned?.Invoke(this, Boss);
        if (alive == 0) Finish();
    }

    void OnEnemyDied()
    {
        alive--;
        if (alive > 0) return;
        if (!isBoss && Wave < waves) StartCoroutine(NextWave());
        else Finish();
    }

    IEnumerator NextWave()
    {
        yield return new WaitForSeconds(waveDelay);
        SpawnEnemies();
    }

    void Finish()
    {
        if (IsCleared) return;
        IsCleared = true;
        // приспешники босса (они не в счётчике) умирают вместе с ним
        if (isBoss)
            foreach (var e in GetComponentsInChildren<EnemyAI>())
                if (e.TryGetComponent(out Health h)) h.TakeDamage(99999);
        foreach (var g in openOnClear)
            if (g) { if (g.TryGetComponent(out TreeGate tg)) tg.Open(); else g.SetActive(false); }
        foreach (var g in showOnClear) if (g) g.SetActive(true);
        if (RunManager.I) RunManager.I.EncounterCleared(this);
        OnRoomCleared?.Invoke(this);
        var outro = clearDialogue;
        if (!outro && isBoss) { var bd = BossDialogue.FindIn(enemyPrefabs); if (bd) outro = bd.defeatDialogue; }
        if (outro && DialogueUI.I) DialogueUI.I.Play(outro);
    }
}
