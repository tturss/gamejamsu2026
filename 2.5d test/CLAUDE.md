# Проект: 2.5D рогалик с кубиками (Unity 6, гейм-джем, тема D&D, птицы)

Героиня — сойка Блю-Джей. Все забеги начинаются в лобби у Куропатки, оттуда три двери в биомы
(лес, джунгли, пляж), после трёх боссов — четвёртая дверь к брату (Барли) и Харпиону.

## Кто пользователь
Новичок в Unity. Отвечай по-русски, коротко и по делу. Если правку в сцене можно сделать самому
через редактор (unity-mcp, см. ниже) — делай сам и сохраняй, а не пиши шаги для Inspector.
Если что-то должен сделать сам пользователь — пошаговая инструкция (объект, компонент, поле).

## Жёсткие правила
- Арт рисует только команда. Не генерируй и не ищи картинки, не предлагай ИИ для визуала.
  Если картинки нет — заглушка (капсула, куб, текст PLACEHOLDER). Готовые картинки из `Assets/arts` использовать можно.
- Тексты, которых нет в сценарии, — `PLACEHOLDER` в данных. Игроку на экране заглушки не показываются
  (TextStub: реплика пропускается, надпись пустая). Слово-заглушку ИМЯ оставлять как есть.
  Организация и гвардия называются «Металлический Коготь» (вместо НАЗВАНИЕ).
- Не правь .unity, .prefab, .meta, .asset как текст. Только через API редактора (RunCommand) или руками пользователя.
- Не переименовывай и не перемещай файлы (ломаются GUID). Имя файла = имя класса. Скрипты — в `Assets/scripts`.
- Только Input System (Keyboard.current, Mouse.current). Не `UnityEngine.Input`.
- Анимации героя — `anim.CrossFade` по имени состояния, урон по таймеру, без Animation Events.
  Animator висит на дочернем объекте `Sprite`.
- Данные в ScriptableObject, состояние забега в RunState, связь систем через C#-события. Один публичный класс на файл.
- Комментарии по-русски, идентификаторы по-английски. Пакеты не добавлять без согласования.
- В коммитах и GDD не упоминать Claude/ИИ-инструменты. Коммитить только когда попросят.

