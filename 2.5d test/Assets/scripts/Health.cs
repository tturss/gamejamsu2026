using System;
using UnityEngine;

public class Health : MonoBehaviour
{
    public float maxHealth = 100f;
    public float popupHeight = 1f;               // высота появления цифр урона над центром объекта
    public bool isPlayer;                        // цифры урона по герою красные
    public bool godMode;                         // отладка: урон не проходит (F7)
    [Tooltip("Не показывать GOD/DODGE, когда урон не проходит (боссы-загадки)")]
    public bool quietInvulnerable;

    public float Current { get; private set; }
    public bool IsDead => Current <= 0;
    public bool IsInvulnerable => godMode || Time.time < invulnerableUntil;

    public event Action<float> OnHealthChanged;   // 0..1
    public event Action OnDied;
    public event Action OnHitAttempt;            // по объекту ударили (даже если урон не прошёл)
    // Кто-то может принять удар на себя (птички-защитники ульты). Вернул true — урон не проходит
    public Func<bool> TryBlock;
    // Уклонение (бафф «Ни пуха ни пера»). Вернул true — урон не проходит
    public Func<bool> TryDodge;
    // Последний шанс (бафф «Феникс»): вернул долю здоровья > 0 — вместо смерти столько здоровья
    public Func<float> TryCheatDeath;

    float invulnerableUntil;

    void Awake() => Current = maxHealth;

    // Неуязвимость на время (например, рывок)
    public void MakeInvulnerable(float seconds) => invulnerableUntil = Mathf.Max(invulnerableUntil, Time.time + seconds);
    // Снять неуязвимость сразу (например, брат закончил переход в ярость)
    public void ClearInvulnerable() => invulnerableUntil = 0f;

    Vector3 PopupPos => transform.position + Vector3.up * popupHeight + UnityEngine.Random.insideUnitSphere * 0.3f;

    public void TakeDamage(float dmg)
    {
        if (Current <= 0) return;
        OnHitAttempt?.Invoke();
        if (IsInvulnerable)
        {
            if (!quietInvulnerable) DamagePopup.SpawnText(PopupPos, godMode ? "GOD" : "DODGE", new Color(0.6f, 0.8f, 1f));
            return;
        }
        if (TryBlock != null && TryBlock()) return;
        if (TryDodge != null && TryDodge()) return;
        Current = Mathf.Max(0, Current - dmg);
        if (Current <= 0 && TryCheatDeath != null)
        {
            float back = TryCheatDeath();
            if (back > 0f) Current = Mathf.Max(1f, maxHealth * back);   // ожила
        }
        OnHealthChanged?.Invoke(Current / maxHealth);
        DamagePopup.SpawnText(PopupPos, Mathf.RoundToInt(dmg).ToString(), isPlayer ? new Color(1f, 0.35f, 0.35f) : Color.white);

        if (Current <= 0) OnDied?.Invoke();
    }

    // Новый максимум HP. keepRatio: сохраняем долю здоровья (50% остаётся 50%)
    public void SetMax(float newMax, bool keepRatio = true)
    {
        float ratio = maxHealth > 0 ? Current / maxHealth : 1f;
        maxHealth = Mathf.Max(1f, newMax);
        if (Current > 0) Current = keepRatio ? Mathf.Max(1f, maxHealth * ratio) : maxHealth;
        OnHealthChanged?.Invoke(Current / maxHealth);
    }

    // Мгновенная смерть мимо неуязвимости (проигрыш в гонке с боссом, победа над боссом)
    public void Kill()
    {
        if (Current <= 0) return;
        Current = 0;
        OnHealthChanged?.Invoke(0f);
        OnDied?.Invoke();
    }

    public void Heal(float amount)
    {
        if (Current <= 0 || amount <= 0) return;
        float before = Current;
        Current = Mathf.Min(maxHealth, Current + amount);
        OnHealthChanged?.Invoke(Current / maxHealth);
        int healed = Mathf.RoundToInt(Current - before);
        if (healed > 0) DamagePopup.SpawnText(PopupPos, "+" + healed, new Color(0.4f, 1f, 0.45f));
    }
}
