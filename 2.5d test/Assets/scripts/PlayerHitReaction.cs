using System.Collections;
using UnityEngine;

// Реакция героя на урон: анимация hit (если задана) или короткая красная вспышка спрайта
[RequireComponent(typeof(Health))]
public class PlayerHitReaction : MonoBehaviour
{
    public Animator anim;              // Animator на дочернем объекте Sprite
    [Tooltip("Имя состояния анимации «больно». Пусто = только вспышка (пока нет своего арта)")]
    public string hitState = "";
    public SpriteRenderer sprite;      // для вспышки
    public Color flashColor = new Color(1f, 0.35f, 0.35f);
    public float flashTime = 0.12f;

    float last = 1f;

    void Start()
    {
        if (!sprite && anim) sprite = anim.GetComponent<SpriteRenderer>();
        GetComponent<Health>().OnHealthChanged += v =>
        {
            if (v < last)
            {
                // во время удара или рывка анимацию не сбиваем — только вспышка
                bool busy = (PlayerCombat.I && PlayerCombat.I.IsAttacking)
                            || (TryGetComponent(out PlayerController pc) && pc.IsDashing);
                if (anim && !busy && !string.IsNullOrEmpty(hitState)) anim.CrossFade(hitState, 0.05f);
                if (sprite) { StopAllCoroutines(); StartCoroutine(Flash()); }
            }
            last = v;
        };
    }

    IEnumerator Flash()
    {
        var c = sprite.color;
        sprite.color = new Color(flashColor.r, flashColor.g, flashColor.b, c.a);
        yield return new WaitForSeconds(flashTime);
        sprite.color = new Color(1f, 1f, 1f, sprite.color.a);
    }
}
