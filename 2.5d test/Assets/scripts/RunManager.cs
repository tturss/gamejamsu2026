using System;
using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// Ведёт забег: лобби с тремя дверями -> биом (2 комнаты с врагами) -> босс -> обратно в лобби.
// После обычной комнаты — выбор баффа (книга баффов), после босса — ульта (навсегда). Между комнатами лечение.
// Забег начинается при входе в биом. Баффы копятся до победы над боссом, потом в лобби сбрасываются.
// Боссов можно проходить снова: из лобби в любой биом можно войти ещё раз.
// Смерть — сцена начинается заново, баффы тоже пропадают.
public class RunManager : MonoBehaviour
{
    public static RunManager I;

    public PlayerController player;
    public Transform lobbySpawn;
    public LobbyDoor[] doors;              // 3 двери, индекс = номер ветки
    public StatRollUI statRoll;
    [Tooltip("Старый выбор улучшений. Используется, только если Buff Screen пустой")]
    public UpgradeScreen upgradeScreen;
    [Tooltip("Книга баффов после каждой обычной комнаты")]
    public BuffScreen buffScreen;
    public GameObject victoryUI, defeatUI;

    [Range(0f, 1f)] public float healBetweenRooms = 0.1f;   // 10% от макс. HP после каждой комнаты
    [Tooltip("-1 — сцена начинается в лобби. 0/1/2 — сцена сама является веткой (лес, джунгли, пляж): забег начинается сразу")]
    public int startBranch = -1;
    [Tooltip("Сцена лобби: сюда героиня возвращается после победы над боссом")]
    public string lobbyScene = "Lobby";
    [Tooltip("Через сколько секунд после победы над боссом (и после его последних слов) — обратно в лобби")]
    public float returnDelay = 2.5f;

    bool[] branchDone;
    bool over;
    public bool IsOver => over;
    // Где сейчас героиня: -1 — лобби, 0/1/2 — ветка (лес, джунгли, пляж). Нужно для звука шагов
    public int CurrentBranch { get; private set; } = -1;
    public static event Action<int> OnLocationChanged;            // победа или поражение показаны
    Health hp;

    void Awake() { I = this; }

    void Start()
    {
        Time.timeScale = 1f;
        FindMissing();
        branchDone = new bool[doors.Length];
        if (victoryUI) victoryUI.SetActive(false);
        if (defeatUI) defeatUI.SetActive(false);
        if (upgradeScreen) upgradeScreen.gameObject.SetActive(false);
        if (buffScreen) buffScreen.gameObject.SetActive(false);
        WireRestart(victoryUI); WireRestart(defeatUI);

        hp = player.GetComponent<Health>();
        hp.OnDied += () =>
        {
            if (over) return;
            over = true;
            if (defeatUI) defeatUI.SetActive(true);
            if (DungeonMaster.I) DungeonMaster.I.Say("Критический провал. Перья в разные стороны.", "Сойка пала. Куропатка уже считает, сколько ты ей должна.", "Кубики тебя не любят. Сегодня.");
        };
        if (lobbySpawn) player.Teleport(lobbySpawn.position, lobbySpawn.rotation);
        SetLocation(startBranch);
        if (startBranch >= 0 && RunState.I) RunState.I.ResetRun();
    }

    // Пустые поля (например, в новой сцене) ищем сами: героиню, двери лобби, точку появления в лобби
    void FindMissing()
    {
        if (!player) player = FindAnyObjectByType<PlayerController>();
        // в префабе GameSystems двери могут остаться пустыми ссылками (сцена без лобби)
        if (doors == null || doors.Length == 0 || System.Array.TrueForAll(doors, d => !d))
        {
            doors = FindObjectsByType<LobbyDoor>(FindObjectsInactive.Include);
            System.Array.Sort(doors, (x, y) => x.branch.CompareTo(y.branch));
        }
        if (!lobbySpawn)
        {
            var g = GameObject.Find("LobbySpawn");
            if (g) lobbySpawn = g.transform;
        }
        if (!statRoll) statRoll = FindAnyObjectByType<StatRollUI>(FindObjectsInactive.Include);
        if (!buffScreen) buffScreen = FindAnyObjectByType<BuffScreen>(FindObjectsInactive.Include);
    }

    void SetLocation(int branch)
    {
        CurrentBranch = branch;
        OnLocationChanged?.Invoke(branch);
    }

