using System;
using UnityEngine;

// Копилка монеток. Монетки спрятаны по всем сценам (всего Total штук), каждая собирается один раз навсегда:
// хранится в PlayerPrefs и не пропадает после смерти и перезапуска игры (как оружие боссов).
// Тратятся на аукционе у чайки Кена (AuctionNpc).
public static class CoinBank
{
    public const int Total = 5;

    const string CollectedKey = "coins_collected";
    const string SpentKey = "coins_spent";
    const string CoinKeyPrefix = "coin_";

    // сколько монеток сейчас в кармане
    public static int Count => Mathf.Max(0, PlayerPrefs.GetInt(CollectedKey, 0) - PlayerPrefs.GetInt(SpentKey, 0));
    // сколько найдено за всё время (для счётчика «3/5»)
    public static int Found => PlayerPrefs.GetInt(CollectedKey, 0);

    // монетка с таким id уже подобрана или стало больше/меньше монеток
    public static event Action OnChanged;

    public static bool IsCollected(string id) => !string.IsNullOrEmpty(id) && PlayerPrefs.GetInt(CoinKeyPrefix + id, 0) == 1;

    public static void Collect(string id)
    {
        if (string.IsNullOrEmpty(id) || IsCollected(id)) return;
        PlayerPrefs.SetInt(CoinKeyPrefix + id, 1);
        PlayerPrefs.SetInt(CollectedKey, Found + 1);
        PlayerPrefs.Save();
        OnChanged?.Invoke();
    }

    // false — не хватает монеток
    public static bool Spend(int amount)
    {
        if (amount <= 0) return true;
        if (Count < amount) return false;
        PlayerPrefs.SetInt(SpentKey, PlayerPrefs.GetInt(SpentKey, 0) + amount);
        PlayerPrefs.Save();
        OnChanged?.Invoke();
        return true;
    }

    // отладка: стереть все монетки (найденные и потраченные). Id монеток нужно передать, чтобы их снова можно было найти
    public static void ResetAll(params string[] ids)
    {
        PlayerPrefs.DeleteKey(CollectedKey);
        PlayerPrefs.DeleteKey(SpentKey);
        if (ids != null) foreach (var id in ids) PlayerPrefs.DeleteKey(CoinKeyPrefix + id);
        PlayerPrefs.Save();
        OnChanged?.Invoke();
    }
}