## Как работать с Unity (unity-mcp)
Unity запущен у пользователя, к нему подключён unity-mcp. Главный инструмент — `Unity_RunCommand`
(C#-скрипт в редакторе), плюс `Unity_GetConsoleLogs`.
- Класс строго `internal class CommandScript : IRunCommand`, метод `Execute(ExecutionResult result)`.
  Без System.Reflection и Regex. `result.Log(строка)` — без форматирования.
- Перед сохранением сцены проверяй `EditorApplication.isPlaying`. Сцена: `EditorSceneManager.OpenScene` → правки →
  `MarkSceneDirty` + `SaveScene`. Префаб: `PrefabUtility.LoadPrefabContents` → правки → `SaveAsPrefabAsset` → `UnloadPrefabContents`.
- `GetComponent<T>() ?? AddComponent<T>()` в редакторе может не сработать (фальшивый null) — проверяй через `if (!c)`.
- `UnityEngine.UI.Image` писать полностью (в RunCommand `Image` конфликтует с пространством имён).
- После правки .cs: `AssetDatabase.Refresh()`, потом отдельной командой Bash `sleep 20` (одна команда sleep, без цепочек),
  затем проверить консоль на ошибки.
- Play Mode: `EditorApplication.isPlaying = true`, подождать ~10 с. Сцены в игре — `SceneManager.LoadScene`.
  Клавиатуру симулировать нельзя: диалог листать `DialogueUI.I.SendMessage("Advance")`, кнопки — `button.onClick.Invoke()`,
  ходьбу — `PlayerController.botControl/botMove` (выключив BalanceBot), урон — `Health.TakeDamage`.
- Скриншоты: временная Camera → RenderTexture → PNG в scratchpad, потом смотреть файл.
- Перед тестом сохраняй PlayerPrefs (EditorPrefs как бэкап) и восстанавливай после. После проверки выходи из Play Mode.

## Сцены (Build order)
Intro (видео `Assets/Video/introvideo.mp4`) → MainMenu → ClassSelect (меч / перчатки / посох) → **Lobby** →
биомы `Forest (mini)`, `Jungle`, `Beach`. `Game.unity` — старая тестовая сцена.
В каждой сцене префабы `Assets/prefabs/Core/PlayerRig` и `GameSystems` (Managers, Canvas с HUD/диалогами/книгой баффов).

## Карта систем
- **Забег:** RunManager (startBranch −1 лобби, 0/1/2 биомы; ReturnToLobby), EncounterRoom (комнаты, isBoss, bossName,
  OnRoomCleared), LobbyDoor (дверь в биом), TeleportDoor (простой телепорт), StatRollUI (кубики = HP/ATK/SPD).
- **Боёвка:** PlayerCombat (WeaponSO, classWeapons), PlayerStats, Health, EnemyAI, боссы Boss1 Филлип (сова, лес),
  Boss2 Рако (тураку, джунгли, на полоске «Свидетель Ренессанса»), Boss3 Наследница Моря (цапля, пляж, клоны),
  BrotherBoss (брат Барли, финал).
- **Баффы:** BuffSO в `Assets/Buffs`, BuffScreen (книга): 1 общий + баффы только для оружия в руках + 1 стат. PlayerBuffs — эффекты.
- **Ульты:** UltimateSO в `Assets/Ultimates` (Forest = Guard, Jungle = Explode, Beach = Heal, Chick = курапатёнок),
  PlayerUltimate (Q — применить, 1–4 — выбрать; сохранение `owned_ults`), UltBird (птички), UltimateBarUI (4 слота).
  Курапатёнок появляется 4-й ультой, если куплено зелье и есть 3 ульты; он толкает других птичек — они 2 с не работают.
- **Диалоги:** DialogueSO в `Assets/Dialogues` (lines: speakerName, portrait, portraitOnRight, text; choices; next).
  DialogueUI (Play, IsOpen, события OnDialogueEnded/OnChoiceMade), NpcInteract (E — говорить, LastTalked),
  BossDialogue (intro/defeat у боссов). Героиня в диалогах «Блю-Джей», портрет слева (portraitOnRight = false).
- **Сюжет:** StoryProgress (PlayerPrefs `story_*`: IntroDone, BiomeEntered, BossBeaten(0–2), PendingReturn,
  FinalUnlocked, FinalDone), StoryDirector (в GameSystems: фраза при первом входе в биом, отметка победы над боссом),
  StoryGate (включает объекты по флагу), PartridgeCompanion (Куропатка в лобби: интро, разговоры после биомов,
  финальный разговор, скины, курапатёнок), FinalBattle (тронный зал: после победы над братом — FinalDone и возврат в лобби).
- **Лавка Кена (пляж):** AuctionNpc (приз в PlayerPrefs `auction_prize`, один на всю игру), ShopItem
  (skin_feet / skin_dude / skin_winter / potion), CoinBank (монетки, `coins_collected` / `coins_spent`).
- **Финал и меню:** FinalBattle после боя с братом — CG (поле Cg Image, пусто = чёрный фон) + диалог `Final_CG`, затемнение,
  возврат в лобби. LoadingScreen.Load(сцена) вместо SceneManager.LoadScene (чёрный экран, крутится Куропатка; префаб
  `Assets/Resources/LoadingScreen`). ArtbookUI — мини-артбук в Extras главного меню (картинки из `Assets/EXTRACONTENT ARTBOOK`).
- **Прочее:** SpriteGrounder (ставит спрайт ногами на пол), SpriteFlipbook (покадровая анимация без Animator),
  Billboard, MusicManager, UISound / AttackSound, DungeonMaster, HitboxDebug (F5).

## Лобби (Lobby.unity)
Diorama (пол ≈ y −199.12), Partridge на гнезде + Chick (виден, если куплено зелье), LobbyLogic: LobbySpawn,
Door1–3 (картинки forest/jungle/beach_door), Door4 к брату (появляется по StoryGate AllBossesBeaten, картинки нет),
BrotherNPC (после финала). ThroneRoom далеко за стенами (z ≈ 300): трон, анимированный Харпион, Brother, DoorBack, FinalBattle.

## Отладочные клавиши (DebugKeys)
Только в редакторе и Development Build, экранной панели нет. F1 лечение, F2 убить врагов, F4 +2 ко всем статам, F5 хитбоксы, F6 триггеры, F7 бессмертие, F8 всё оружие,
F9 стереть ульты и сюжет, F10 в лобби, F11 замедление, F12 сразу открыть дверь к брату.

## Что ещё не сделано / заглушки
- Тексты вне сценария (`Story_Talk*`, `Story_AfterEnd`, `Brother_Lobby`, `*_Done`, `Bard_Lose`, `Shop_*`, реплики рассказчика
  и табло боссов) написаны как временные шуточные — команда может заменить.
- Картинка для 4-й двери — нет. CG после финала — нет (FinalBattle → Cg Image в Lobby/ThroneRoom).
- GDD.md восстановлен из коммита 49b2798 (при merge 2580c22 он обнулился). GDD описывает раннюю версию игры
  (до лобби, биомов, сюжета и ульт) — актуальное устройство смотри в этом файле и в коде.
  Тест-план — раздел 19, подводные камни — раздел 20 (баг повторного оглушения уже исправлен).

## Как проверять и отчитываться
1. Проверь сам в Play Mode через RunCommand: консоль без ошибок, скриншот, если важен вид.
2. В ответе: что сделано и проверено, список изменённых файлов, поля Inspector (если ничего — так и скажи).
3. Попроси прислать ошибки из Console и результат теста из GDD, раздел 19.
