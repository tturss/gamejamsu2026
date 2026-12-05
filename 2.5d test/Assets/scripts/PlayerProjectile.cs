using System.Collections.Generic;
using UnityEngine;

// Снаряд героя (посох): летит прямо, бьёт первого врага, исчезает о стену или по таймеру.
// С баффом «Двух воробьёв одним выстрелом» после попадания отскакивает к следующему врагу.
// Нужны Collider с Is Trigger и Rigidbody с Is Kinematic.
public class PlayerProjectile : MonoBehaviour
{
    public float speed = 18f;
    public float life = 1.5f;
    [Tooltip("Сколько раз снаряд отскакивает к следующему врагу (ставит PlayerCombat по баффу)")]
    public int bounces;
    [Tooltip("Как далеко ищет следующего врага, метры")]
    public float bounceRadius = 10f;

    float damage, stun, knockback;
    LayerMask enemyMask;
    Vector3 dir = Vector3.forward;
    bool done;
    float dieAt;
    readonly HashSet<Health> hit = new HashSet<Health>();

    // Вызывает PlayerCombat сразу после создания
    // stunTime > 0 — снаряд оглушает врага на столько секунд (тяжёлый выстрел)
    public void Launch(Vector3 direction, float dmg, float stunTime, float push, float spd, float lifeTime, LayerMask mask)
    {
        dir = direction.normalized;
        damage = dmg; stun = stunTime; knockback = push;
        speed = spd; life = lifeTime; enemyMask = mask;
        transform.rotation = Quaternion.LookRotation(dir);
        dieAt = Time.time + life;
    }

    void Update()
    {
        transform.position += dir * speed * Time.deltaTime;
        if (Time.time >= dieAt) Destroy(gameObject);
    }

    void OnTriggerEnter(Collider c)
    {
        if (done || c.isTrigger || c.CompareTag("Player")) return;
        bool isEnemy = ((1 << c.gameObject.layer) & enemyMask) != 0;
        if (!isEnemy) { done = true; Destroy(gameObject); return; }   // стена, ворота — исчезаем

        var h = c.GetComponentInParent<Health>();
        if (!h || h.IsDead || hit.Contains(h)) return;
        hit.Add(h);
        done = true;
        var buffs = PlayerBuffs.I;
        h.TakeDamage(buffs ? damage * buffs.TargetMul(h) : damage);
        if (buffs) buffs.RegisterHit();
        var ai = h.GetComponent<EnemyAI>();
        if (ai)
        {
            ai.OnHit(transform.position - dir, knockback);
            if (stun > 0f) ai.Stun(stun);
        }
        if (bounces > 0 && Bounce()) return;
        Destroy(gameObject);
    }

    // рикошет: летим к ближайшему врагу, в которого ещё не попали
    bool Bounce()
    {
        Collider best = null; float bestDist = float.MaxValue;
        foreach (var c in Physics.OverlapSphere(transform.position, bounceRadius, enemyMask))
        {
            var h = c.GetComponentInParent<Health>();
            if (!h || h.IsDead || hit.Contains(h)) continue;
            float d = (c.bounds.center - transform.position).sqrMagnitude;
            if (d < bestDist) { bestDist = d; best = c; }
        }
        if (!best) return false;
        bounces--;
        dir = (best.bounds.center - transform.position).normalized;
        transform.rotation = Quaternion.LookRotation(dir);
        dieAt = Time.time + life;
        done = false;
        return true;
    }
}
