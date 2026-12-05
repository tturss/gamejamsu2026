using UnityEngine;
using UnityEngine.UI;

// Полоска здоровья (Filled), плавно догоняет значение.
// Цвет полоски меняется от здоровья: полное — зелёный, среднее — оранжевый, мало — красный.
// У героини вместе с цветом меняется и портрет (поле Portrait).
public class HealthBarUI : MonoBehaviour
{
    public Health target;
    [Tooltip("Полоска героини: если Target пустой — сама находит героиню (объект с тегом Player)")]
    public bool followPlayer;
    [Tooltip("Картинка, которая укорачивается (Image Type = Filled)")]
    public Image healthFill;
    public float speed = 1.5f;         // доля полоски в секунду
    public bool hideWhenFull;          // для полосок над врагами

    [Header("Цвет по здоровью")]
    public bool colorByHealth = true;
    [Tooltip("Что красить. Пусто — красится сама полоска (Health Fill)")]
    public Graphic colorTarget;
    public Color fullColor = new Color(0.55f, 0.85f, 0.3f);
    public Color midColor = new Color(1f, 0.62f, 0.15f);
    public Color lowColor = new Color(0.9f, 0.2f, 0.2f);
    [Tooltip("Ниже этой доли здоровья — средний цвет")]
    [Range(0f, 1f)] public float midBelow = 0.6f;
    [Tooltip("Ниже этой доли здоровья — красный")]
    [Range(0f, 1f)] public float lowBelow = 0.3f;

    [Header("Портрет (только у героини, можно оставить пустым)")]
    public Image portrait;
    public Sprite portraitFull, portraitMid, portraitLow;

    float hpTarget = 1f;
    Health subscribed;

    // 0 — здоровье высокое, 1 — среднее, 2 — мало
    public int Stage => hpTarget <= lowBelow ? 2 : hpTarget <= midBelow ? 1 : 0;

    void Start()
    {
        if (!target) target = GetComponentInParent<Health>();
        if (!target && followPlayer)
        {
            var p = GameObject.FindWithTag("Player");
            if (p) target = p.GetComponent<Health>();
        }
        SetTarget(target);
    }

    void OnDestroy() { if (subscribed) subscribed.OnHealthChanged -= Changed; }

    // Поменять, чьё здоровье показываем (полоска босса)
    public void SetTarget(Health h)
    {
        if (subscribed) subscribed.OnHealthChanged -= Changed;
        subscribed = null;
        target = h;
        if (!h) return;
        h.OnHealthChanged += Changed;
        subscribed = h;
        hpTarget = h.maxHealth > 0f ? h.Current / h.maxHealth : 1f;
        if (healthFill) healthFill.fillAmount = hpTarget;
        Apply();
    }

    void Changed(float v) { hpTarget = v; Apply(); }

    void Apply()
    {
        int s = Stage;
        if (colorByHealth)
        {
            var g = colorTarget ? colorTarget : healthFill;
            if (g) g.color = s == 2 ? lowColor : s == 1 ? midColor : fullColor;
        }
        if (portrait)
        {
            var sp = s == 2 ? portraitLow : s == 1 ? portraitMid : portraitFull;
            if (sp) portrait.sprite = sp;
        }
    }

    void Update()
    {
        float step = speed * Time.unscaledDeltaTime;
        if (healthFill) healthFill.fillAmount = Mathf.MoveTowards(healthFill.fillAmount, hpTarget, step);
    }
}
