using UnityEngine;

// Настройка света: солнце, общий свет и туман. Из таких пресетов собирается свет локации
// (LocationLighting): обычный, во время боя, на боссе, в отдельных зонах (LightZone).
[CreateAssetMenu(menuName = "Game/Lighting Preset")]
public class LightingPreset : ScriptableObject
{
    [Header("Солнце (Directional Light)")]
    public Color sunColor = Color.white;
    [Min(0f)] public float sunIntensity = 1.5f;
    [Tooltip("Поворот солнца: X — высота над горизонтом (меньше = закат), Y — сторона света")]
    public Vector3 sunRotation = new Vector3(50f, 330f, 0f);

    [Header("Общий свет от неба")]
    [Tooltip("Насколько светлые тени (1 — как в настройках сцены)")]
    [Range(0f, 2f)] public float ambientIntensity = 1f;

    [Header("Туман")]
    public bool fog;
    public Color fogColor = new Color(0.7f, 0.75f, 0.8f);
    [Tooltip("Плотность тумана (0.005 — лёгкая дымка, 0.03 — густой)")]
    [Range(0f, 0.1f)] public float fogDensity = 0.01f;
}
