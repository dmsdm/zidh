using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Zombies {
    /// <summary>
    /// Управляет партией: строит поле, рисует фишки и интерфейс,
    /// превращает клики в вызовы GameEngine.
    /// </summary>
    public class Game : MonoBehaviour {
        public static Game instance;

        [Header("Set Dynamically")]
        public GameEngine engine;

        private AlignTiles alignTiles;
        private readonly Dictionary<Hero, GameObject> heroTokens = new Dictionary<Hero, GameObject>();
        private readonly Dictionary<Monster, GameObject> monsterTokens = new Dictionary<Monster, GameObject>();
        private readonly Dictionary<Cell, GameObject> cardTokens = new Dictionary<Cell, GameObject>();
        private readonly Dictionary<Cell, GameObject> lootTokens = new Dictionary<Cell, GameObject>();

        private Hero tradePartner;
        private Vector2 logScroll;
        private bool stylesReady;
        private GUIStyle labelStyle;
        private GUIStyle boxStyle;
        private GUIStyle buttonStyle;
        private GUIStyle toggleStyle;
        private GUIStyle logStyle;
        private GUIStyle tagStyle;
        private GUIStyle iconStyle;
        private GUIStyle hintStyle;
        private GUIStyle smallButtonStyle;
        private GUIStyle titleStyle;
        private GUIStyle subtitleStyle;
        private GUIStyle menuButtonStyle;
        private GUIStyle eventTitleStyle;
        private GUIStyle cardStyle;
        private GUIStyle iconBigStyle;
        private static Texture2D panelTexture;

        private enum GameScreen { Menu, Game }

        private GameScreen screen = GameScreen.Menu;
        private bool paused;
        private bool showHelp;
        private bool showLog;
        private Rect dialRect;
        private float areaWidth;

        // Карточка события рядом с вертушкой.
        private Texture2D eventIcon;
        private string eventTitle = "";
        private string eventDetail = "";
        private Texture2D pendingIcon;
        private string pendingTitle;
        private string pendingDetail;
        private bool spinning;
        private float spinTime;
        private float arrowAngle;
        private float arrowFrom;
        private float arrowTo;

        /// <summary>Угол сектора на циферблате: по часовой от «вверх».</summary>
        private static float SectorAngle(Sector sector) {
            switch (sector) {
                case Sector.Bite: return 45f;
                case Sector.Ranged: return 135f;
                case Sector.Melee: return 225f;
                default: return 315f;
            }
        }
        private Cell hoveredCell;
        private int logCount;

        // ---------- Управление с пульта и с клавиатуры ----------
        private class FocusItem {
            public string id;
            public Rect rect;
            public System.Action action;
            public Cell cell;
            public bool defaultFocus;
            public bool primaryPanel;
        }

        private readonly List<FocusItem> focusItems = new List<FocusItem>();
        private string focusedId;
        private string focusContext;
        private bool remoteMode;
        private float nextRepeatTime;
        private int lastDirX, lastDirY;
        private int focusCounter;
        private Texture2D focusPixel;
        /// <summary>Пути до подсвеченных клеток — для предпросмотра маршрута.</summary>
        private Dictionary<Cell, Cell[]> highlightPaths;

        /// <summary>Масштаб интерфейса под размер окна (на retina без него всё мелкое).</summary>
        private float UiScale {
            get { return Mathf.Max(1f, Mathf.Min(Screen.width / 1300f, Screen.height / 760f)); }
        }

        private void EnsureStyles() {
            if (stylesReady) return;
            stylesReady = true;
            if (panelTexture == null) {
                panelTexture = new Texture2D(1, 1);
                panelTexture.SetPixel(0, 0, new Color(0.12f, 0.12f, 0.14f, 0.95f));
                panelTexture.Apply();
            }
            labelStyle = new GUIStyle(GUI.skin.label);
            labelStyle.fontSize = 17;
            labelStyle.wordWrap = true;
            labelStyle.richText = true;
            labelStyle.normal.textColor = Color.white;
            boxStyle = new GUIStyle(GUI.skin.box);
            boxStyle.normal.background = panelTexture;
            boxStyle.normal.textColor = Color.white;
            boxStyle.fontSize = 17;
            boxStyle.wordWrap = true;
            boxStyle.padding = new RectOffset(10, 10, 8, 8);
            boxStyle.alignment = TextAnchor.UpperLeft;
            buttonStyle = new GUIStyle(GUI.skin.button);
            buttonStyle.fontSize = 17;
            buttonStyle.fixedHeight = 34;
            buttonStyle.padding = new RectOffset(8, 8, 4, 4);
            buttonStyle.wordWrap = true;
            toggleStyle = new GUIStyle(GUI.skin.toggle);
            toggleStyle.fontSize = 17;
            toggleStyle.fixedHeight = 30;
            logStyle = new GUIStyle(GUI.skin.box);
            logStyle.normal.background = panelTexture;
            logStyle.normal.textColor = Color.white;
            logStyle.fontSize = 15;
            logStyle.wordWrap = true;
            logStyle.padding = new RectOffset(8, 8, 6, 6);
            logStyle.alignment = TextAnchor.UpperLeft;
            tagStyle = new GUIStyle(GUI.skin.box);
            tagStyle.normal.background = panelTexture;
            tagStyle.normal.textColor = Color.white;
            tagStyle.fontSize = 14;
            tagStyle.padding = new RectOffset(6, 6, 2, 2);
            tagStyle.alignment = TextAnchor.MiddleCenter;
            iconStyle = new GUIStyle(GUI.skin.label);
            iconStyle.fixedWidth = 22;
            iconStyle.fixedHeight = 22;
            iconStyle.margin = new RectOffset(1, 1, 5, 0);
            hintStyle = new GUIStyle(GUI.skin.label);
            hintStyle.fontSize = 14;
            hintStyle.wordWrap = true;
            hintStyle.normal.textColor = new Color(1f, 0.9f, 0.5f);
            smallButtonStyle = new GUIStyle(buttonStyle);
            smallButtonStyle.fontSize = 14;
            smallButtonStyle.fixedHeight = 26;
            titleStyle = new GUIStyle(labelStyle);
            titleStyle.fontSize = 40;
            titleStyle.alignment = TextAnchor.MiddleCenter;
            subtitleStyle = new GUIStyle(labelStyle);
            subtitleStyle.fontSize = 17;
            subtitleStyle.alignment = TextAnchor.MiddleCenter;
            menuButtonStyle = new GUIStyle(buttonStyle);
            menuButtonStyle.fontSize = 21;
            menuButtonStyle.fixedHeight = 48;
            eventTitleStyle = new GUIStyle(labelStyle);
            eventTitleStyle.fontSize = 22;
            eventTitleStyle.wordWrap = true;
            cardStyle = new GUIStyle(boxStyle);
            cardStyle.padding = new RectOffset(12, 12, 10, 10);
            iconBigStyle = new GUIStyle(iconStyle);
            iconBigStyle.fixedWidth = 60;
            iconBigStyle.fixedHeight = 60;
            iconBigStyle.margin = new RectOffset(0, 10, 0, 0);
        }

        public static string ItemIcon(CardKind kind) {
            switch (kind) {
                case CardKind.Knife: return "knife";
                case CardKind.Axe: return "axe";
                case CardKind.Crossbow: return "crossbow";
                case CardKind.Pistol:
                case CardKind.Shotgun:
                case CardKind.MachineGun: return "gun";
                case CardKind.Grenade: return "grenade";
                case CardKind.RocketLauncher: return "rocket";
                case CardKind.Medkit: return "medkit";
                case CardKind.Boards: return "boards";
                case CardKind.Canister: return "canister";
                case CardKind.Key: return "key";
                default: return "card";
            }
        }
        private int playerCount = 2;
        private Difficulty difficulty = Difficulty.Normal;
        private int seed = (int)System.DateTime.Now.Ticks & 0x7fffffff;

        private static readonly Color FloorColor = new Color(0.85f, 0.8f, 0.7f);
        private static readonly Color OutdoorColor = new Color(0.4f, 0.62f, 0.32f);
        private static readonly Color StartColor = new Color(0.95f, 0.85f, 0.3f);
        private static readonly Color CarColor = new Color(0.8f, 0.12f, 0.12f);
        private static readonly Color CardColor = new Color(0.5f, 0.32f, 0.15f);
        private static readonly Color MoveColor = new Color(0.35f, 0.9f, 0.35f);
        private static readonly Color EscapeColor = new Color(0.3f, 0.8f, 0.95f);
        private static readonly Color TargetColor = new Color(0.95f, 0.45f, 0.2f);
        // Стены текстурные — оттенки задаются как оттенок спрайта.
        private static readonly Color WallColor = new Color(0.75f, 0.75f, 0.75f);
        private static readonly Color DoorColor = new Color(0.95f, 0.6f, 0.25f);
        private static readonly Color WindowColor = new Color(0.45f, 0.8f, 1f);
        private static readonly Color BoardedColor = new Color(0.9f, 0.7f, 0.35f);

        private static readonly string[] HeroSprites = { "hero_sasha", "hero_nastya", "hero_max", "hero_nadya", "hero_boris" };

        private static string MonsterSprite(CardKind kind) {
            switch (kind) {
                case CardKind.Zombie: return "zombie";
                case CardKind.Dog: return "dog";
                case CardKind.Spider: return "spider";
                default: return "boss";
            }
        }

        private void Awake() {
            instance = this;
        }

        private void OnDestroy() {
            if (instance == this) instance = null;
        }

        private void Start() {
            Art.WarmUp();
            alignTiles = GetComponent<AlignTiles>();
            Camera camera = GetComponent<Camera>();
            camera.transform.position = new Vector3((Board.Size - 1) / 2f, (Board.Size - 1) / 2f, -10f);
            // Слева поле, справа панель управления.
            camera.rect = new Rect(0, 0, 0.72f, 1);
            camera.orthographic = true;
        }

        private static void Quit() {
#if UNITY_EDITOR
            // В редакторе выход — это остановка режима игры.
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        /// <summary>Начать партию с выбранным числом игроков.</summary>
        private void StartGame() {
            foreach (GameObject token in heroTokens.Values.Concat(monsterTokens.Values)
                .Concat(cardTokens.Values).Concat(lootTokens.Values)) {
                Destroy(token);
            }
            heroTokens.Clear();
            monsterTokens.Clear();
            cardTokens.Clear();
            lootTokens.Clear();
            engine = new GameEngine(playerCount, seed++, difficulty);
            BuildScenery(engine.board);
            screen = GameScreen.Game;
            paused = false;
            showHelp = false;
            tradePartner = null;
            spinning = false;
            logCount = 0;
            focusedId = null;
            Show("steps", "Ходит " + engine.current.name, "Крутите вертушку");
        }

        /// <summary>Плиты поля, пол поверх них и машина.</summary>
        private void BuildScenery(Board board) {
            alignTiles.Build(board);
            // Пол поверх плиток: трава, каменный пол дома, утоптанная земля на старте.
            foreach (Tile tile in alignTiles.tiles) {
                string sprite = tile.cell.isStart ? "dirt" : tile.cell.isOutdoor ? "grass" : "floor_house";
                Art.Quad(sprite, new Vector3(tile.x, tile.y, -0.06f), 0.9f, Color.white, "Floor")
                    .transform.parent = tile.transform;
            }
            Art.Quad("car", new Vector3(board.carCell.x, board.carCell.y, -0.08f), 0.95f, Color.white, "Car")
                .transform.parent = alignTiles.transform;
        }

        // ---------- Вертушка и карточка события ----------

        private bool CanSpin {
            get { return engine != null && !spinning && (engine.phase == Phase.Roll || engine.phase == Phase.Battle); }
        }

        /// <summary>Крутит вертушку (ход или бой) и запускает вращение стрелки.</summary>
        private void SpinAction() {
            if (!CanSpin) return;
            GameEngine e = engine;
            Hero hero = e.activeHero;
            bool battle = e.phase == Phase.Battle;
            if (battle) e.BattleSpin(); else e.Spin();
            // Результат появится на карточке, когда стрелка остановится.
            string icon;
            string title;
            string detail;
            int steps = hero != null ? e.Steps(hero) : 0;
            string stepWord = " шаг" + RussianEnding(steps, "а", "ов");
            if (!battle) {
                icon = "steps";
                title = steps + stepWord;
                detail = "Нажмите на зелёную клетку";
            } else if (e.phase == Phase.BattleEscape) {
                icon = "escape";
                title = "Побег";
                detail = "Убегите на " + steps + stepWord + " — голубая клетка";
            } else if (e.lastSector == Sector.Bite) {
                icon = hero.alive ? "bite" : "skull";
                title = hero.alive ? "Укус" : hero.def.name + " погиб";
                detail = hero.alive ? "−1 жизнь · осталось " + hero.lives : "Вещи остались под охраной монстра";
            } else {
                bool melee = e.lastSector == Sector.Melee;
                icon = melee ? "melee" : "ranged";
                title = melee ? "Клинки" : "Прицел";
                detail = e.phase == Phase.Battle
                    ? (melee ? "Холодного" : "Огнестрельного") + " оружия нет — крутите ещё"
                    : "Монстр убит";
            }
            StartSpin(e.lastSector, icon, title, detail);
        }

        private static string RussianEnding(int n, string one, string many) {
            return n == 1 ? "" : n < 5 ? one : many;
        }

        private void StartSpin(Sector sector, string icon, string title, string detail) {
            // sector = -1: угол не важен (стрелка просто делает обороты).
            pendingIcon = Art.Ui(icon);
            pendingTitle = title;
            pendingDetail = detail;
            spinning = true;
            spinTime = 0f;
            arrowFrom = arrowAngle;
            // Не меньше двух полных оборотов, затем остановка на выпавшем секторе.
            float target = (int)sector >= 0 ? SectorAngle(sector) : UnityEngine.Random.Range(0f, 360f);
            arrowTo = arrowFrom + 720f + (target - arrowFrom % 360f + 360f * 2) % 360f;
            eventTitle = "";
            eventDetail = "";
        }

        private void Show(Texture2D icon, string title, string detail) {
            eventIcon = icon;
            eventTitle = title;
            eventDetail = detail;
        }

        private void Show(string spriteIcon, string title, string detail) {
            eventIcon = Art.Ui(spriteIcon) ?? Art.Texture(spriteIcon);
            eventTitle = title;
            eventDetail = detail;
        }

        /// <summary>Короткая карточка о том, что только что произошло (по последней записи журнала).</summary>
        private void ShowFromLog() {
            if (engine == null || engine.log.Count == 0) return;
            string last = engine.log[engine.log.Count - 1];
            if (last.Contains("погибает")) Show("skull", "Герой погиб", "Вещи остались под охраной монстра");
            else if (last.Contains("находит")) Show("gold", "Находка", last.Substring(last.IndexOf(":") + 1).Trim());
            else if (last.Contains("убивает")) Show("melee", "Монстр убит", "Ход переходит к следующему игроку");
            else if (last.Contains("сражается")) {
                Monster monster = engine.battle != null ? engine.battle.monster : null;
                Show(MonsterSprite(monster != null ? monster.kind : CardKind.Zombie), monster != null ? monster.name : "Бой",
                    "Крутите вертушку");
            } else if (last.Contains("заколачивает")) Show("boards", "Заколочено", last.Substring(last.IndexOf(" ") + 1));
            else if (last.Contains("отдирает")) Show("boards", "Доски сняты", "Проход снова открыт");
            else if (last.Contains("аптечку")) Show("medkit", "Аптечка", "Жизней теперь " + engine.activeHero.lives);
            else if (last.Contains("бросает гранату") || last.Contains("применяет гранатомёт")) Show("grenade", "Монстр убит", "Взрывчатка израсходована");
            else if (last.Contains("урезает") || last.Contains("Уехали")) Show("car", "Победа!", last);
        }

        private void Update() {
            Camera camera = GetComponent<Camera>();
            float scale = UiScale;
            float panelWidth = Mathf.Min(460f, Screen.width / scale * 0.34f) * scale;
            // Слева поле, справа панель управления.
            camera.rect = new Rect(0, 0, (Screen.width - panelWidth - 8 * scale) / Screen.width, 1f);
            float aspect = camera.rect.width * Screen.width / (float)(camera.rect.height * Screen.height);
            camera.orthographicSize = Mathf.Max(Board.Size / 2f + 0.3f, (Board.Size / 2f + 0.3f) / aspect);

            if (spinning) {
                spinTime = Mathf.Min(1f, spinTime + Time.deltaTime / 1.3f);
                float eased = 1f - (1f - spinTime) * (1f - spinTime) * (1f - spinTime);
                arrowAngle = Mathf.Lerp(arrowFrom, arrowTo, eased);
                if (spinTime >= 1f) {
                    spinning = false;
                    Show(pendingIcon, pendingTitle, pendingDetail);
                }
            }

            HandleRemoteInput();

            // Какая клетка под курсором — для подсказки (мышь или фокус пульта).
            FocusItem focused = FindFocused();
            if (remoteMode && focused != null && focused.cell != null) {
                hoveredCell = focused.cell;
            } else {
                RaycastHit hit;
                Tile hovered = Physics.Raycast(camera.ScreenPointToRay(Input.mousePosition), out hit) ? hit.collider.GetComponent<Tile>() : null;
                hoveredCell = hovered != null ? hovered.cell : null;
            }

            if (engine != null) SyncTokens();
        }

        private void HandleRemoteInput() {
            if (Input.GetMouseButtonDown(0)) remoteMode = false;

            if (Input.GetKeyDown(KeyCode.Escape) || Input.GetKeyDown(KeyCode.JoystickButton1)) {
                if (showHelp) showHelp = false;
                else if (screen == GameScreen.Game) paused = !paused;
                return;
            }
            if (Input.GetKeyDown(KeyCode.Space) && screen == GameScreen.Game && !paused && !showHelp && CanSpin) {
                SpinAction();
            }

            if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter) || Input.GetKeyDown(KeyCode.JoystickButton0)) {
                FocusItem item = FindFocused();
                if (item != null) {
                    remoteMode = true;
                    item.action();
                    // После кнопки панели, если наступила фаза движения героя — сразу фокус на его клетку на поле.
                    if (item.cell == null && screen == GameScreen.Game && !paused && !showHelp && engine != null &&
                        (engine.phase == Phase.Move || engine.phase == Phase.ChooseHero)) {
                        Cell home = engine.activeHero != null ? engine.activeHero.cell
                            : engine.current.heroes.FirstOrDefault(h => h.alive)?.cell;
                        FocusItem cellItem = home != null ? focusItems.FirstOrDefault(i => i.cell == home) : null;
                        if (cellItem != null) focusedId = cellItem.id;
                    }
                }
                return;
            }

            float ax = Input.GetAxisRaw("Horizontal");
            float ay = Input.GetAxisRaw("Vertical");
            int dx = (Input.GetKey(KeyCode.LeftArrow) || ax < -0.5f) ? -1 : (Input.GetKey(KeyCode.RightArrow) || ax > 0.5f) ? 1 : 0;
            int dy = (Input.GetKey(KeyCode.UpArrow) || ay > 0.5f) ? -1 : (Input.GetKey(KeyCode.DownArrow) || ay < -0.5f) ? 1 : 0;
            if (dx == 0 && dy == 0) {
                lastDirX = lastDirY = 0;
                return;
            }
            bool fresh = dx != lastDirX || dy != lastDirY;
            lastDirX = dx;
            lastDirY = dy;
            if (fresh || Time.unscaledTime >= nextRepeatTime) {
                remoteMode = true;
                nextRepeatTime = Time.unscaledTime + (fresh ? 0.35f : 0.15f);
                MoveFocus(new Vector2(dx, dy));
            }
        }

        private FocusItem FindFocused() {
            return focusItems.FirstOrDefault(i => i.id == focusedId);
        }

        private void EnsureValidFocus() {
            string context = screen == GameScreen.Menu ? (showHelp ? "menu-help" : "menu")
                : paused ? "pause" : showHelp ? "game-help" : "game";
            if (focusContext != context) {
                focusContext = context;
                focusedId = null;
            }
            if (focusItems.Count == 0) return;
            if (FindFocused() != null) return;
            FocusItem preferred = null;
            if (engine != null && screen == GameScreen.Game && !paused && !showHelp && engine.activeHero != null) {
                preferred = focusItems.FirstOrDefault(i => i.cell == engine.activeHero.cell);
            }
            preferred = preferred ?? focusItems.FirstOrDefault(i => i.defaultFocus) ?? focusItems[0];
            focusedId = preferred.id;
        }

        private void MoveFocus(Vector2 dir) {
            if (focusItems.Count == 0) return;
            EnsureValidFocus();
            FocusItem from = FindFocused() ?? focusItems[0];
            Vector2 center = from.rect.center;
            FocusItem best = null;
            float bestScore = float.MaxValue;
            foreach (FocusItem item in focusItems) {
                if (item == from) continue;
                Vector2 delta = item.rect.center - center;
                float forward = delta.x * dir.x + delta.y * dir.y;
                if (forward <= 2f) continue;
                float sideways = Mathf.Abs(delta.x * dir.y - delta.y * dir.x);
                float score = forward + sideways * 2.5f;
                if (score < bestScore) {
                    bestScore = score;
                    best = item;
                }
            }
            if (best != null) focusedId = best.id;
        }

        private void AddFocusItem(Rect localRect, string id, System.Action action, bool defaultFocus = false, bool primaryPanel = false) {
            // Позиция в GUI-координатах (начало слева сверху, Y вниз); рамка рисуется локально у самой кнопки.
            Vector2 p0 = GUIUtility.GUIToScreenPoint(new Vector2(localRect.xMin, localRect.yMin));
            Vector2 p1 = GUIUtility.GUIToScreenPoint(new Vector2(localRect.xMax, localRect.yMax));
            var rect = new Rect(Mathf.Min(p0.x, p1.x), Mathf.Min(p0.y, p1.y),
                Mathf.Abs(p1.x - p0.x), Mathf.Abs(p1.y - p0.y));
            focusItems.Add(new FocusItem { id = id, rect = rect, action = action, defaultFocus = defaultFocus, primaryPanel = primaryPanel });
            if (remoteMode && focusedId == id) DrawLocalOutline(localRect);
        }

        private bool FocusButton(string text, GUIStyle style, System.Action action, bool focusable = true, bool defaultFocus = false, bool primaryPanel = false) {
            bool clicked = GUILayout.Button(text, style);
            if (focusable) {
                string id = "b" + focusCounter++;
                AddFocusItem(GUILayoutUtility.GetLastRect(), id, action, defaultFocus, primaryPanel);
            }
            return clicked;
        }

        private bool FocusToggle(bool value, string text, GUIStyle style, System.Action<bool> onChange) {
            bool next = GUILayout.Toggle(value, text, style);
            string id = "t" + focusCounter++;
            AddFocusItem(GUILayoutUtility.GetLastRect(), id, () => onChange(!value));
            return next;
        }

        private void ConfirmBoardCell(Cell target) {
            GameEngine e = engine;
            bool actionable = false;
            if (e != null && !paused && !showHelp && !spinning) {
                switch (e.phase) {
                    case Phase.ChooseHero:
                        actionable = target.heroes.Count > 0 && target.heroes[0].owner == e.current;
                        break;
                    case Phase.Move:
                        actionable = e.Reachable(e.activeHero).ContainsKey(target) ||
                            (target.heroes.Count > 0 && target.heroes[0] != e.activeHero &&
                             e.board.AreAdjacent(target, e.activeHero.cell));
                        break;
                    case Phase.BattleEscape:
                        actionable = e.EscapeReachable().ContainsKey(target);
                        break;
                }
            }
            if (actionable) {
                CellClicked(target);
                ShowFromLog();
            } else {
                // По полю в этой фазе ходить некуда — переносим фокус на кнопки (к вертушке).
                FocusPanelControls();
            }
        }

        private void FocusPanelControls() {
            FocusItem button = focusItems.FirstOrDefault(i => i.cell == null && i.primaryPanel)
                ?? focusItems.FirstOrDefault(i => i.cell == null);
            if (button != null) focusedId = button.id;
        }

        private void RegisterBoardFocus() {
            Camera camera = GetComponent<Camera>();
            foreach (Cell cell in engine.board.cells) {
                Vector3 bottomLeft = camera.WorldToScreenPoint(new Vector3(cell.x - 0.5f, cell.y - 0.5f, 0f));
                Vector3 topRight = camera.WorldToScreenPoint(new Vector3(cell.x + 0.5f, cell.y + 0.5f, 0f));
                float x = Mathf.Min(bottomLeft.x, topRight.x);
                float topEdge = Mathf.Max(bottomLeft.y, topRight.y);
                // Как и у кнопок: начало координат слева сверху, ось Y направлена вниз.
                float y = Screen.height - topEdge;
                float w = Mathf.Abs(topRight.x - bottomLeft.x);
                float h = Mathf.Abs(topRight.y - bottomLeft.y);
                Cell target = cell;
                focusItems.Add(new FocusItem {
                    id = "cell:" + cell.x + ":" + cell.y,
                    rect = new Rect(x, y, w, h),
                    action = () => ConfirmBoardCell(target),
                    cell = target
                });
            }
        }

        private void EnsureFocusPixel() {
            if (focusPixel == null) {
                focusPixel = new Texture2D(1, 1);
                focusPixel.SetPixel(0, 0, Color.white);
                focusPixel.Apply();
            }
        }

        private void DrawBars(Rect r) {
            EnsureFocusPixel();
            Color previous = GUI.color;
            GUI.color = new Color(1f, 0.85f, 0.2f, Mathf.PingPong(Time.unscaledTime * 2f, 0.4f) + 0.6f);
            const float t = 3f;
            GUI.DrawTexture(new Rect(r.xMin - t, r.yMin - t, r.width + 2 * t, t), focusPixel);
            GUI.DrawTexture(new Rect(r.xMin - t, r.yMax, r.width + 2 * t, t), focusPixel);
            GUI.DrawTexture(new Rect(r.xMin - t, r.yMin, t, r.height), focusPixel);
            GUI.DrawTexture(new Rect(r.xMax, r.yMin, t, r.height), focusPixel);
            GUI.color = previous;
        }

        private void DrawLocalOutline(Rect localRect) {
            DrawBars(localRect);
        }

        private void DrawFocusOutline() {
            if (!remoteMode) return;
            EnsureValidFocus();
            FocusItem item = FindFocused();
            if (item == null || item.cell == null) return;
            // Прямоугольник клетки в пикселях с началом сверху → виртуальные координаты OnGUI (начало сверху).
            float scale = UiScale;
            Rect r = item.rect;
            DrawBars(new Rect(r.x / scale, r.y / scale, r.width / scale, r.height / scale));
        }

        // ---------- Фишки ----------

        private static void MoveTowards(GameObject token, Cell cell, float z, float dx = 0f) {
            Vector3 target = CellPositionOf(cell, z);
            target.x += dx;
            token.transform.position = Vector3.MoveTowards(token.transform.position, target, 8f * Time.deltaTime);
        }

        private static Vector3 CellPositionOf(Cell cell, float z) {
            return new Vector3(cell.x, cell.y, z);
        }

        private void SyncTokens() {
            // Герои и монстры плавно двигаются к своей клетке.
            foreach (Hero hero in engine.players.SelectMany(p => p.heroes)) {
                GameObject token;
                bool exists = heroTokens.TryGetValue(hero, out token) && token != null;
                if (!exists && hero.alive) {
                    token = Art.Quad(HeroSprites[(int)hero.def.id], CellPositionOf(hero.cell, -0.4f), 0.9f, Color.white, hero.def.name);
                    heroTokens[hero] = token;
                } else if (exists && !hero.alive) {
                    Destroy(token);
                    heroTokens.Remove(hero);
                }
                if (token != null) {
                    // Несколько героев на одной клетке стоят рядом, а не друг на друге.
                    List<Hero> here = hero.cell.heroes.Where(h => h.alive).ToList();
                    float size = here.Count > 1 ? 0.55f : 0.9f;
                    float dx = here.Count > 1 ? (here.IndexOf(hero) - (here.Count - 1) / 2f) * 0.4f : 0f;
                    token.transform.localScale = new Vector3(size, size, 1f);
                    MoveTowards(token, hero.cell, -0.4f, dx);
                }
            }
            var liveMonsters = new HashSet<Monster>(engine.monsters);
            foreach (var pair in monsterTokens.ToList()) {
                if (!liveMonsters.Contains(pair.Key)) {
                    if (pair.Value != null) Destroy(pair.Value);
                    monsterTokens.Remove(pair.Key);
                }
            }
            foreach (Monster monster in engine.monsters) {
                GameObject token;
                if (!monsterTokens.TryGetValue(monster, out token) || token == null) {
                    // Монстры ближе к камере, чем герои: при нападении карточка монстра накрывает героя.
                    token = Art.Quad(MonsterSprite(monster.kind), CellPositionOf(monster.cell, -0.5f), 0.95f, Color.white, monster.name);
                    monsterTokens[monster] = token;
                }
                MoveTowards(token, monster.cell, -0.5f);
            }
            SyncCellTokens(cardTokens, engine.board.cells.Where(c => c.HasClosedCard),
                c => Art.Quad("card", CellPositionOf(c, -0.3f), 0.7f, Color.white, "Card"));
            SyncCellTokens(lootTokens, engine.board.cells.Where(c => c.HasLoot),
                c => Art.Quad("gold", CellPositionOf(c, -0.2f), 0.5f, Color.white, "Loot"));
        }

        private static void SyncCellTokens(Dictionary<Cell, GameObject> tokens, IEnumerable<Cell> cells,
            System.Func<Cell, GameObject> create) {
            var wanted = new HashSet<Cell>(cells);
            foreach (var pair in tokens.ToList()) {
                if (!wanted.Contains(pair.Key)) {
                    if (pair.Value != null) Destroy(pair.Value);
                    tokens.Remove(pair.Key);
                }
            }
            foreach (Cell cell in wanted) {
                GameObject token;
                if (!tokens.TryGetValue(cell, out token) || token == null) {
                    tokens[cell] = create(cell);
                }
            }
        }

        // ---------- Клики ----------

        public void CellClicked(Cell cell) {
            if (engine == null || paused || showHelp || spinning) return;
            GameEngine e = engine;
            tradePartner = null;
            switch (e.phase) {
                case Phase.ChooseHero:
                    if (cell.heroes.Count > 0 && cell.heroes[0].owner == e.current) e.ChooseHero(cell.heroes[0]);
                    break;
                case Phase.Move:
                    if (e.Reachable(e.activeHero).ContainsKey(cell)) {
                        e.MoveHeroTo(cell);
                        ShowFromLog();
                    } else {
                        // Клик по соседнему герою — обмен вещами.
                        Hero other = cell.heroes.Count > 0 ? cell.heroes[0] : null;
                        if (other != null && other.alive && other != e.activeHero && e.board.AreAdjacent(other.cell, e.activeHero.cell)) {
                            tradePartner = other;
                        }
                    }
                    break;
                case Phase.BattleEscape:
                    if (e.EscapeReachable().ContainsKey(cell)) {
                        e.EscapeTo(cell);
                        ShowFromLog();
                    }
                    break;
            }
        }

        // ---------- Отрисовка ----------

        private HashSet<Cell> highlightCells;
        private Color highlightColor = MoveColor;

        private void Repaint() {
            GameEngine e = engine;
            HashSet<Cell> highlighted = null;
            Color highlight = MoveColor;
            highlightCells = null;
            highlightColor = MoveColor;
            if (e.phase == Phase.Move) {
                highlighted = new HashSet<Cell>(e.Reachable(e.activeHero).Keys);
            } else if (e.phase == Phase.BattleEscape) {
                highlighted = new HashSet<Cell>(e.EscapeReachable().Keys);
                highlight = EscapeColor;
            }
            highlightCells = highlighted;
            highlightColor = highlight;
            highlightPaths = e.phase == Phase.Move ? e.Reachable(e.activeHero)
                : e.phase == Phase.BattleEscape ? e.EscapeReachable() : null;
            foreach (Tile tile in alignTiles.tiles) {
                Cell cell = tile.cell;
                Color color = FloorColor;
                if (cell.isOutdoor) color = OutdoorColor;
                if (cell.isStart) color = StartColor;
                if (cell.isCar) color = CarColor;
                if (cell.HasClosedCard) color = CardColor;
                if (highlighted != null && highlighted.Contains(cell)) {
                    color = cell.monster != null ? TargetColor : highlight;
                }
                tile.SetColor(color);
                Color tint = highlighted != null && highlighted.Contains(cell) ? highlight : Color.white;
                // Маршрут до клетки под курсором подсвечивается ярче.
                if (hoveredCell != null && highlightPaths != null && highlightPaths.ContainsKey(hoveredCell) &&
                    System.Array.IndexOf(highlightPaths[hoveredCell], cell) >= 0) {
                    tint = new Color(1f, 1f, 0.45f);
                }
                tile.transform.Find("Floor").GetComponent<MeshRenderer>().material.color = tint;
                for (int s = 0; s < 4; s++) {
                    var side = (Side)s;
                    Opening opening = cell.openings[s];
                    if (opening == Opening.None) continue;
                    // Каждое отверстие красится один раз — со стороны севера/запада.
                    if (side == Side.South || side == Side.East) continue;
                    alignTiles.SetWallColor(cell, side, cell.boarded[s] ? BoardedColor
                        : opening == Opening.Door ? DoorColor : opening == Opening.Window ? WindowColor : WallColor);
                }
            }
        }

        private void LateUpdate() {
            if (engine == null) return;
            Repaint();
            // Подсветка ложится и на лежащие на клетке карточки.
            foreach (var pair in cardTokens.Concat(lootTokens)) {
                Cell cell = pair.Key;
                bool lit = highlightCells != null && highlightCells.Contains(cell);
                pair.Value.GetComponent<MeshRenderer>().material.color = lit ? highlightColor : Color.white;
            }
        }

        // ---------- Интерфейс ----------

        private void OnGUI() {
            EnsureStyles();
            focusItems.Clear();
            focusCounter = 0;
            float scale = UiScale;
            // Всё рисуется в «виртуальных» координатах, потом увеличивается.
            GUI.matrix = Matrix4x4.TRS(Vector3.zero, Quaternion.identity, new Vector3(scale, scale, 1f));
            if (screen == GameScreen.Menu) {
                DrawMenu();
                DrawFocusOutline();
                return;
            }
            if (engine == null) return;
            GameEngine e = engine;
            float width = Screen.width / scale;
            float height = Screen.height / scale;
            float panelWidth = Mathf.Min(460f, width * 0.34f);
            var panel = new Rect(width - panelWidth, 0, panelWidth, height);
            bool overlay = paused || showHelp;
            // Подписи под фигурками рисуются раньше панели: панель перекрывает те,
            // что у правого края поля, а внутри области панели их обрезало бы.
            if (!overlay) DrawBoardLabels(e);
            if (!overlay) RegisterBoardFocus();
            GUI.Box(panel, GUIContent.none, boxStyle);
            areaWidth = panel.width - 24;
            GUILayout.BeginArea(new Rect(panel.x + 12, 10, areaWidth, panel.height - 20));
            DrawHeader(e);
            DrawSpinner(e);
            if (!overlay && !spinning) {
                DrawPhaseControls(e);
                DrawHeroes(e);
                GUILayout.Space(6);
                DrawCellHint(e);
                if (showLog) DrawLog(e);
            }
            GUILayout.FlexibleSpace();
            GUILayout.BeginHorizontal();
            if (FocusButton("Меню", smallButtonStyle, () => paused = !paused, !overlay)) paused = !paused;
            if (!overlay && FocusButton(showLog ? "Скрыть журнал" : "Журнал", smallButtonStyle, () => showLog = !showLog)) showLog = !showLog;
            GUILayout.EndHorizontal();
            GUILayout.EndArea();

            if (paused || showHelp) focusItems.Clear();
            if (paused) DrawPause();
            if (showHelp) DrawHelp();
            DrawFocusOutline();
        }

        // ---------- Меню, пауза, справка ----------

        private void DrawMenu() {
            CenterBox(640, 680, () => {
                GUILayout.Label("ЗОМБИ В ДОМЕ", titleStyle);
                GUILayout.Label("Настольная игра для 2–5 игроков за одним компьютером", subtitleStyle);
                GUILayout.Space(16);
                GUILayout.Label("<b>Цель</b>", labelStyle);
                GUILayout.Label("Найти в доме ключ и канистру с бензином и уехать на красном пикапе в углу поля. " +
                    "Дом полон зомби — выживите и выберитесь.", labelStyle);
                GUILayout.Space(16);
                GUILayout.Label("<b>Игроков:</b>", labelStyle);
                GUILayout.BeginHorizontal();
                for (int n = 2; n <= HeroDef.All.Length; n++) {
                    int count = n;
                    if (FocusToggle(playerCount == count, count.ToString(), toggleStyle, v => playerCount = count)) playerCount = count;
                }
                GUILayout.EndHorizontal();
                GUILayout.Space(12);
                GUILayout.Label("<b>Сложность:</b>", labelStyle);
                GUILayout.BeginHorizontal();
                foreach (DifficultyDef level in DifficultyDef.All) {
                    DifficultyDef option = level;
                    if (FocusToggle(difficulty == option.id, option.name, toggleStyle, v => difficulty = option.id)) difficulty = option.id;
                }
                GUILayout.EndHorizontal();
                GUILayout.Label(DifficultyDef.Get(difficulty).description, subtitleStyle);
                GUILayout.Space(12);
                if (FocusButton("Начать игру", menuButtonStyle, StartGame, true, true)) StartGame();
                if (FocusButton("Как играть", menuButtonStyle, () => showHelp = true)) showHelp = true;
                if (FocusButton("Выход", menuButtonStyle, Quit)) Quit();
            });
            if (showHelp) {
                focusItems.Clear();
                DrawHelp();
            }
        }

        private void DrawPause() {
            CenterBox(360, 340, () => {
                GUILayout.Label("Пауза", titleStyle);
                GUILayout.Space(8);
                if (FocusButton("Продолжить", menuButtonStyle, () => paused = false, true, true)) paused = false;
                if (FocusButton("Как играть", menuButtonStyle, () => showHelp = true)) showHelp = true;
                if (FocusButton("Новая партия", menuButtonStyle, StartGame)) StartGame();
                if (FocusButton("В главное меню", menuButtonStyle, () => screen = GameScreen.Menu)) screen = GameScreen.Menu;
                if (FocusButton("Выход", menuButtonStyle, Quit)) Quit();
            });
        }

        private void DrawHelp() {
            CenterBox(660, 620, () => {
                GUILayout.Label("Как играть", titleStyle);
                GUILayout.Space(4);
                GUILayout.Label(HelpText, labelStyle);
                GUILayout.Space(8);
                if (FocusButton("Назад", menuButtonStyle, () => showHelp = false)) showHelp = false;
            });
        }

        /// <summary>Затемняет экран и рисует по центру окно с содержимым.</summary>
        private void CenterBox(float boxWidth, float boxHeight, System.Action content) {
            float width = Screen.width / UiScale;
            float height = Screen.height / UiScale;
            GUI.Box(new Rect(0, 0, width, height), GUIContent.none, boxStyle);
            boxWidth = Mathf.Min(boxWidth, width - 30f);
            var box = new Rect((width - boxWidth) / 2, Mathf.Max(10f, (height - boxHeight) / 2), boxWidth, boxHeight);
            GUI.Box(box, GUIContent.none, cardStyle);
            GUILayout.BeginArea(new Rect(box.x + 20, box.y + 16, box.width - 40, box.height - 32));
            content();
            GUILayout.EndArea();
        }

        private const string HelpText =
            "<b>Ход.</b> Крутите вертушку — число на ней это шаги. Нажмите на зелёную клетку, и герой пройдёт.\n" +
            "<b>Карточки.</b> Встав на закрытую карточку, вы её открываете: вещь, оружие или монстр. Сквозь закрытые пройти нельзя.\n" +
            "<b>Бой.</b> Крутите вертушку, пока не убьёте монстра, не убежите или не погибнете:\n" +
            "      зубы — укус, −1 жизнь;      бегущий человек — можно убежать;\n" +
            "      клинки — бьёт холодное оружие (нож, топор, арбалет);      прицел — огнестрельное.\n" +
            "<b>Взрывчатка</b> бьёт без вертушки: граната убивает любого, кроме Болотного ужаса — его берёт только гранатомёт.\n" +
            "<b>Вещи.</b> Аптечка +1 жизни (у Насти +2). Досками заколачивают окна и двери. Соседям вещи можно передавать.\n" +
            "<b>Герои.</b> Саша начинает с ножом, Надя — с пистолетом, у Бориса 5 жизней, Макс ходит на клетку дальше.\n" +
            "<b>Погибший герой</b> не выбывает: после ходов героев монстры сами идут к живым героям. Зомби — на клетку медленнее, псы — быстрее.\n" +
            "<b>Победа</b> — уехать с ключом и канистрой. Можно дождаться друзей, а можно уехать одному.\n" +
            "Пробел — крутить вертушку, Esc — пауза.\n" +
            "<b>Пульт и клавиатура (Android TV).</b> Стрелки на пульте — жёлтая рамка ходит по клеткам и кнопкам, " +
            "OK / Enter — выбрать клетку или нажать кнопку (OK по полю вне фазы хода переносит фокус к «Крутить вертушку»), Back (Esc) — назад или пауза.";

        // ---------- Панель игры ----------

        private void DrawHeader(GameEngine e) {
            string who = e.current.name;
            if (e.activeHero != null) who += " — " + e.activeHero.def.name;
            GUILayout.Label("<b>Раунд " + e.round + "</b> · ходит " + who, labelStyle);
            GUILayout.Label("Сложность: " + e.level.name, hintStyle);
            GUILayout.Space(2);
        }

        /// <summary>Циферблат со стрелкой и карточка события рядом.</summary>
        private void DrawSpinner(GameEngine e) {
            // В этой строке всё расставлено вручную: автоматическая раскладка
            // не справляется с картинкой и подписями с переносом в одном ряду.
            const float dial = 150f;
            const float iconSize = 60f;
            Rect row = GUILayoutUtility.GetRect(areaWidth, dial);
            dialRect = new Rect(row.x, row.y, dial, dial);
            Texture2D dialTexture = Art.Ui("dial");
            if (dialTexture != null) GUI.DrawTexture(dialRect, dialTexture);
            // Клик по циферблату крутит его.
            Event current = Event.current;
            if (!paused && !showHelp && current.type == EventType.MouseDown && dialRect.Contains(current.mousePosition) && CanSpin) {
                SpinAction();
                current.Use();
            }
            Vector2 pivot = new Vector2(dialRect.x + dialRect.width / 2, dialRect.y + dialRect.height / 2);
            // Стрелка — заранее нарисованные кадры (каждые 5°).
            int frame = ((int)Mathf.Round(arrowAngle / 5f) % 72 + 72) % 72;
            Texture2D arrowTexture = Art.Ui("Arrow/arrow_" + frame.ToString("00"));
            if (arrowTexture != null) GUI.DrawTexture(new Rect(pivot.x - 40, pivot.y - 40, 80, 80), arrowTexture);

            Rect card = new Rect(row.x + dial + 8, row.y, row.width - dial - 8, dial);
            GUI.Box(card, GUIContent.none, cardStyle);
            float textX = card.x + 12;
            float textWidth = card.width - 24;
            if (eventIcon != null && !spinning) {
                GUI.DrawTexture(new Rect(card.x + 12, card.y + (dial - iconSize) / 2, iconSize, iconSize), eventIcon);
                textX = card.x + 12 + iconSize + 12;
                textWidth = card.width - 24 - iconSize - 12;
            }
            string title = spinning ? "Крутится…" : eventTitle;
            if (title.Length > 0) GUI.Label(new Rect(textX, card.y + 14, textWidth, 34), "<b>" + title + "</b>", eventTitleStyle);
            if (!spinning && eventDetail.Length > 0) {
                GUI.Label(new Rect(textX, card.y + 50, textWidth, dial - 56), eventDetail, labelStyle);
            }

            GUILayout.Space(2);
            if (!paused && !showHelp) GUILayout.Label(PhaseHint(e), hintStyle);
            GUILayout.Space(2);
        }

        private static string PhaseHint(GameEngine e) {
            switch (e.phase) {
                case Phase.Roll: return "Крутите вертушку: выпавшее число — шаги";
                case Phase.ChooseHero: return "Нажмите на поле на героя, которым пойдёте";
                case Phase.Move: return "Нажмите на зелёную клетку";
                case Phase.Battle: return "Бой! Крутите вертушку";
                case Phase.BattleEscape: return "Нажмите на голубую клетку, чтобы убежать";
                case Phase.GameOver: return "Партия окончена — нажмите «Меню», чтобы начать новую";
                default: return "";
            }
        }

        /// <summary>Одна подпись на клетку, под фигурками: кто стоит и с сколькими жизнями.</summary>
        private void DrawBoardLabels(GameEngine e) {
            Camera camera = GetComponent<Camera>();
            float scale = UiScale;
            var cells = e.players.SelectMany(p => p.heroes).Where(h => h.alive).Select(h => h.cell)
                .Concat(e.monsters.Select(m => m.cell)).Distinct();
            foreach (Cell cell in cells) {
                var parts = new List<string>();
                if (cell.monster != null) parts.Add(cell.monster.name);
                parts.AddRange(cell.heroes.Where(h => h.alive).Select(h => h.def.name + " · " + h.lives));
                if (parts.Count == 0) continue;
                bool active = e.activeHero != null && cell == e.activeHero.cell;
                DrawTag(string.Join("   ", parts), new Vector3(cell.x, cell.y - 0.52f, 0f), camera, scale,
                    Mathf.Max(96, 24 + parts.Sum(x => x.Length) * 8), active);
            }
        }

        private void DrawTag(string text, Vector3 world, Camera camera, float scale, float width, bool active) {
            Vector3 screen = camera.WorldToScreenPoint(world);
            if (screen.z < 0) return;
            // Подпись не должна вылезти за край экрана.
            // Подпись не должна вылезти за край поля.
            float fieldWidth = camera.rect.width * Screen.width / scale;
            float x = Mathf.Clamp(screen.x / scale - width / 2, 0f, fieldWidth - width);
            float y = Mathf.Clamp((Screen.height - screen.y) / scale, 0f, Screen.height / scale - 22f);
            var position = new Vector2(x, y);
            Color color = GUI.color;
            if (active) GUI.color = new Color(1f, 0.95f, 0.5f);
            GUI.Label(new Rect(position.x, position.y, width, 22), text, tagStyle);
            GUI.color = color;
        }

        private void DrawPhaseControls(GameEngine e) {
            Hero hero = e.activeHero;
            switch (e.phase) {
                case Phase.Roll:
                    if (hero != null && FocusButton("Крутить вертушку", buttonStyle, SpinAction, true, false, true)) SpinAction();
                    break;
                case Phase.Move:
                    if (FocusButton("Остаться на месте", buttonStyle, () => { e.Stay(); ShowFromLog(); })) { e.Stay(); ShowFromLog(); }
                    break;
                case Phase.Battle:
                    GUILayout.Label("<b>Бой: " + hero.def.name + " против " + e.battle.monster.name + "</b>", labelStyle);
                    GUILayout.BeginHorizontal();
                    GUILayout.Label("Холодное:", labelStyle);
                    GUILayout.Label(WeaponNames(hero.items.Where(c => c.kind.IsMelee())), labelStyle);
                    GUILayout.EndHorizontal();
                    GUILayout.BeginHorizontal();
                    GUILayout.Label("Огнестрел:", labelStyle);
                    GUILayout.Label(WeaponNames(hero.items.Where(c => c.kind.IsRanged())), labelStyle);
                    GUILayout.EndHorizontal();
                    GUILayout.BeginHorizontal();
                    GUILayout.Label("Жизни:", labelStyle);
                    GUILayout.Label(hero.lives + " из " + hero.def.lives, labelStyle);
                    GUILayout.EndHorizontal();
                    GUILayout.Space(4);
                    if (FocusButton("Крутить вертушку", buttonStyle, SpinAction, true, false, true)) SpinAction();
                    if (hero.Has(CardKind.Grenade) && e.battle.monster.kind != CardKind.Boss) {
                        if (FocusButton("Бросаю гранату!", buttonStyle, () => { e.UseGrenade(); ShowFromLog(); })) { e.UseGrenade(); ShowFromLog(); }
                    }
                    if (hero.Has(CardKind.RocketLauncher) && e.battle.monster.kind == CardKind.Boss) {
                        if (FocusButton("Применяю гранатомёт!", buttonStyle, () => { e.UseRocketLauncher(); ShowFromLog(); })) { e.UseRocketLauncher(); ShowFromLog(); }
                    }
                    break;
            }
            if (e.IsHeroTurn && hero != null) DrawHeroActions(e, hero);
        }

        private static string WeaponNames(IEnumerable<Card> weapons) {
            var names = weapons.Select(c => c.Title).ToList();
            return names.Count == 0 ? "нет" : string.Join(", ", names);
        }

        private void DrawHeroActions(GameEngine e, Hero hero) {
            bool anyAction = hero.Has(CardKind.Medkit) || hero.Has(CardKind.Boards) ||
                hero.cell.boarded.Any(b => b) || e.CanDriveAway(hero);
            if (anyAction) GUILayout.Space(4);
            if (hero.Has(CardKind.Medkit) && FocusButton("Аптечка: +" + hero.def.medkitBonus + " жизни", smallButtonStyle, () => { e.UseMedkit(hero); ShowFromLog(); })) { e.UseMedkit(hero); ShowFromLog(); }
            for (int s = 0; s < 4; s++) {
                var side = (Side)s;
                string direction = DirectionName(side);
                if (hero.cell.boarded[s]) {
                    if (FocusButton("Отодрать доски (" + direction + ")", smallButtonStyle, () => { e.PryBoard(side); ShowFromLog(); })) { e.PryBoard(side); ShowFromLog(); }
                } else if (hero.Has(CardKind.Boards) && e.CanBoard(hero, side)) {
                    if (FocusButton("Забить " + GameEngine.OpeningName(hero.cell.openings[s]) + " (" + direction + ")", smallButtonStyle, () => { e.NailBoard(side); ShowFromLog(); })) { e.NailBoard(side); ShowFromLog(); }
                }
            }
            if (e.CanDriveAway(hero)) {
                if (FocusButton("Уехать всем, кто у машины", buttonStyle, () => e.DriveAway(false))) e.DriveAway(false);
                if (FocusButton("Уехать одному, бросив остальных", buttonStyle, () => e.DriveAway(true))) e.DriveAway(true);
            }
            if (tradePartner != null) {
                GUILayout.Space(6);
                GUILayout.Label("<b>Обмен с " + tradePartner.def.name + "</b>", labelStyle);
                GUILayout.Label("Отдать (" + hero.def.name + " → " + tradePartner.def.name + "):", labelStyle);
                foreach (Card card in hero.items.ToList()) {
                    Card item = card;
                    if (FocusButton("→ " + item.Title, smallButtonStyle, () => e.Give(hero, tradePartner, item))) e.Give(hero, tradePartner, item);
                }
                GUILayout.Label("Взять:", labelStyle);
                foreach (Card card in tradePartner.items.ToList()) {
                    Card item = card;
                    if (FocusButton("← " + item.Title, smallButtonStyle, () => e.Give(tradePartner, hero, item))) e.Give(tradePartner, hero, item);
                }
                if (FocusButton("Закрыть обмен", smallButtonStyle, () => tradePartner = null)) tradePartner = null;
            } else {
                GUILayout.Label("Обмен вещами: в свой ход нажмите на соседнего героя.", hintStyle);
            }
        }

        private static string DirectionName(Side side) {
            switch (side) {
                case Side.North: return "север";
                case Side.East: return "восток";
                case Side.South: return "юг";
                default: return "запад";
            }
        }

        private void DrawHeroes(GameEngine e) {
            GUILayout.Space(8);
            foreach (Player player in e.players) {
                GUILayout.Label("<b>" + player.name + "</b>" + (player.IsAlive ? "" : " — за монстров"), labelStyle);
                foreach (Hero hero in player.heroes) {
                    GUILayout.BeginHorizontal();
                    if (hero.alive) {
                        GUILayout.Label((hero == e.activeHero ? "▶ " : "") + hero.def.name, labelStyle, GUILayout.Width(80));
                        GUILayout.Label(hero.lives + "/" + hero.def.lives + " жизней", labelStyle, GUILayout.Width(110));
                        foreach (Card card in hero.items) {
                            GUILayout.Label(new GUIContent(Art.Texture(ItemIcon(card.kind))), iconStyle);
                        }
                    } else {
                        GUILayout.Label(hero.def.name + " — погиб", labelStyle);
                    }
                    GUILayout.EndHorizontal();
                }
            }
            Hero key = e.players.SelectMany(p => p.heroes).FirstOrDefault(h => h.alive && h.Has(CardKind.Key));
            Hero canister = e.players.SelectMany(p => p.heroes).FirstOrDefault(h => h.alive && h.Has(CardKind.Canister));
            string keyStatus = key != null ? "у " + key.def.name : OnBoard(CardKind.Key) ? "лежит на поле" : "ещё не найден";
            string canisterStatus = canister != null ? "у " + canister.def.name : OnBoard(CardKind.Canister) ? "лежит на поле" : "ещё не найдена";
            GUILayout.Space(4);
            GUILayout.Label("<b>Ключ:</b> " + keyStatus + " · <b>Канистра:</b> " + canisterStatus, labelStyle);
        }

        private void DrawLog(GameEngine e) {
            GUILayout.Space(4);
            logScroll = GUILayout.BeginScrollView(logScroll, GUILayout.Height(150));
            foreach (string line in e.log.Skip(System.Math.Max(0, e.log.Count - 40))) {
                GUILayout.Label(line, logStyle);
            }
            GUILayout.EndScrollView();
        }

        private bool OnBoard(CardKind kind) {
            return engine.board.cells.Any(c => c.loot.Any(card => card.kind == kind));
        }

        /// <summary>Что находится на клетке под курсором.</summary>
        private void DrawCellHint(GameEngine e) {
            if (hoveredCell == null) return;
            Cell cell = hoveredCell;
            var parts = new List<string>();
            if (cell.isStart) parts.Add("старт");
            if (cell.isCar) parts.Add("машина: с ключом и канистрой здесь можно уехать");
            if (cell.HasClosedCard) parts.Add("закрытая карточка — встаньте, чтобы открыть");
            if (cell.monster != null) parts.Add("монстр: " + cell.monster.name + " (ходит на " + cell.monster.stepBonus + ")");
            foreach (Hero hero in cell.heroes.Where(h => h.alive)) {
                parts.Add(hero.def.name + " (" + hero.owner.name + "), жизней " + hero.lives +
                    (hero.items.Count > 0 ? ", вещи: " + string.Join(", ", hero.items.Select(c => c.Title)) : ""));
            }
            if (cell.HasLoot) parts.Add("на клетке лежит: " + string.Join(", ", cell.loot.Select(c => c.Title)));
            for (int s = 0; s < 4; s++) {
                if (cell.openings[s] != Opening.None && cell.openings[s] != Opening.Wall) {
                    parts.Add(GameEngine.OpeningName(cell.openings[s]) + " на " + DirectionName((Side)s) + (cell.boarded[s] ? " — заколочено" : ""));
                }
            }
            if (highlightPaths != null && highlightPaths.ContainsKey(cell)) {
                parts.Add("можно дойти за " + (highlightPaths[cell].Length - 1) + " шагов");
            }
            GUILayout.Label("<b>Клетка " + (cell.x + 1) + "," + (cell.y + 1) + ":</b> " + string.Join("; ", parts), hintStyle);
        }
    }
}
