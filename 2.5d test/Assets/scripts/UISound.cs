using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using System.Collections.Generic;

// Звук нажатия на любую кнопку интерфейса. Один на сцену (например, в GameSystems, в главном меню, в выборе класса).
// Ловит клик мышью по активной кнопке — работает и для кнопок, которые появляются позже (книга баффов, пауза).
// Play2D — общий «плоский» звук интерфейса: живёт между сценами, поэтому щелчок не обрывается при загрузке сцены.
public class UISound : MonoBehaviour
{
    [Tooltip("Звук нажатия кнопки (выбор кнопок)")]
    public AudioClip clickSound;
    [Range(0f, 1f)] public float volume = 0.6f;
    [Tooltip("Разброс высоты звука, чтобы щелчки не звучали одинаково")]
    [Range(0f, 0.2f)] public float pitchJitter = 0.04f;

    static AudioSource src;
    static readonly List<RaycastResult> hits = new List<RaycastResult>();

    void Update()
    {
        var mouse = Mouse.current;
        if (mouse == null || !mouse.leftButton.wasPressedThisFrame || !clickSound) return;
        var es = EventSystem.current;
        if (!es) return;
        var data = new PointerEventData(es) { position = mouse.position.ReadValue() };
        hits.Clear();
        es.RaycastAll(data, hits);
        if (hits.Count == 0) return;
        // кнопка — самый верхний объект под курсором или его родитель
        var b = hits[0].gameObject.GetComponentInParent<Button>();
        if (b && b.IsInteractable()) Play2D(clickSound, volume, 1f + Random.Range(-pitchJitter, pitchJitter));
    }

    // Проиграть звук интерфейса (не зависит от паузы и смены сцены)
    public static void Play2D(AudioClip clip, float vol, float pitch = 1f)
    {
        if (!clip) return;
        if (!src)
        {
            var go = new GameObject("UISoundSource");
            DontDestroyOnLoad(go);
            src = go.AddComponent<AudioSource>();
            src.playOnAwake = false;
            src.spatialBlend = 0f;
            src.ignoreListenerPause = true;
        }
        src.pitch = pitch;
        src.PlayOneShot(clip, vol);
    }
}
