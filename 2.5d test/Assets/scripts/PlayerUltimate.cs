using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

// Ульты героини. Ульта выпадает с босса (EncounterRoom → Boss Ult) и остаётся навсегда (PlayerPrefs, ключ owned_ults).
// Чтобы сохранение восстановилось, ульта должна быть в списке All Ultimates.
// Q — применить выбранную ульту, 1/2/3/4 — выбрать ульту (4 — курапатёнок, если куплено зелье). У каждой ульты своя перезарядка.
// Вешается на героиню (там же, где PlayerCombat).
public class PlayerUltimate : MonoBehaviour
{
    public static PlayerUltimate I;

    [Tooltip("Ульты, которые уже есть у героини")]
    public List<UltimateSO> owned = new List<UltimateSO>();
    [Tooltip("Все ульты игры: по этому списку восстанавливается сохранение. Если включено Unlock All For Test — героиня получает их сразу")]
    public UltimateSO[] allUltimates;
    public bool unlockAllForTest;
    [Tooltip("Курапатёнок: четвёртая ульта. Появляется, если купили зелье (приз potion) и уже есть три ульты")]
    public UltimateSO chickUlt;
    [Tooltip("Имя приза-зелья (ShopItem → Item Id)")]
    public string potionId = "potion";
    [Tooltip("Звук, когда ульту применили (птички)")]
    public AudioClip castSound;
    [Range(0f, 1f)] public float castVolume = 0.8f;

    public int Current { get; private set; }
    public UltimateSO Ult => owned.Count > 0 ? owned[Mathf.Clamp(Current, 0, owned.Count - 1)] : null;

    public event Action OnUltChanged;            // выбрали или получили ульту
    public event Action<UltimateSO> OnUltCast;   // ульту применили

    static readonly Key[] keys = { Key.Digit1, Key.Digit2, Key.Digit3, Key.Digit4 };
    readonly Dictionary<UltimateSO, float> readyAt = new Dictionary<UltimateSO, float>();
    readonly List<UltBird> guards = new List<UltBird>();
    Health hp; PlayerCombat combat; PlayerStats stats;

    void Awake()
    {
        I = this;
        hp = GetComponent<Health>();
        combat = GetComponent<PlayerCombat>();
        stats = GetComponent<PlayerStats>();
        LoadOwned();
        if (unlockAllForTest && allUltimates != null)
            foreach (var u in allUltimates) AddUlt(u);
        if (hp) hp.TryBlock = TryBlockWithGuard;
        CheckChick();
    }

    void OnEnable() => AuctionNpc.OnPrizeBought += PrizeBought;
    void OnDisable() => AuctionNpc.OnPrizeBought -= PrizeBought;
    void PrizeBought(string prize) => CheckChick();

    // зелье куплено и есть три ульты — у Куропатки родился курапатёнок, он четвёртая ульта
    void CheckChick()
    {
        if (!chickUlt || owned.Contains(chickUlt) || AuctionNpc.Prize != potionId) return;
        int others = 0;
        foreach (var u in owned) if (u && u != chickUlt) others++;
        if (others < 3) return;
        owned.Add(chickUlt);   // не сохраняется: каждый раз появляется сам по условию
        OnUltChanged?.Invoke();
    }

    void OnDestroy()
    {
        if (I == this) I = null;
        if (hp && hp.TryBlock == TryBlockWithGuard) hp.TryBlock = null;
    }

    const string SaveKey = "owned_ults";

    // ульты, полученные в прошлых забегах
    void LoadOwned()
    {
        if (allUltimates == null) return;
        foreach (var n in PlayerPrefs.GetString(SaveKey, "").Split('|'))
            foreach (var u in allUltimates)
                if (u && u.name == n && !owned.Contains(u)) owned.Add(u);
    }

    void SaveOwned()
    {
        var names = new List<string>();
        foreach (var u in owned) if (u) names.Add(u.name);
        PlayerPrefs.SetString(SaveKey, string.Join("|", names));
        PlayerPrefs.Save();
    }

