using UnityEngine;
using UnityEngine.Rendering;

// Настоящая тень от спрайта героини. Вешается на объект Sprite (рядом с SpriteRenderer и Animator).
// Создаёт невидимую копию спрайта, которая только отбрасывает тень (материал SpriteShadow).
// Копия всегда повёрнута лицом к солнцу — так тень на земле не сплющивается, куда бы ни смотрела камера.
[RequireComponent(typeof(SpriteRenderer))]
[DefaultExecutionOrder(100)]   // после Billboard: он поворачивает спрайт, а мы потом разворачиваем копию к солнцу
public class SpriteShadow : MonoBehaviour
{
    [Tooltip("Материал SpriteShadow (шейдер Custom/SpriteShadowCaster)")]
    public Material shadowMaterial;
    [Tooltip("Солнце. Пусто — берётся главный направленный свет сцены")]
    public Light sun;
    [Tooltip("На сколько метров копия утоплена в землю — чтобы тень точно касалась ног")]
    public float sink = 0.04f;

    SpriteRenderer source, caster;

    void Start()
    {
        source = GetComponent<SpriteRenderer>();
        if (!shadowMaterial) { enabled = false; return; }
        var go = new GameObject("ShadowCaster");
        go.transform.SetParent(transform, false);
        caster = go.AddComponent<SpriteRenderer>();
        caster.sharedMaterial = shadowMaterial;
        caster.shadowCastingMode = ShadowCastingMode.ShadowsOnly;   // сам не виден, только тень
        caster.receiveShadows = false;
        if (!sun) sun = FindSun();
    }

    void LateUpdate()
    {
        if (!caster) return;
        caster.sprite = source.sprite;
        caster.flipX = source.flipX;
        caster.flipY = source.flipY;
        caster.enabled = source.enabled && source.sprite;
        caster.transform.position = transform.position + Vector3.down * sink;
        if (!sun) return;
        // поворачиваем копию лицом к солнцу (только вокруг вертикали)
        Vector3 d = sun.transform.forward; d.y = 0f;
        if (d.sqrMagnitude > 0.0001f) caster.transform.rotation = Quaternion.LookRotation(d);
    }

    static Light FindSun()
    {
        if (RenderSettings.sun) return RenderSettings.sun;
        foreach (var l in FindObjectsByType<Light>(FindObjectsSortMode.None))
            if (l.type == LightType.Directional && l.isActiveAndEnabled) return l;
        return null;
    }
}
