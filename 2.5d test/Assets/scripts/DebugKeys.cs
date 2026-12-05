using UnityEngine;
using UnityEngine.InputSystem;

// ОТЛАДКА (работает только в редакторе и в Development Build). Экранной панели нет — только клавиши:
// F1 полное HP       F2 убить всех врагов     F3 +1 переброс        F4 +2 ко всем кубам
// F5 хитбоксы         F6 триггеры              F7 бессмертие         F8 выдать всё оружие
// F9 стереть ульты и сюжет                     F10 в лобби           F11 замедление x0.25   F12 открыть дверь к брату
public class DebugKeys : MonoBehaviour
{
#if UNITY_EDITOR || DEVELOPMENT_BUILD
    bool slowMo;

    void Update()
    {
        var kb = Keyboard.current; var s = RunState.I;
        if (kb == null) return;
        var hp = PlayerStats.I ? PlayerStats.I.GetComponent<Health>() : null;

        if (kb.f1Key.wasPressedThisFrame && hp) hp.Heal(hp.maxHealth);
        if (kb.f2Key.wasPressedThisFrame)
            foreach (var e in FindObjectsByType<EnemyAI>()) e.GetComponent<Health>().TakeDamage(99999);
        if (kb.f3Key.wasPressedThisFrame && s) s.rerollsPerRoom++;
        if (kb.f4Key.wasPressedThisFrame && s)
        {
            s.hpBonus += 2; s.attackBonus += 2; s.speedBonus += 2;
            if (PlayerStats.I) PlayerStats.I.Refresh();
        }
        if (kb.f5Key.wasPressedThisFrame && HitboxDebug.I) HitboxDebug.I.showHitboxes = !HitboxDebug.I.showHitboxes;
        if (kb.f6Key.wasPressedThisFrame && HitboxDebug.I) HitboxDebug.I.showTriggers = !HitboxDebug.I.showTriggers;
        if (kb.f7Key.wasPressedThisFrame && hp) hp.godMode = !hp.godMode;
        if (kb.f8Key.wasPressedThisFrame && PlayerCombat.I && PlayerCombat.I.allWeapons != null)
            foreach (var w in PlayerCombat.I.allWeapons) PlayerCombat.I.AddWeapon(w);
        if (kb.f9Key.wasPressedThisFrame) { PlayerCombat.ClearSaved(); PlayerUltimate.ClearSaved(); StoryProgress.ResetAll(); }
        if (kb.f12Key.wasPressedThisFrame) StoryProgress.DebugUnlockFinal();
        if (kb.f10Key.wasPressedThisFrame && RunManager.I) RunManager.I.ReturnToLobby();
        if (kb.f11Key.wasPressedThisFrame)
        {
            slowMo = !slowMo;
            if (Time.timeScale > 0f) Time.timeScale = slowMo ? 0.25f : 1f;
        }
    }
#endif
}
