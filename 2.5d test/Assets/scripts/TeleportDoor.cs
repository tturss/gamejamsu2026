using UnityEngine;

// Простая дверь-телепорт: героиня входит в триггер и переносится в точку Destination.
// Не начинает забег и не трогает баффы (в отличие от LobbyDoor). Подходит для комнаты барда:
// одна дверь в лобби ведёт в комнату, вторая в комнате — обратно в лобби.
[RequireComponent(typeof(BoxCollider))]
public class TeleportDoor : MonoBehaviour
{
    [Tooltip("Куда переносит героиню (пустой объект в нужном месте)")]
    public Transform destination;

    void Reset() => GetComponent<BoxCollider>().isTrigger = true;

    void OnTriggerEnter(Collider c)
    {
        if (!destination || !c.CompareTag("Player")) return;
        if (c.TryGetComponent(out PlayerController pc)) pc.Teleport(destination.position);
    }
}
