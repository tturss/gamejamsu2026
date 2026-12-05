using UnityEngine;

// Монетка на уровне: крутится и покачивается, героиня проходит сквозь неё — монетка в копилке (CoinBank).
// У каждой монетки свой Coin Id (например forest_1): по нему игра помнит, что эту монетку уже нашли.
// Уже найденная монетка при загрузке сцены просто не появляется.
[RequireComponent(typeof(SphereCollider))]
public class CoinPickup : MonoBehaviour
{
    [Tooltip("Уникальное имя монетки (у двух монеток не должно совпадать): forest_1, jungle_1, beach_1…")]
    public string coinId = "PLACEHOLDER";
    [Tooltip("Картинка монетки (дочерний объект со SpriteRenderer)")]
    public Transform visual;
    [Tooltip("Насколько монетка качается вверх-вниз, метры")]
    public float bobHeight = 0.15f;
    [Tooltip("Как быстро качается (раз в секунду)")]
    public float bobSpeed = 1.2f;
    [Tooltip("Звук подбора (можно оставить пустым)")]
    public AudioClip pickupSound;
    [Range(0f, 1f)] public float pickupVolume = 0.8f;

    Vector3 visualStart;

    void Reset() => GetComponent<SphereCollider>().isTrigger = true;

    void Start()
    {
        if (CoinBank.IsCollected(coinId)) { Destroy(gameObject); return; }
        if (visual) visualStart = visual.localPosition;
    }

    void Update()
    {
        if (!visual) return;
        visual.localPosition = visualStart + Vector3.up * Mathf.Sin(Time.time * bobSpeed * Mathf.PI * 2f) * bobHeight;
    }

    void OnTriggerEnter(Collider c)
    {
        if (!c.CompareTag("Player")) return;
        CoinBank.Collect(coinId);
        DamagePopup.SpawnText(transform.position + Vector3.up * 1.2f, "+1", new Color(1f, 0.85f, 0.35f));
        if (pickupSound) AudioSource.PlayClipAtPoint(pickupSound, transform.position, pickupVolume);
        Destroy(gameObject);
    }
}