    // Отладка: забыть все полученные ульты
    public static void ClearSaved()
    {
        PlayerPrefs.DeleteKey(SaveKey);
        PlayerPrefs.Save();
    }

    // Получить ульту (с босса). Повторно та же не добавляется
    public void AddUlt(UltimateSO u)
    {
        if (!u || owned.Contains(u)) return;
        owned.Add(u);
        Current = owned.Count - 1;
        if (!unlockAllForTest) SaveOwned();     // тестовый режим не портит сохранение
        OnUltChanged?.Invoke();
        CheckChick();
    }

    public void Select(int i)
    {
        if (i < 0 || i >= owned.Count || i == Current) return;
        Current = i;
        OnUltChanged?.Invoke();
    }

    // Сколько секунд осталось до готовности ульты (0 — готова)
    public float CooldownLeft(UltimateSO u) => u && readyAt.TryGetValue(u, out float t) ? Mathf.Max(0f, t - Time.time) : 0f;

    void Update()
    {
        guards.RemoveAll(b => !b || !b.IsAlive);
        if (Time.timeScale == 0f || (combat && combat.Locked) || (hp && hp.IsDead) || DialogueUI.IsOpen) return;
        var kb = Keyboard.current;
        if (kb == null) return;
        for (int i = 0; i < owned.Count && i < keys.Length; i++)
            if (kb[keys[i]].wasPressedThisFrame) Select(i);
        if (kb.qKey.wasPressedThisFrame) Cast();
    }

    // Применить выбранную ульту (публичный — можно вызвать из теста)
    public void Cast()
    {
        var u = Ult;
        if (!u || CooldownLeft(u) > 0f) return;
        readyAt[u] = Time.time + u.cooldown;

        if (u.kind == UltimateKind.Guard) { foreach (var g in guards) if (g) g.Vanish(); guards.Clear(); }

        Health target = u.kind == UltimateKind.Explode ? FindTarget() : null;
        float dmg = (stats ? stats.Attack : 10f) * u.damageScale;
        LayerMask mask = combat ? combat.enemyMask : (LayerMask)~0;
        int n = Mathf.Max(1, u.birdCount);
        for (int i = 0; i < n; i++)
        {
            float a = transform.eulerAngles.y + 360f * i / n;
            Vector3 pos = u.kind == UltimateKind.Explode
                ? transform.position + Quaternion.Euler(0f, transform.eulerAngles.y + (i - (n - 1) * 0.5f) * 40f, 0f) * Vector3.forward * 0.8f
                : transform.position + Quaternion.Euler(0f, a, 0f) * Vector3.forward * u.orbitRadius;
            var b = UltBird.Spawn(u, transform, pos, a, target, mask, dmg);
            b.transform.forward = Quaternion.Euler(0f, (i - (n - 1) * 0.5f) * 25f, 0f) * transform.forward;
            if (u.kind == UltimateKind.Guard) guards.Add(b);
        }
        UISound.Play2D(castSound, castVolume, UnityEngine.Random.Range(0.95f, 1.05f));
        OnUltCast?.Invoke(u);
    }

    // Цель для взрыва: самый «толстый» враг рядом (обычно босс), при равенстве — ближайший
    Health FindTarget()
    {
        if (!combat) return null;
        Health best = null; float bestHp = -1f, bestDist = float.MaxValue;
        foreach (var c in Physics.OverlapSphere(transform.position, 30f, combat.enemyMask))
        {
            var h = c.GetComponentInParent<Health>();
            if (!h || h.IsDead || h.isPlayer) continue;
            float d = (h.transform.position - transform.position).sqrMagnitude;
            if (h.maxHealth > bestHp + 0.01f || (Mathf.Abs(h.maxHealth - bestHp) <= 0.01f && d < bestDist))
            { best = h; bestHp = h.maxHealth; bestDist = d; }
        }
        return best;
    }

    // Health спрашивает: есть ли птичка-защитник, которая примет удар
    bool TryBlockWithGuard()
    {
        foreach (var g in guards)
            if (g && g.IsAlive && !g.Stunned) { g.Block(); return true; }   // растерянная птичка не защищает
        return false;
    }
}