    void WireRestart(GameObject panel)
    {
        if (!panel) return;
        // кнопки со SceneButton (например, Exit в меню) делают своё действие, а не рестарт
        foreach (var b in panel.GetComponentsInChildren<Button>(true))
            if (!b.GetComponent<SceneButton>()) b.onClick.AddListener(Restart);
    }

    public bool IsBranchDone(int b) => branchDone != null && b >= 0 && b < branchDone.Length && branchDone[b];

    public void EnterBranch(int branch, Vector3 destination)
    {
        player.Teleport(destination);
        SetLocation(branch);
        if (RunState.I) RunState.I.ResetRun();     // новый забег — с чистого листа
        if (DungeonMaster.I) DungeonMaster.I.Say("Новый забег. Бросай инициативу.", "Ты входишь в подземелье. Пахнет приключениями и немного птичьим кормом.", "Мастер потирает лапки.");
    }

    // Герой зашёл в комнату: враги появляются, кидаются три d20
    public void BeginEncounter(EncounterRoom room)
    {
        if (PlayerCombat.I) PlayerCombat.I.Locked = true;
        room.SpawnEnemies();
        if (statRoll)
            statRoll.Show((h, a, s) =>
            {
                if (PlayerStats.I) PlayerStats.I.Apply(h, a, s);
                if (PlayerCombat.I) PlayerCombat.I.Locked = false;
                if (PlayerBuffs.I) PlayerBuffs.I.FightStarted();
            });
        else
        {
            if (PlayerCombat.I) PlayerCombat.I.Locked = false;
            if (PlayerBuffs.I) PlayerBuffs.I.FightStarted();
        }
    }

    public void EncounterCleared(EncounterRoom room)
    {
        if (over) return;
        float heal = healBetweenRooms + (RunState.I ? RunState.I.healBonus : 0f);
        hp.Heal(Mathf.Max(1f, Mathf.Ceil(hp.maxHealth * heal)));   // HP маленькие (1–20), лечим хотя бы 1

        if (room.isBoss)
        {
            // с босса падает ульта — она остаётся навсегда. Оружие одно на весь забег (выбрано в меню классов)
            if (PlayerUltimate.I) PlayerUltimate.I.AddUlt(room.bossUlt);
            if (room.branch >= 0 && room.branch < branchDone.Length) branchDone[room.branch] = true;
            if (DungeonMaster.I) DungeonMaster.I.Say("Босс повержен! Бард уже сочиняет кривую балладу.", "Натуральная двадцатка! Босс отправлен в нокаут.");
            StartCoroutine(BackToLobbyAfterBoss());
            return;
        }
        if (DungeonMaster.I) DungeonMaster.I.Say("Комната зачищена. Можно выдохнуть.", "Чисто. Даже слишком.", "Враги кончились. Опыт — нет.");
        if (buffScreen) buffScreen.Show(null);
        else if (upgradeScreen) upgradeScreen.Show(null);
    }

    // Победа над боссом: ждём, пока он договорит, и возвращаемся в лобби (баффы там сбрасываются)
    IEnumerator BackToLobbyAfterBoss()
    {
        yield return new WaitForSecondsRealtime(0.5f);
        while (DialogueUI.IsOpen || Time.timeScale == 0f) yield return null;
        yield return new WaitForSecondsRealtime(returnDelay);
        while (DialogueUI.IsOpen) yield return null;
        if (hp && hp.IsDead) yield break;
        ReturnToLobby();
    }

    public void ReturnToLobby()
    {
        // биом — отдельная сцена: загружаем лобби (новая сцена — забег с чистого листа)
        if (startBranch >= 0 && !string.IsNullOrEmpty(lobbyScene) && SceneManager.GetActiveScene().name != lobbyScene)
        {
            over = true;
            Time.timeScale = 1f;
            LoadingScreen.Load(lobbyScene);
            return;
        }
        if (lobbySpawn) player.Teleport(lobbySpawn.position, lobbySpawn.rotation);
        SetLocation(-1);
        if (RunState.I) RunState.I.ResetRun();     // забег окончен — баффы снимаются
        hp.Heal(hp.maxHealth);                     // в лобби здоровье восстанавливается полностью
        if (DungeonMaster.I) DungeonMaster.I.Say("Снова в лобби. Куропатка делает вид, что не волновалась.", "Привал. Перья пригладить, раны зализать.");
    }

    public void Restart()
    {
        Time.timeScale = 1f;
        LoadingScreen.Load(SceneManager.GetActiveScene().buildIndex);
    }
}
