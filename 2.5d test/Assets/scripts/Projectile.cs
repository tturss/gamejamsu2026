using UnityEngine;

// Снаряд лучника: Collider с Is Trigger и Rigidbody с Is Kinematic
public class Projectile : MonoBehaviour
{
    public float speed = 12f, damage = 10f, life = 4f;
    void Start() => Destroy(gameObject, life);
    void Update() => transform.position += transform.forward * speed * Time.deltaTime;
    void OnTriggerEnter(Collider c)
    {
        if (c.CompareTag("Player") && c.TryGetComponent(out Health h)) { h.TakeDamage(damage); Destroy(gameObject); }
    }
}
