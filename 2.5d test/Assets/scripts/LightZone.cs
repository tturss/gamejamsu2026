using UnityEngine;

// Зона со своим светом: героиня заходит внутрь — свет локации плавно меняется на Preset,
// выходит — возвращается обратно. Нужен BoxCollider с галочкой Is Trigger.
[RequireComponent(typeof(BoxCollider))]
public class LightZone : MonoBehaviour
{
    [Tooltip("Свет внутри зоны")]
    public LightingPreset preset;

    void Reset() => GetComponent<BoxCollider>().isTrigger = true;

    void OnTriggerEnter(Collider c)
    {
        if (c.CompareTag("Player") && LocationLighting.I) LocationLighting.I.EnterZone(preset);
    }

    void OnTriggerExit(Collider c)
    {
        if (c.CompareTag("Player") && LocationLighting.I) LocationLighting.I.ExitZone(preset);
    }
}
