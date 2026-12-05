using System.Collections.Generic;
using UnityEngine;

// Свет локации. Один на сцену (вешается, например, на Directional Light).
// Плавно меняет солнце, общий свет и туман:
//   обычный свет — Start Preset (пусто = как настроено в сцене);
//   в зоне (LightZone) — пресет зоны;
//   пока идёт бой в комнате — Fight Preset; на боссе — Boss Preset.
// После победы в комнате свет возвращается к обычному (или к зоне, где стоит героиня).
public class LocationLighting : MonoBehaviour
{
    public static LocationLighting I;

    [Tooltip("Солнце. Пусто — главный направленный свет сцены")]
    public Light sun;
    [Tooltip("Свет локации с самого начала. Пусто — оставить как настроено в сцене")]
    public LightingPreset startPreset;
    [Tooltip("Свет во время боя в обычной комнате (пусто — не менять)")]
    public LightingPreset fightPreset;
    [Tooltip("Свет во время боя с боссом (пусто — не менять)")]
    public LightingPreset bossPreset;
    [Tooltip("За сколько секунд свет переходит к новому")]
    public float blendTime = 2.5f;

    LightingPreset basePreset;                       // обычный свет локации
    LightingPreset roomPreset;                       // бой (важнее зон)
    readonly List<LightingPreset> zones = new List<LightingPreset>();

    LightingPreset target;
    // откуда идёт переход
    Color fromSunColor, fromFogColor;
    float fromSunIntensity, fromAmbient, fromFogDensity;
    Quaternion fromSunRot;
    float t = 1f;

    void Awake()
    {
        I = this;
        if (!sun) sun = RenderSettings.sun;
        if (!sun)
            foreach (var l in FindObjectsByType<Light>(FindObjectsSortMode.None))
                if (l.type == LightType.Directional) { sun = l; break; }

        // запоминаем свет сцены как обычный, если пресет не задан
        basePreset = startPreset ? startPreset : Capture();
        Apply(basePreset, 1f, true);
        target = basePreset;
    }

    void OnEnable()
    {
        EncounterRoom.OnRoomStarted += RoomStarted;
        EncounterRoom.OnRoomCleared += RoomCleared;
    }

    void OnDisable()
    {
        EncounterRoom.OnRoomStarted -= RoomStarted;
        EncounterRoom.OnRoomCleared -= RoomCleared;
    }

    void OnDestroy() { if (I == this) I = null; }

    void RoomStarted(EncounterRoom room)
    {
        var p = room.isBoss ? bossPreset : fightPreset;
        if (!p) return;
        roomPreset = p;
        Refresh();
    }

    void RoomCleared(EncounterRoom room)
    {
        roomPreset = null;
        Refresh();
    }

    // героиня вошла в зону / вышла из неё (LightZone)
    public void EnterZone(LightingPreset p)
    {
        if (!p) return;
        zones.Remove(p);
        zones.Add(p);
        Refresh();
    }

    public void ExitZone(LightingPreset p)
    {
        if (zones.Remove(p)) Refresh();
    }

    void Refresh()
    {
        var want = roomPreset ? roomPreset : zones.Count > 0 ? zones[zones.Count - 1] : basePreset;
        if (want == target) return;
        target = want;
        // начинаем переход с того, что сейчас на экране
        if (sun)
        {
            fromSunColor = sun.color;
            fromSunIntensity = sun.intensity;
            fromSunRot = sun.transform.rotation;
        }
        fromAmbient = RenderSettings.ambientIntensity;
        fromFogColor = RenderSettings.fogColor;
        fromFogDensity = RenderSettings.fog ? RenderSettings.fogDensity : 0f;
        t = 0f;
    }

    void Update()
    {
        if (t >= 1f || !target) return;
        // реальное время: свет меняется, даже пока игра на паузе (экран улучшений после боя)
        t = blendTime > 0f ? Mathf.Min(1f, t + Time.unscaledDeltaTime / blendTime) : 1f;
        Apply(target, Mathf.SmoothStep(0f, 1f, t), false);
    }

    void Apply(LightingPreset p, float k, bool instant)
    {
        if (sun)
        {
            Quaternion rot = Quaternion.Euler(p.sunRotation);
            sun.color = instant ? p.sunColor : Color.Lerp(fromSunColor, p.sunColor, k);
            sun.intensity = instant ? p.sunIntensity : Mathf.Lerp(fromSunIntensity, p.sunIntensity, k);
            sun.transform.rotation = instant ? rot : Quaternion.Slerp(fromSunRot, rot, k);
        }
        RenderSettings.ambientIntensity = instant ? p.ambientIntensity : Mathf.Lerp(fromAmbient, p.ambientIntensity, k);

        // туман: «выключен» = плотность 0, так переход плавный в обе стороны
        float density = p.fog ? p.fogDensity : 0f;
        float d = instant ? density : Mathf.Lerp(fromFogDensity, density, k);
        RenderSettings.fogMode = FogMode.ExponentialSquared;
        RenderSettings.fogColor = instant ? p.fogColor : Color.Lerp(fromFogColor, p.fogColor, k);
        RenderSettings.fogDensity = d;
        RenderSettings.fog = d > 0.0001f;
    }

    // текущий свет сцены как пресет (в память, не в файл)
    LightingPreset Capture()
    {
        var p = ScriptableObject.CreateInstance<LightingPreset>();
        p.name = "SceneLight";
        if (sun)
        {
            p.sunColor = sun.color;
            p.sunIntensity = sun.intensity;
            p.sunRotation = sun.transform.eulerAngles;
        }
        p.ambientIntensity = RenderSettings.ambientIntensity;
        p.fog = RenderSettings.fog;
        p.fogColor = RenderSettings.fogColor;
        p.fogDensity = RenderSettings.fogMode == FogMode.Linear ? 0.01f : RenderSettings.fogDensity;
        return p;
    }
}
