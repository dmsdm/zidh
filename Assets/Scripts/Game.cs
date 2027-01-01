using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Zombies {
    /// <summary>
    /// Управляет партией: строит поле, рисует фишки и интерфейс,
    /// превращает клики и нажатия пульта в вызовы GameEngine.
    /// Справа — только журнал событий; вертушка и ходы — во всплывающих окнах поверх поля.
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
        private readonly Dictionary<Cell, GameObject> routeOverlays = new Dictionary<Cell, GameObject>();

        private Vector2 logScroll;
        private bool stylesReady;
        private GUIStyle labelStyle;
        private GUIStyle boxStyle;
        private GUIStyle cardStyle;
        private GUIStyle overlayStyle;
        private GUIStyle buttonStyle;
        private GUIStyle smallButtonStyle;
        private GUIStyle toggleStyle;
        private GUIStyle logStyle;
        private GUIStyle tagStyle;
        private GUIStyle hintStyle;
        private GUIStyle inventoryStyle;
        private float statusBoxHeight;
        private GUIStyle titleStyle;
        private GUIStyle subtitleStyle;
        private GUIStyle menuButtonStyle;
        private GUIStyle eventTitleStyle;
        private Texture2D panelTexture;
        private Texture2D dimTexture;
        private Texture2D focusPixel;

        private enum GameScreen { Menu, Game }
        private enum Modal { None, Menu, Pause, Help, GameOver, Zombie, Turn, Pickup, AfterMove, Death, Kill }

        private GameScreen screen = GameScreen.Menu;
        private bool paused;
        private bool showHelp;
        private int playerCount = 2;
        private Difficulty difficulty = Difficulty.Normal;
        private int seed = (int)System.DateTime.Now.Ticks & 0x7fffffff;

        private Texture2D eventIcon;
        private string eventTitle = "";
        private string eventDetail = "";
        private Texture2D pendingIcon;
        private string pendingTitle;
        private string pendingDetail;
        private bool spinning;
        private bool cosmeticSpin;
        private float spinTime;
        private float arrowAngle;
        private float arrowFrom;
        private float arrowTo;

        private bool zombieWindow;
        private bool pickupWindowOpen;
        private bool deathWindowOpen;
        private bool killWindowOpen;
        private Texture2D killIcon;
        private readonly List<string> killPopupLines = new List<string>();
        private readonly List<string> deathPopupLines = new List<string>();
        private readonly List<string> pickupPopupLines = new List<string>();
        private bool moveDialogConfirmed;
        private readonly List<string> zombieLines = new List<string>();
        private readonly List<string> pickupLines = new List<string>();
        private int processedLogCount;
        private int seenLogCount;

        private Phase? lastEnginePhase;
        private Cell hoveredCell;

        // ---------- Управление с пульта ----------
        private class FocusItem {
            public string id;
            public Rect rect;
            public System.Action action;
            public Cell cell;
            public bool defaultFocus;
        }

        private readonly List<FocusItem> focusItems = new List<FocusItem>();
        private string focusedId;
        private string focusScope = "";
        private bool remoteMode;
        private float nextRepeatTime;
        private int lastDirX, lastDirY;
        private int focusCounter;

        private static readonly Color FloorColor = new Color(0.85f, 0.8f, 0.7f);
        private static readonly Color OutdoorColor = new Color(0.4f, 0.62f, 0.32f);
        private static readonly Color StartColor = new Color(0.95f, 0.85f, 0.3f);
        private static readonly Color CarColor = new Color(0.8f, 0.12f, 0.12f);
        private static readonly Color CardColor = new Color(0.5f, 0.32f, 0.15f);
        private static readonly Color TargetColor = new Color(0.95f, 0.45f, 0.2f);
        private static readonly Color WallColor = new Color(0.04f, 0.04f, 0.05f);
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

        private float UiScale {
            get { return Mathf.Max(1f, Mathf.Min(Screen.width / 1300f, Screen.height / 760f)); }
        }

        private static float PanelWidth {
            get { return Mathf.Min(390f, Screen.width / Mathf.Max(1f, Screen.height) * 310f); }
        }

        private static float HudMargin {
            get { return 235f; }
        }

        private Modal CurrentModal() {
            if (screen == GameScreen.Menu) return showHelp ? Modal.Help : Modal.Menu;
            if (paused) return showHelp ? Modal.Help : Modal.Pause;
            if (showHelp) return Modal.Help;
            if (engine == null) return Modal.Menu;
            if (engine.phase == Phase.GameOver) return Modal.GameOver;
            if (deathWindowOpen) return Modal.Death;
            if (killWindowOpen) return Modal.Kill;
            if (pickupWindowOpen) return Modal.Pickup;
            if (engine.phase == Phase.AfterMove) return Modal.AfterMove;
            if (zombieWindow) return Modal.Zombie;
            if (engine.phase == Phase.ChooseHero || engine.phase == Phase.Roll || engine.phase == Phase.Battle) return Modal.Turn;
            if ((engine.phase == Phase.Move || engine.phase == Phase.BattleEscape) && !moveDialogConfirmed) return Modal.Turn;
            return Modal.None;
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
            camera.rect = new Rect(0, 0, 0.72f, 1);
            camera.orthographic = true;
        }

        private void EnsureStyles() {
            if (stylesReady) return;
            stylesReady = true;
            panelTexture = new Texture2D(1, 1);
            panelTexture.SetPixel(0, 0, new Color(0.12f, 0.12f, 0.14f, 0.96f));
            panelTexture.Apply();
            dimTexture = new Texture2D(1, 1);
            dimTexture.SetPixel(0, 0, new Color(0f, 0f, 0f, 0.4f));
            dimTexture.Apply();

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

            cardStyle = new GUIStyle(boxStyle);
            cardStyle.padding = new RectOffset(12, 12, 10, 10);

            overlayStyle = new GUIStyle(boxStyle);
            overlayStyle.normal.background = dimTexture;

            buttonStyle = new GUIStyle(GUI.skin.button);
            buttonStyle.fontSize = 18;
            buttonStyle.fixedHeight = 40;
            buttonStyle.padding = new RectOffset(8, 8, 4, 4);
            buttonStyle.wordWrap = true;

            smallButtonStyle = new GUIStyle(buttonStyle);
            smallButtonStyle.fontSize = 14;
            smallButtonStyle.fixedHeight = 30;

            toggleStyle = new GUIStyle(GUI.skin.toggle);
            toggleStyle.fontSize = 17;
            toggleStyle.fixedHeight = 30;
            toggleStyle.normal.textColor = Color.white;
            toggleStyle.hover.textColor = Color.white;

            logStyle = new GUIStyle(GUI.skin.box);
            logStyle.normal.background = panelTexture;
            logStyle.normal.textColor = Color.white;
            logStyle.fontSize = 15;
            logStyle.wordWrap = true;
            logStyle.padding = new RectOffset(8, 8, 6, 6);

            tagStyle = new GUIStyle(GUI.skin.box);
            tagStyle.normal.background = panelTexture;
            tagStyle.normal.textColor = Color.white;
            tagStyle.fontSize = 14;
            tagStyle.padding = new RectOffset(6, 6, 2, 2);
            tagStyle.alignment = TextAnchor.MiddleCenter;

            hintStyle = new GUIStyle(labelStyle);
            hintStyle.fontSize = 15;
            hintStyle.normal.textColor = new Color(1f, 0.9f, 0.5f);

            inventoryStyle = new GUIStyle(labelStyle);
            inventoryStyle.fontSize = 14;
            inventoryStyle.wordWrap = false;

            titleStyle = new GUIStyle(labelStyle);
            titleStyle.fontSize = 32;
            titleStyle.alignment = TextAnchor.MiddleCenter;

            subtitleStyle = new GUIStyle(labelStyle);
            subtitleStyle.fontSize = 17;
            subtitleStyle.alignment = TextAnchor.MiddleCenter;

            menuButtonStyle = new GUIStyle(buttonStyle);
            menuButtonStyle.fontSize = 22;
            menuButtonStyle.fixedHeight = 50;

            eventTitleStyle = new GUIStyle(labelStyle);
            eventTitleStyle.fontSize = 22;
            eventTitleStyle.wordWrap = true;
        }

        // ---------- Старт партии и сцена ----------

        private void StartGame() {
            foreach (GameObject token in heroTokens.Values.Concat(monsterTokens.Values)
                .Concat(cardTokens.Values).Concat(lootTokens.Values)) {
                Destroy(token);
            }
            heroTokens.Clear();
            monsterTokens.Clear();
            cardTokens.Clear();
            lootTokens.Clear();
            ClearRouteOverlays();
            engine = new GameEngine(playerCount, seed++, difficulty);
            BuildScenery(engine.board);
            screen = GameScreen.Game;
            paused = false;
            showHelp = false;
            zombieWindow = false;
            pickupWindowOpen = false;
            deathWindowOpen = false;
            deathPopupLines.Clear();
            killWindowOpen = false;
            killPopupLines.Clear();
            killIcon = null;
            moveDialogConfirmed = false;
            pickupLines.Clear();
            zombieLines.Clear();
            processedLogCount = engine.log.Count;
            seenLogCount = engine.log.Count;
            spinning = false;
            lastEnginePhase = engine.phase;
            arrowAngle = 0f;
            focusedId = null;
            ClearEventCard();
        }

        private void BuildScenery(Board board) {
            alignTiles.Build(board);
            foreach (Tile tile in alignTiles.tiles) {
                string sprite = tile.cell.isStart ? "dirt" : tile.cell.isOutdoor ? "grass" : "floor_house";
                Art.Quad(sprite, new Vector3(tile.x, tile.y, -0.06f), 0.9f, Color.white, "Floor")
                    .transform.parent = tile.transform;
            }
            Art.Quad("car", new Vector3(board.carCell.x, board.carCell.y, -0.08f), 0.95f, Color.white, "Car")
                .transform.parent = alignTiles.transform;
        }

        private static void Quit() {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        // ---------- Вертушка ----------

        private bool CanSpin {
            get { return engine != null && !spinning && !zombieWindow && (engine.phase == Phase.Roll || engine.phase == Phase.Battle); }
        }

        private static float SectorAngle(Sector sector) {
            switch (sector) {
                case Sector.Bite: return 45f;
                case Sector.Ranged: return 135f;
                case Sector.Melee: return 225f;
                default: return 315f;
            }
        }

        private static string RussianEnding(int n, string one, string many) {
            return n == 1 ? "" : n < 5 ? one : many;
        }

        private void SpinAction() {
            if (!CanSpin) return;
            moveDialogConfirmed = false;
            GameEngine e = engine;
            Hero hero = e.activeHero;
            bool battle = e.phase == Phase.Battle;
            if (battle) e.BattleSpin(); else e.Spin();
            string icon;
            string title;
            string detail;
            int steps = hero != null ? Mathf.Max(0, e.Steps(hero)) : 0;
            string stepWord = " шаг" + RussianEnding(steps, "а", "ов");
            if (!battle) {
                icon = "steps";
                title = steps + stepWord;
                detail = steps > 0 ? "Выберите клетку — путь подсветится синим (клик по герою — остаться)" : "Кликните на клетку героя, чтобы остаться";
            } else if (e.phase == Phase.BattleEscape) {
                icon = "escape";
                title = "Побег";
                detail = "Убегите на " + steps + stepWord + " — голубые клетки";
            } else if (e.lastSector == Sector.Bite) {
                if (!hero.alive) {
                    icon = "steps";
                    title = e.current.name;
                    detail = "Крутите вертушку";
                } else if (e.log.Count > 0 && e.log[e.log.Count - 1].Contains("автоматически применяет аптечку")) {
                    icon = "medkit";
                    title = "Аптечка!";
                    detail = "Аптечка спасла от гибели: жизней теперь " + hero.lives;
                } else {
                    icon = "bite";
                    title = "Укус";
                    detail = "−1 жизнь · осталось " + hero.lives;
                }
            } else {
                bool melee = e.lastSector == Sector.Melee;
                icon = melee ? "melee" : "ranged";
                title = melee ? "Клинки" : "Прицел";
                if (e.phase != Phase.Battle && e.phase != Phase.BattleEscape) {
                    icon = "steps";
                    title = e.current.name;
                    detail = "Крутите вертушку";
                } else {
                    detail = (melee ? "Холодного" : "Огнестрельного") + " оружия нет — крутите ещё";
                }
            }
            StartSpin(battle ? e.lastSector : (Sector)(-1), icon, title, detail);
        }

        private void StartCosmeticSpin() {
            StartSpin((Sector)(-1), "steps", "", "");
            cosmeticSpin = true;
        }

        private void StartSpin(Sector sector, string icon, string title, string detail) {
            cosmeticSpin = false;
            pendingIcon = Art.Ui(icon);
            pendingTitle = title;
            pendingDetail = detail;
            spinning = true;
            spinTime = 0f;
            arrowFrom = arrowAngle;
            float target = (int)sector >= 0 ? SectorAngle(sector) : UnityEngine.Random.Range(0f, 360f);
            arrowTo = arrowFrom + 720f + (target - arrowFrom % 360f + 360f * 2) % 360f;
            eventTitle = "";
            eventDetail = "";
        }

        private void ClearEventCard() {
            eventIcon = null;
            eventTitle = "";
            eventDetail = "";
        }

        private void Show(string spriteIcon, string title, string detail) {
            Show(Art.Ui(spriteIcon) ?? Art.Texture(spriteIcon), title, detail);
        }

        private void Show(Texture2D icon, string title, string detail) {
            eventIcon = icon;
            eventTitle = title ?? "";
            eventDetail = detail ?? "";
        }

        // ---------- Обновление ----------

        private void Update() {
            Camera camera = GetComponent<Camera>();
            float scale = UiScale;
            float panelWidth = Mathf.Min(PanelWidth, Screen.width / scale);
            float leftPx = Mathf.Min(HudMargin * scale, Screen.width * 0.2f);
            camera.rect = new Rect(leftPx / Screen.width, 0,
                Mathf.Max(0.2f, (Screen.width - leftPx - panelWidth * scale - 8 * scale) / Screen.width), 1f);
            float aspect = camera.rect.width * Screen.width / (float)(camera.rect.height * Screen.height);
            camera.orthographicSize = Mathf.Max(Board.Size / 2f + 0.3f, (Board.Size / 2f + 0.3f) / aspect);

            if (spinning) {
                spinTime = Mathf.Min(1f, spinTime + Time.deltaTime / 1.15f);
                float eased = 1f - (1f - spinTime) * (1f - spinTime) * (1f - spinTime);
                arrowAngle = Mathf.Lerp(arrowFrom, arrowTo, eased);
                if (spinTime >= 1f) {
                    spinning = false;
                    if (!cosmeticSpin) Show(pendingIcon != null ? pendingIcon : Art.Ui("steps"), pendingTitle, pendingDetail);
                }
            }

            if (engine != null) {
                if (lastEnginePhase.HasValue && engine.phase != lastEnginePhase.Value && !spinning &&
                    (engine.phase == Phase.Roll || engine.phase == Phase.ChooseHero || engine.phase == Phase.Battle)) {
                    ClearEventCard();
                }
                lastEnginePhase = engine.phase;
            }

            TrackZombiePhase();
            HandleRemoteInput();

            FocusItem focused = FindFocused();
            if (remoteMode && focused != null && focused.cell != null) {
                hoveredCell = focused.cell;
            } else if (ModalAtBoard() != Modal.None) {
                hoveredCell = null;
            } else {
                RaycastHit hit;
                Tile hovered = Physics.Raycast(camera.ScreenPointToRay(Input.mousePosition), out hit) ? hit.collider.GetComponent<Tile>() : null;
                hoveredCell = hovered != null && AllowedBoardCells().ContainsKey(hovered.cell) ? hovered.cell : null;
            }

            if (engine != null) {
                SyncTokens();
                SyncRouteOverlays();
            } else {
                ClearRouteOverlays();
            }
        }

        private Modal ModalAtBoard() {
            return CurrentModal();
        }

        private void LateUpdate() {
            if (engine != null && alignTiles != null && alignTiles.tiles != null) Repaint();
        }

        private void TrackZombiePhase(bool openPickupPopup = false) {
            if (engine == null) return;
            if (engine.log.Count < processedLogCount) processedLogCount = 0;
            bool zombieActivity = false;
            var newPickups = new List<string>();
            var newDeaths = new List<string>();
            var newKills = new List<string>();
            for (int i = processedLogCount; i < engine.log.Count; i++) {
                string line = engine.log[i];
                if (line.Contains(" погибает.")) {
                    newDeaths.Add(line);
                } else if (line.Contains(" убивает ")) {
                    newKills.Add(line);
                } else if (line == "Ходят монстры.") {
                    zombieActivity = true;
                } else if (line.Contains(", выпало ") || line.Contains("вырывает доски")) {
                    zombieActivity = true;
                    zombieLines.Add(line);
                } else if (line.Contains(" находит: ") || line.Contains(" подбирает: ") || line.Contains("находит карточку персонажа")) {
                    pickupLines.Add(line);
                    newPickups.Add(line);
                    if (pickupLines.Count > 3) pickupLines.RemoveAt(0);
                }
            }
            processedLogCount = engine.log.Count;
            while (zombieLines.Count > 4) zombieLines.RemoveAt(0);
            if (zombieActivity && !paused && !showHelp && engine.phase != Phase.GameOver) {
                bool wasOpen = zombieWindow;
                zombieWindow = true;
                if (!wasOpen && !spinning) StartCosmeticSpin();
            }
            if (openPickupPopup && newPickups.Count > 0 && engine.phase != Phase.GameOver) {
                pickupPopupLines.Clear();
                pickupPopupLines.AddRange(newPickups);
                pickupWindowOpen = true;
            }
            if (newDeaths.Count > 0 && engine.phase != Phase.GameOver) {
                deathPopupLines.Clear();
                deathPopupLines.AddRange(newDeaths);
                deathWindowOpen = true;
            }
            if (newKills.Count > 0 && engine.phase != Phase.GameOver) {
                killPopupLines.Clear();
                killPopupLines.AddRange(newKills);
                killIcon = IconForKillLine(newKills[0]);
                killWindowOpen = true;
            }
        }

        // ---------- Ввод: пульт, клавиатура, мышь ----------

        public void CellClicked(Cell cell) {
            if (engine == null || paused || showHelp || zombieWindow || spinning) return;
            GameEngine e = engine;
            switch (e.phase) {
                case Phase.ChooseHero:
                    Hero chosen = cell.heroes.FirstOrDefault(h => h.alive && h.owner == e.current);
                    if (chosen != null) e.ChooseHero(chosen);
                    break;
                case Phase.Move:
                    if (cell == e.activeHero.cell) {
                        pickupLines.Clear();
                        e.Stay();
                        TrackZombiePhase(true);
                    } else if (e.Reachable(e.activeHero).ContainsKey(cell)) {
                        pickupLines.Clear();
                        e.MoveHeroTo(cell);
                        TrackZombiePhase(true);
                    }
                    break;
                case Phase.BattleEscape:
                    if (e.EscapeReachable().ContainsKey(cell)) {
                        e.EscapeTo(cell);
                        TrackZombiePhase(true);
                    }
                    break;
            }
        }

        /// <summary>Клетки поля, которые разрешено выбирать в текущей ситуации.</summary>
        private Dictionary<Cell, Cell[]> AllowedBoardCells() {
            var result = new Dictionary<Cell, Cell[]>();
            if (engine == null || paused || showHelp || zombieWindow || pickupWindowOpen || deathWindowOpen || killWindowOpen) return result;
            if (engine.phase == Phase.ChooseHero) {
                foreach (Hero h in engine.current.heroes.Where(h => h.alive)) result[h.cell] = new[] { h.cell };
                return result;
            }
            if (ModalAtBoard() != Modal.None) return result;
            if (engine.phase == Phase.Move) {
                foreach (var pair in engine.Reachable(engine.activeHero)) result[pair.Key] = pair.Value;
                result[engine.activeHero.cell] = new[] { engine.activeHero.cell };
                return result;
            }
            if (engine.phase == Phase.BattleEscape) return engine.EscapeReachable();
            return result;
        }

        private void HandleRemoteInput() {
            if (Input.GetMouseButtonDown(0)) remoteMode = false;

            if (Input.GetKeyDown(KeyCode.Escape) || Input.GetKeyDown(KeyCode.JoystickButton1)) {
                if (showHelp) {
                    showHelp = false;
                } else if (killWindowOpen) {
                    killWindowOpen = false;
                } else if (deathWindowOpen) {
                    deathWindowOpen = false;
                } else if (pickupWindowOpen) {
                    pickupWindowOpen = false;
                } else if (zombieWindow) {
                    zombieWindow = false;
                } else if (screen == GameScreen.Game) {
                    paused = !paused;
                }
                return;
            }
            if (Input.GetKeyDown(KeyCode.Space) && screen == GameScreen.Game && !paused && !showHelp && CanSpin) {
                SpinAction();
            }

            EnsureValidFocus();
            if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter) || Input.GetKeyDown(KeyCode.JoystickButton0)) {
                FocusItem item = FindFocused();
                if (item != null) {
                    remoteMode = true;
                    item.action();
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
            if (focusItems.Count == 0) return;
            if (FindFocused() != null) return;
            FocusItem preferred = focusItems.FirstOrDefault(i => i.defaultFocus) ?? focusItems[0];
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

        private void AddFocusItem(Rect localRect, string id, System.Action action, bool defaultFocus) {
            Vector2 p0 = GUIUtility.GUIToScreenPoint(new Vector2(localRect.xMin, localRect.yMin));
            Vector2 p1 = GUIUtility.GUIToScreenPoint(new Vector2(localRect.xMax, localRect.yMax));
            var rect = new Rect(Mathf.Min(p0.x, p1.x), Mathf.Min(p0.y, p1.y),
                Mathf.Abs(p1.x - p0.x), Mathf.Abs(p1.y - p0.y));
            focusItems.Add(new FocusItem { id = id, rect = rect, action = action, defaultFocus = defaultFocus });
            if (remoteMode && focusedId == id && Event.current.type == EventType.Repaint) DrawBars(localRect);
        }

        private bool FocusButton(string text, GUIStyle style, System.Action action, bool focusable = true, bool defaultFocus = false) {
            bool clicked = GUILayout.Button(text, style);
            if (focusable) {
                string id = focusScope + ":" + focusCounter++;
                AddFocusItem(GUILayoutUtility.GetLastRect(), id, action, defaultFocus);
            }
            return clicked;
        }

        private bool FocusToggle(bool value, string text, GUIStyle style, System.Action<bool> onChange, bool defaultFocus = false) {
            bool next = GUILayout.Toggle(value, text, style);
            string id = focusScope + ":t" + focusCounter++;
            AddFocusItem(GUILayoutUtility.GetLastRect(), id, () => onChange(!value), defaultFocus);
            return next;
        }

        private void RegisterBoardFocus() {
            var allowed = AllowedBoardCells();
            if (allowed.Count == 0) return;
            Camera camera = GetComponent<Camera>();
            bool first = true;
            foreach (var pair in allowed.OrderBy(p => engine.phase == Phase.Move && p.Key == engine.activeHero.cell ? int.MaxValue : p.Value.Length)) {
                Cell cell = pair.Key;
                Vector3 bottomLeft = camera.WorldToScreenPoint(new Vector3(cell.x - 0.5f, cell.y - 0.5f, 0f));
                Vector3 topRight = camera.WorldToScreenPoint(new Vector3(cell.x + 0.5f, cell.y + 0.5f, 0f));
                float x = Mathf.Min(bottomLeft.x, topRight.x);
                float y = Screen.height - Mathf.Max(bottomLeft.y, topRight.y);
                float w = Mathf.Abs(topRight.x - bottomLeft.x);
                float h = Mathf.Abs(topRight.y - bottomLeft.y);
                focusItems.Add(new FocusItem {
                    id = "cell:" + cell.x + ":" + cell.y,
                    rect = new Rect(x, y, w, h),
                    action = () => CellClicked(cell),
                    cell = cell,
                    defaultFocus = first
                });
                first = false;
            }
        }

        private void DrawBars(Rect r) {
            if (focusPixel == null) {
                focusPixel = new Texture2D(1, 1);
                focusPixel.SetPixel(0, 0, Color.white);
                focusPixel.Apply();
            }
            Color previous = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, Mathf.PingPong(Time.unscaledTime * 2f, 0.3f) + 0.7f);
            const float t = 3f;
            GUI.DrawTexture(new Rect(r.xMin - t, r.yMin - t, r.width + 2 * t, t), focusPixel);
            GUI.DrawTexture(new Rect(r.xMin - t, r.yMax, r.width + 2 * t, t), focusPixel);
            GUI.DrawTexture(new Rect(r.xMin - t, r.yMin, t, r.height), focusPixel);
            GUI.DrawTexture(new Rect(r.xMax, r.yMin, t, r.height), focusPixel);
            GUI.color = previous;
        }

        private void DrawFocusOutline() {
            EnsureValidFocus();
            if (!remoteMode || Event.current.type != EventType.Repaint) return;
            FocusItem item = FindFocused();
            if (item == null || item.cell == null) return;
            float scale = UiScale;
            Rect r = item.rect;
            DrawBars(new Rect(r.x / scale, r.y / scale, r.width / scale, r.height / scale));
        }

        // ---------- Фишки ----------

        private static void MoveTowards(GameObject token, Cell cell, float z, float dx = 0f) {
            Vector3 target = new Vector3(cell.x, cell.y, z);
            target.x += dx;
            token.transform.position = Vector3.MoveTowards(token.transform.position, target, 8f * Time.deltaTime);
        }

        private void SyncTokens() {
            foreach (Hero hero in engine.players.SelectMany(p => p.heroes)) {
                GameObject token;
                bool exists = heroTokens.TryGetValue(hero, out token) && token != null;
                if (!exists && hero.alive) {
                    token = Art.Quad(HeroSprites[(int)hero.def.id], new Vector3(hero.cell.x, hero.cell.y, -0.4f), 0.9f, Color.white, hero.def.name);
                    heroTokens[hero] = token;
                } else if (exists && !hero.alive) {
                    Destroy(token);
                    heroTokens.Remove(hero);
                }
                if (token != null) {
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
                    token = Art.Quad(MonsterSprite(monster.kind), new Vector3(monster.cell.x, monster.cell.y, -0.5f), 0.95f, Color.white, monster.name);
                    monsterTokens[monster] = token;
                }
                MoveTowards(token, monster.cell, -0.5f);
            }
            SyncCellTokens(cardTokens, engine.board.cells.Where(c => c.HasClosedCard),
                c => Art.Quad("card", new Vector3(c.x, c.y, -0.3f), 0.7f, Color.white, "Card"));
            SyncCellTokens(lootTokens, engine.board.cells.Where(c => c.HasLoot),
                c => Art.Quad("gold", new Vector3(c.x, c.y, -0.2f), 0.5f, Color.white, "Loot"));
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

        private void ClearRouteOverlays() {
            foreach (GameObject go in routeOverlays.Values) {
                if (go != null) Destroy(go);
            }
            routeOverlays.Clear();
        }

        private void SyncRouteOverlays() {
            var allowed = AllowedBoardCells();
            var pathCells = new HashSet<Cell>();
            if (hoveredCell != null && allowed.ContainsKey(hoveredCell)) {
                foreach (Cell step in allowed[hoveredCell].Skip(1)) pathCells.Add(step);
                pathCells.Add(hoveredCell);
            }
            var stale = routeOverlays.Keys.Where(c => !allowed.ContainsKey(c)).ToList();
            foreach (Cell cell in stale) {
                if (routeOverlays[cell] != null) Destroy(routeOverlays[cell]);
                routeOverlays.Remove(cell);
            }
            foreach (Cell cell in allowed.Keys) {
                GameObject overlay;
                if (!routeOverlays.TryGetValue(cell, out overlay) || overlay == null) {
                    overlay = new GameObject("RouteOverlay");
                    overlay.layer = 2;
                    overlay.AddComponent<MeshFilter>().mesh = Art.QuadMesh();
                    overlay.AddComponent<MeshRenderer>().material = new Material(Shader.Find("Zombies/Sprite"));
                    overlay.transform.position = new Vector3(cell.x, cell.y, -0.09f);
                    overlay.transform.localScale = new Vector3(0.94f, 0.94f, 1f);
                    routeOverlays[cell] = overlay;
                }
                Color c = pathCells.Contains(cell) ? new Color(0.15f, 0.6f, 1f, 0.68f) : new Color(0.2f, 0.6f, 1f, 0.16f);
                overlay.GetComponent<MeshRenderer>().material.color = c;
            }
        }

        // ---------- Отрисовка поля и интерфейса ----------

        private void Repaint() {
            GameEngine e = engine;
            Dictionary<Cell, Cell[]> paths = AllowedBoardCells();
            HashSet<Cell> highlighted = paths.Count > 0 ? new HashSet<Cell>(paths.Keys) : null;
            foreach (Tile tile in alignTiles.tiles) {
                Cell cell = tile.cell;
                Color color = FloorColor;
                if (cell.isOutdoor) color = OutdoorColor;
                if (cell.isStart) color = StartColor;
                if (cell.isCar) color = CarColor;
                if (cell.HasClosedCard) color = CardColor;
                if (highlighted != null && highlighted.Contains(cell) && cell.monster != null && e.phase == Phase.Move) {
                    color = TargetColor;
                }
                tile.SetColor(color);
                Transform floor = tile.transform.Find("Floor");
                if (floor != null) floor.GetComponent<MeshRenderer>().material.color = Color.white;
                for (int s = 0; s < 4; s++) {
                    var side = (Side)s;
                    Opening opening = cell.openings[s];
                    if (opening == Opening.None || side == Side.South || side == Side.East) continue;
                    alignTiles.SetWallColor(cell, side, cell.boarded[s] ? BoardedColor
                        : opening == Opening.Door ? DoorColor : opening == Opening.Window ? WindowColor : WallColor);
                }
            }
        }

        private void OnGUI() {
            EnsureStyles();
            focusItems.Clear();
            focusCounter = 0;
            focusScope = CurrentModal().ToString() + (engine != null ? ((int)engine.phase).ToString() : "");
            float scale = UiScale;
            GUI.matrix = Matrix4x4.TRS(Vector3.zero, Quaternion.identity, new Vector3(scale, scale, 1f));

            if (screen == GameScreen.Menu) {
                DrawMenu();
                if (showHelp) {
                    focusItems.Clear();
                    DrawHelp();
                }
                DrawFocusOutline();
                return;
            }
            if (engine == null) return;

            if (Event.current.type == EventType.Repaint) DrawTargetMarkers();
            DrawBoardLabels();
            DrawBoardStatusHint();
            DrawLeftInventory();
            RegisterBoardFocus();

            // Справа — только журнал событий.
            float width = Screen.width / scale;
            float height = Screen.height / scale;
            float panelWidth = Mathf.Min(PanelWidth, width);
            var panel = new Rect(width - panelWidth, 0, panelWidth, height);
            GUI.Box(panel, GUIContent.none, boxStyle);
            GUILayout.BeginArea(new Rect(panel.x + 10, 10, panel.width - 20, panel.height - 20));
            GUILayout.Label("<b>Журнал событий</b>", labelStyle);
            GUILayout.Space(4);
            if (seenLogCount != engine.log.Count) {
                seenLogCount = engine.log.Count;
                logScroll.y = float.MaxValue;
            }
            logScroll = GUILayout.BeginScrollView(logScroll, GUILayout.ExpandHeight(true));
            foreach (string line in engine.log.Skip(System.Math.Max(0, engine.log.Count - 80))) {
                GUILayout.Label(line, logStyle);
            }
            GUILayout.EndScrollView();
            GUILayout.EndArea();

            Modal modal = CurrentModal();
            if (modal != Modal.None) {
                focusItems.Clear();
                switch (modal) {
                    case Modal.Pause: DrawPause(); break;
                    case Modal.Help: DrawHelp(); break;
                    case Modal.GameOver: DrawGameOver(); break;
                    case Modal.Zombie: DrawZombieWindow(); break;
                    case Modal.Death: DrawDeathWindow(); break;
                    case Modal.Kill: DrawKillWindow(); break;
                    case Modal.Pickup: DrawPickupWindow(); break;
                    case Modal.AfterMove: DrawAfterMoveWindow(); break;
                    case Modal.Turn: DrawTurnWindow(); break;
                }
            }
            DrawFocusOutline();
        }

        private static Color PlayerColor(int index) {
            switch (index % 5) {
                case 0: return new Color(1f, 0.88f, 0.3f);
                case 1: return new Color(0.35f, 0.9f, 1f);
                case 2: return new Color(1f, 0.45f, 0.85f);
                case 3: return new Color(0.55f, 1f, 0.4f);
                default: return new Color(1f, 0.62f, 0.25f);
            }
        }

        private void DrawBoardLabels() {
            Camera camera = GetComponent<Camera>();
            float scale = UiScale;
            var cells = engine.players.SelectMany(p => p.heroes).Where(h => h.alive).Select(h => h.cell)
                .Concat(engine.monsters.Select(m => m.cell)).Distinct();
            foreach (Cell cell in cells) {
                var parts = new List<string>();
                var heroes = cell.heroes.Where(h => h.alive).ToList();
                if (cell.monster != null) parts.Add(cell.monster.name);
                parts.AddRange(heroes.Select(h => "И" + (h.owner.index + 1) + ": " + h.def.name + " · " + h.lives));
                if (parts.Count == 0) continue;
                bool active = engine.activeHero != null && cell == engine.activeHero.cell;
                int distinctOwners = heroes.Select(h => h.owner).Distinct().Count();
                Color textColor = heroes.Count > 0 && distinctOwners == 1 ? PlayerColor(heroes[0].owner.index) : Color.white;
                DrawTag(string.Join("  ", parts), new Vector3(cell.x, cell.y - 0.52f, 0f), camera, scale,
                    Mathf.Max(110, 24 + parts.Sum(x => x.Length) * 9), active, textColor);
            }
        }

        private void DrawTag(string text, Vector3 world, Camera camera, float scale, float width, bool active, Color textColor) {
            Vector3 screen = camera.WorldToScreenPoint(world);
            if (screen.z < 0) return;
            float fieldLeft = camera.rect.x * Screen.width / scale;
            float fieldWidth = camera.rect.width * Screen.width / scale;
            float x = Mathf.Clamp(screen.x / scale - width / 2, fieldLeft, fieldLeft + fieldWidth - width);
            float y = Mathf.Clamp((Screen.height - screen.y) / scale, 0f, Screen.height / scale - 22f);
            Color color = GUI.color;
            Color previousText = tagStyle.normal.textColor;
            tagStyle.normal.textColor = textColor;
            if (active) GUI.color = new Color(1f, 1f, 0.85f);
            GUI.Label(new Rect(x, y, width, 22), text, tagStyle);
            tagStyle.normal.textColor = previousText;
            GUI.color = color;
        }

        private void DrawTargetMarkers() {
            var allowed = AllowedBoardCells();
            if (allowed.Count == 0 || ModalAtBoard() != Modal.None) return;
            Camera camera = GetComponent<Camera>();
            float scale = UiScale;
            if (focusPixel == null) {
                focusPixel = new Texture2D(1, 1);
                focusPixel.SetPixel(0, 0, Color.white);
                focusPixel.Apply();
            }
            foreach (Cell cell in allowed.Keys) {
                Vector3 bottomLeft = camera.WorldToScreenPoint(new Vector3(cell.x - 0.48f, cell.y - 0.48f, 0f));
                Vector3 topRight = camera.WorldToScreenPoint(new Vector3(cell.x + 0.48f, cell.y + 0.48f, 0f));
                float x = Mathf.Min(bottomLeft.x, topRight.x) / scale;
                float y = (Screen.height - Mathf.Max(bottomLeft.y, topRight.y)) / scale;
                Rect r = new Rect(x, y, Mathf.Abs(topRight.x - bottomLeft.x) / scale, Mathf.Abs(topRight.y - bottomLeft.y) / scale);
                Color previous = GUI.color;
                GUI.color = new Color(0.3f, 0.85f, 1f, 0.8f);
                const float t = 2.5f;
                GUI.DrawTexture(new Rect(r.xMin, r.yMin, r.width, t), focusPixel);
                GUI.DrawTexture(new Rect(r.xMin, r.yMax - t, r.width, t), focusPixel);
                GUI.DrawTexture(new Rect(r.xMin, r.yMin, t, r.height), focusPixel);
                GUI.DrawTexture(new Rect(r.xMax - t, r.yMin, t, r.height), focusPixel);
                GUI.color = previous;
            }
        }

        private void DrawBoardStatusHint() {
            GameEngine e = engine;
            if (e.phase == Phase.GameOver) return;
            float scale = UiScale;
            string text = "<b>Раунд " + e.round + "\n" + e.current.name + "</b>";
            float boxH = 96;
            if (e.phase == Phase.Move && e.activeHero != null) {
                int steps = Mathf.Max(0, e.Steps(e.activeHero));
                text += "\n" + e.activeHero.def.name + ": " + steps + " шаг(а)";
                text += e.Reachable(e.activeHero).Count > 0
                    ? "\nСиний путь — идти\n«Своя» — стоять"
                    : "\nХодов нет — клик\nпо своей клетке";
                boxH = 150;
            } else if (e.phase == Phase.BattleEscape) {
                text += "\nПобег — выбери\nсиний путь";
                boxH = 126;
            }
            statusBoxHeight = boxH;
            GUI.Box(new Rect(8, 10, HudMargin - 16, boxH), text, boxStyle);
        }



        private void DrawLeftInventory() {
            float scale = UiScale;
            float startY = 18 + statusBoxHeight;
            float available = Screen.height / scale - startY - 12f;
            if (available < 60) return;
            float width = HudMargin - 16f;
            GUI.Box(new Rect(8, startY, width, available), GUIContent.none, boxStyle);

            float x0 = 15f;
            float innerWidth = width - 14f;
            float y = startY + 10f;
            float bottomLimit = startY + available - 12f;
            GUI.Label(new Rect(x0, y, innerWidth, 24), "<b>Вещи у героев:</b>", inventoryStyle);
            y += 28f;

            foreach (Hero hero in engine.players.SelectMany(p => p.heroes).Where(h => h.alive)) {
                if (y + 26 > bottomLimit) break;
                Color previousText = inventoryStyle.normal.textColor;
                inventoryStyle.normal.textColor = PlayerColor(hero.owner.index);
                GUI.Label(new Rect(x0, y, innerWidth, 22),
                    "И" + (hero.owner.index + 1) + " " + hero.def.name + " · " + hero.lives + " ж.", inventoryStyle);
                inventoryStyle.normal.textColor = previousText;
                y += 24f;

                if (hero.items.Count == 0) {
                    y += 6f;
                    continue;
                }
                int col = 0;
                foreach (Card item in hero.items) {
                    if (y + 26 > bottomLimit) break;
                    Texture2D icon = Art.Texture(ItemIcon(item.kind));
                    if (icon != null) {
                        GUI.DrawTexture(new Rect(x0 + col * 27f, y, 24, 24), icon);
                    } else {
                        GUI.Label(new Rect(x0 + col * 27f, y - 4, 26, 24), "?", inventoryStyle);
                    }
                    col++;
                    if (col >= 7) {
                        col = 0;
                        y += 27f;
                    }
                }
                if (col > 0) y += 30f;
                else y += 4f;
            }
        }

        private void CenterBox(float boxWidth, float boxHeight, System.Action content, bool dimField = true) {
            float width = Screen.width / UiScale;
            float height = Screen.height / UiScale;
            GUI.Box(new Rect(0, 0, width, height), GUIContent.none, dimField ? overlayStyle : boxStyle);
            boxWidth = Mathf.Min(boxWidth, width - 30f);
            boxHeight = Mathf.Min(boxHeight, height - 20f);
            var box = new Rect((width - boxWidth) / 2f, Mathf.Max(10f, (height - boxHeight) / 2f), boxWidth, boxHeight);
            GUI.Box(box, GUIContent.none, cardStyle);
            GUILayout.BeginArea(new Rect(box.x + 20, box.y + 16, box.width - 40, box.height - 32));
            content();
            GUILayout.EndArea();
        }

        private void DrawDialAndCard(Rect row) {
            const float dialSize = 132f;
            float x = row.x + 6f;
            float y = row.y;
            Rect dialRect = new Rect(x, y, dialSize, dialSize);
            Texture2D dialTexture = Art.Ui("dial");
            if (dialTexture != null) GUI.DrawTexture(dialRect, dialTexture);
            Vector2 pivot = new Vector2(dialRect.x + dialRect.width / 2f, dialRect.y + dialRect.height / 2f);
            int frame = ((int)Mathf.Round(arrowAngle / 5f) % 72 + 72) % 72;
            Texture2D arrowTexture = Art.Ui("Arrow/arrow_" + frame.ToString("00"));
            if (arrowTexture != null) GUI.DrawTexture(new Rect(pivot.x - 35, pivot.y - 35, 70, 70), arrowTexture);

            Event current = Event.current;
            if (current.type == EventType.MouseDown && dialRect.Contains(current.mousePosition) && CanSpin) {
                SpinAction();
                current.Use();
            }

            if (spinning || !string.IsNullOrEmpty(eventTitle)) {
                Rect card = new Rect(x + dialSize + 14f, y, row.width - dialSize - 20f, dialSize);
                GUI.Box(card, GUIContent.none, boxStyle);
                float textX = card.x + 12f;
                float textWidth = card.width - 24f;
                if (eventIcon != null && !spinning) {
                    GUI.DrawTexture(new Rect(card.x + 10f, card.y + 10f, 40, 40), eventIcon);
                }
                string title = spinning ? "Крутится…" : eventTitle;
                float titleX = !spinning && eventIcon != null ? card.x + 58f : textX;
                if (title.Length > 0) GUI.Label(new Rect(titleX, card.y + 12f, card.xMax - titleX - 8f, 34f), "<b>" + title + "</b>", labelStyle);
                if (!spinning && eventDetail.Length > 0) {
                    GUI.Label(new Rect(textX, card.y + 54f, textWidth, 72f), eventDetail, labelStyle);
                }
            }
        }

        private void DrawTurnWindow() {
            GameEngine e = engine;
            string title = e.phase == Phase.Battle
                ? e.current.name + " · бой: " + (e.battle != null ? e.activeHero.def.name + " против " + e.battle.monster.name : "")
                : e.phase == Phase.BattleEscape ? e.current.name + " · побег" : e.current.name + " ходит";
            int heroesCount = e.phase == Phase.ChooseHero ? e.current.heroes.Count(h => h.alive) : 0;
            Hero activeHero = e.activeHero;
            bool battleExtras = e.phase == Phase.Battle && activeHero != null &&
                (activeHero.Has(CardKind.Grenade) || activeHero.Has(CardKind.RocketLauncher));
            bool rollExtras = e.phase == Phase.Roll && activeHero != null &&
                (e.CanDriveAway(activeHero) || activeHero.Has(CardKind.Boards) || activeHero.cell.boarded.Any(b => b));
            float height = e.phase == Phase.ChooseHero ? Mathf.Max(230, 130 + heroesCount * 56)
                : e.phase == Phase.Move || e.phase == Phase.BattleEscape ? 365
                : 355 + (e.phase == Phase.Battle ? 52 : 0) + (battleExtras ? 46 : 0) + (rollExtras ? 96 : 0);
            CenterBox(570, height, () => {
                GUILayout.Label(title, titleStyle);
                if (e.phase == Phase.ChooseHero) {
                    GUILayout.Label("Выберите героя:", subtitleStyle);
                    bool first = true;
                    foreach (Hero candidate in e.current.heroes.Where(h => h.alive)) {
                        Hero pick = candidate;
                        string buttonText = pick.owner.name + ": " + pick.def.name + " (" + pick.lives + " ж.) — клетка " +
                            (pick.cell.x + 1) + "," + (pick.cell.y + 1);
                        if (FocusButton(buttonText, buttonStyle, () => e.ChooseHero(pick), true, first)) e.ChooseHero(pick);
                        first = false;
                    }
                    return;
                }

                Rect row = GUILayoutUtility.GetRect(530, 136);
                DrawDialAndCard(row);
                if (e.phase == Phase.Battle && activeHero != null) {
                    GUILayout.Label("<b>Холодное оружие:</b> " + WeaponNames(activeHero.items.Where(c => c.kind.IsMelee())), labelStyle);
                    GUILayout.Label("<b>Огнестрельное:</b> " + WeaponNames(activeHero.items.Where(c => c.kind.IsRanged())), labelStyle);
                }
                GUILayout.Space(6);

                if (e.phase == Phase.Move || e.phase == Phase.BattleEscape) {
                    if (spinning) {
                        GUILayout.Label("Стрелка останавливается…", subtitleStyle);
                    } else if (e.phase == Phase.Move) {
                        int moves = e.Reachable(e.activeHero).Count;
                        System.Action go = () => {
                            moveDialogConfirmed = true;
                            if (e.Reachable(e.activeHero).Count == 0) e.Stay();
                        };
                        string label = moves > 0 ? "Перейти на поле (" + Mathf.Max(0, e.Steps(e.activeHero)) + " шаг.)" : "Остаться на месте";
                        if (FocusButton(label, menuButtonStyle, go, true, true)) go();
                    } else {
                        if (FocusButton("Выбрать клетку побега", menuButtonStyle, () => moveDialogConfirmed = true, true, true)) moveDialogConfirmed = true;
                    }
                    return;
                }

                if (e.phase == Phase.Roll || e.phase == Phase.Battle) {
                    if (FocusButton(e.phase == Phase.Battle ? "Крутить в бою" : "Крутить вертушку", menuButtonStyle, SpinAction, true, true)) SpinAction();
                }
                if (e.phase == Phase.Battle && e.battle != null) {
                    Hero hero = e.activeHero;
                    if (hero.Has(CardKind.Grenade) && e.battle.monster.kind != CardKind.Boss) {
                        System.Action useGrenade = () => { e.UseGrenade(); TrackZombiePhase(true); };
                        if (FocusButton("Бросить гранату", buttonStyle, useGrenade)) useGrenade();
                    }
                    if (hero.Has(CardKind.RocketLauncher) && e.battle.monster.kind == CardKind.Boss) {
                        System.Action useRocket = () => { e.UseRocketLauncher(); TrackZombiePhase(true); };
                        if (FocusButton("Применить гранатомёт", buttonStyle, useRocket)) useRocket();
                    }
                }
                if (e.phase == Phase.Roll && e.activeHero != null) {
                    Hero hero = e.activeHero;
                    if (e.CanDriveAway(hero)) {
                        if (FocusButton("Уехать всем, кто у машины", buttonStyle, () => e.DriveAway(false))) e.DriveAway(false);
                        if (FocusButton("Уехать одному", buttonStyle, () => e.DriveAway(true))) e.DriveAway(true);
                    }
                    for (int s = 0; s < 4; s++) {
                        Side side = (Side)s;
                        if (hero.Has(CardKind.Boards) && e.CanBoard(hero, side)) {
                            if (FocusButton("Забить " + GameEngine.OpeningName(hero.cell.openings[s]) + " (" + SideShort(side) + ")", smallButtonStyle, () => e.NailBoard(side))) e.NailBoard(side);
                        }
                    }
                    for (int s = 0; s < 4; s++) {
                        Side side = (Side)s;
                        if (hero.cell.boarded[s]) {
                            if (FocusButton("Отодрать доски (" + SideShort(side) + ")", smallButtonStyle, () => e.PryBoard(side))) e.PryBoard(side);
                        }
                    }
                }
            });
        }

        private void DrawAfterMoveWindow() {
            GameEngine e = engine;
            Hero hero = e.activeHero;
            var sides = new List<Side>();
            if (hero != null) {
                for (int s = 0; s < 4; s++) {
                    if (e.CanBoard(hero, (Side)s)) sides.Add((Side)s);
                }
            }
            int boardsCount = hero != null ? hero.items.Count(c => c.kind == CardKind.Boards) : 0;
            float height = 215 + sides.Count * 44 + (boardsCount == 0 ? 30 : 0);
            CenterBox(560, height, () => {
                GUILayout.Label("Перед концом хода", titleStyle);
                string who = hero != null ? hero.def.name : "";
                GUILayout.Label(who + " · досок в руках: " + boardsCount, subtitleStyle);
                GUILayout.Space(8);
                if (FocusButton("Завершить ход", menuButtonStyle, () => e.FinishMove(), true, true)) e.FinishMove();
                foreach (Side side in sides) {
                    if (boardsCount == 0) break;
                    string label = "Забить " + GameEngine.OpeningName(hero.cell.openings[(int)side]) + " — " + SideName(side);
                    if (FocusButton(label, buttonStyle, () => e.NailBoard(side))) e.NailBoard(side);
                }
            });
        }

        private static string SideName(Side side) {
            switch (side) {
                case Side.North: return "север";
                case Side.South: return "юг";
                case Side.East: return "восток";
                default: return "запад";
            }
        }

        private static string WeaponNames(IEnumerable<Card> weapons) {
            var groups = weapons.GroupBy(w => w.Title).Select(g => g.Count() > 1 ? g.Key + " ×" + g.Count() : g.Key).ToList();
            return groups.Count == 0 ? "нет" : string.Join(", ", groups);
        }

        private static string SideShort(Side side) {
            switch (side) {
                case Side.North: return "С";
                case Side.South: return "Ю";
                case Side.East: return "В";
                default: return "З";
            }
        }

        private void DrawZombieWindow() {
            CenterBox(570, 355, () => {
                GUILayout.Label("Ходят зомби", titleStyle);
                Rect row = GUILayoutUtility.GetRect(530, 136);
                float x = row.x + 6f;
                Texture2D dialTexture = Art.Ui("dial");
                if (dialTexture != null) GUI.DrawTexture(new Rect(x, row.y, 132, 132), dialTexture);
                Vector2 pivot = new Vector2(x + 66f, row.y + 66f);
                int frame = ((int)Mathf.Round(arrowAngle / 5f) % 72 + 72) % 72;
                Texture2D arrowTexture = Art.Ui("Arrow/arrow_" + frame.ToString("00"));
                if (arrowTexture != null) GUI.DrawTexture(new Rect(pivot.x - 35, pivot.y - 35, 70, 70), arrowTexture);

                string summary = zombieLines.Count > 0 ? string.Join("\n", zombieLines.Take(3)) : "Монстры остались на своих местах.";
                GUI.Box(new Rect(x + 144f, row.y, row.width - 150f, 132f), GUIContent.none, boxStyle);
                GUI.Label(new Rect(x + 154f, row.y + 8f, row.width - 170f, 118f), summary, labelStyle);

                GUILayout.Space(10);
                if (FocusButton(engine.phase == Phase.Battle ? "К бою" : "Продолжить", menuButtonStyle,
                    () => zombieWindow = false, true, true)) zombieWindow = false;
            });
        }

        private void DrawDeathWindow() {
            CenterBox(520, 315, () => {
                GUILayout.Label("Герой погиб!", titleStyle);
                GUILayout.Space(4);
                Rect row = GUILayoutUtility.GetRect(470, 80);
                Texture2D skull = Art.Ui("skull") ?? Art.Texture("skull");
                if (skull != null) GUI.DrawTexture(new Rect(row.x + 4, row.y, 64, 64), skull);
                string text = deathPopupLines.Count > 0 ? string.Join("\n", deathPopupLines) : "Вещи остаются на клетке под охраной монстра.";
                GUI.Label(new Rect(row.x + 80, row.y, row.width - 84, 100), text, labelStyle);
                GUILayout.Label("Нажмите «Продолжить», чтобы увидеть следующий шаг партии.", hintStyle);
                GUILayout.Space(10);
                if (FocusButton("Продолжить", menuButtonStyle, () => deathWindowOpen = false, true, true)) deathWindowOpen = false;
            });
        }

        private void DrawKillWindow() {
            CenterBox(520, 305, () => {
                GUILayout.Label("Монстр убит!", titleStyle);
                GUILayout.Space(4);
                Rect row = GUILayoutUtility.GetRect(470, 90);
                if (killIcon != null) GUI.DrawTexture(new Rect(row.x + 4, row.y, 76, 76), killIcon);
                string text = killPopupLines.Count > 0 ? string.Join("\n", killPopupLines) : "Монстр повержен.";
                GUI.Label(new Rect(row.x + 92, row.y + 8, row.width - 96, 90), "<b>" + text + "</b>", labelStyle);
                GUILayout.Label("Поле свободно — можно продолжать.", hintStyle);
                GUILayout.Space(10);
                if (FocusButton("Продолжить", menuButtonStyle, () => killWindowOpen = false, true, true)) killWindowOpen = false;
            });
        }

        private static Texture2D IconForKillLine(string line) {
            int marker = line.IndexOf(" убивает ");
            string monsterName = marker >= 0 ? line.Substring(marker + " убивает ".Length).Trim() : "";
            foreach (CardKind kind in System.Enum.GetValues(typeof(CardKind))) {
                if (kind.IsMonster() && kind.Title() == monsterName) return Art.Texture(MonsterSprite(kind));
            }
            return Art.Ui("melee");
        }

        private void DrawPickupWindow() {
            Texture2D icon = IconForLine(pickupPopupLines.Count > 0 ? pickupPopupLines[0] : "");
            float height = Mathf.Min(430, 245 + pickupPopupLines.Count * 30);
            CenterBox(520, height, () => {
                GUILayout.Label("Находка!", titleStyle);
                GUILayout.Space(4);
                if (icon != null) {
                    Rect row = GUILayoutUtility.GetRect(470, 64);
                    GUI.DrawTexture(new Rect(row.x + 4, row.y, 60, 60), icon);
                    string first = pickupPopupLines.Count > 0 ? pickupPopupLines[0] : "";
                    GUI.Label(new Rect(row.x + 76, row.y + 8, row.width - 80, 56), "<b>" + first + "</b>", labelStyle);
                    foreach (string extra in pickupPopupLines.Skip(1)) {
                        GUILayout.Label(extra, labelStyle);
                    }
                } else {
                    foreach (string line in pickupPopupLines) GUILayout.Label(line, labelStyle);
                }
                GUILayout.Space(10);
                if (FocusButton("Взять и продолжить", menuButtonStyle, () => pickupWindowOpen = false, true, true)) pickupWindowOpen = false;
            });
        }

        private static string ItemIcon(CardKind kind) {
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

        private static Texture2D IconForLine(string line) {
            if (line.Contains("карточку персонажа")) return Art.Texture("card");
            int colon = line.IndexOf(": ");
            if (colon < 0) return Art.Texture("card");
            string itemTitle = line.Substring(colon + 2).Split(',')[0].Trim();
            foreach (CardKind kind in System.Enum.GetValues(typeof(CardKind))) {
                if (kind.Title() == itemTitle) return Art.Texture(ItemIcon(kind));
            }
            return Art.Texture("card");
        }

        private void DrawGameOver() {
            CenterBox(680, 360, () => {
                GUILayout.Label("Игра окончена", titleStyle);
                GUILayout.Label(engine.gameOverText, labelStyle);
                GUILayout.Space(14);
                if (FocusButton("Новая партия", menuButtonStyle, StartGame, true, true)) StartGame();
                if (FocusButton("В главное меню", menuButtonStyle, () => { screen = GameScreen.Menu; engine = null; })) { screen = GameScreen.Menu; engine = null; }
            });
        }

        private void DrawMenu() {
            CenterBox(640, 680, () => {
                GUILayout.Label("ЗОМБИ В ДОМЕ", titleStyle);
                GUILayout.Label("Настольная игра для 2–5 игроков за одним экраном", subtitleStyle);
                GUILayout.Space(16);
                GUILayout.Label("<b>Цель</b>", labelStyle);
                GUILayout.Label("Найти ключ и канистру и уехать на пикапе. Карточки лежат в доме и снаружи, зомби преследуют героев.", labelStyle);
                GUILayout.Space(14);
                GUILayout.Label("<b>Игроков:</b>", labelStyle);
                GUILayout.BeginHorizontal();
                for (int n = 2; n <= HeroDef.All.Length; n++) {
                    int count = n;
                    if (FocusToggle(playerCount == count, count.ToString(), toggleStyle, v => playerCount = count)) playerCount = count;
                }
                GUILayout.EndHorizontal();
                GUILayout.Space(10);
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
            }, false);
        }

        private void DrawPause() {
            CenterBox(380, 380, () => {
                GUILayout.Label("Пауза", titleStyle);
                GUILayout.Space(8);
                if (FocusButton("Продолжить", menuButtonStyle, () => paused = false, true, true)) paused = false;
                if (FocusButton("Как играть", menuButtonStyle, () => showHelp = true)) showHelp = true;
                if (FocusButton("Новая партия", menuButtonStyle, StartGame)) StartGame();
                if (FocusButton("В главное меню", menuButtonStyle, () => { screen = GameScreen.Menu; })) screen = GameScreen.Menu;
                if (FocusButton("Выход", menuButtonStyle, Quit)) Quit();
            });
        }

        private void DrawHelp() {
            CenterBox(680, 600, () => {
                GUILayout.Label("Как играть", titleStyle);
                GUILayout.Label(
                    "<b>Ход.</b> В окне вертушки нажмите «Крутить вертушку» (OK). Выпавшее число — шаги: доступные клетки слегка подсвечены синим, а путь и выбранная клетка — ярко-синим. Чтобы остаться на месте, кликните на клетку, где стоит ваш герой.\n" +
                    "<b>Герои.</b> Если у вас несколько героев — сначала выберите одного кнопкой или зелёной клеткой.\n" +
                    "<b>Карточки.</b> Встав на закрытую карточку, открываешь её: оружие, аптечка, доски или монстр. Ключ и канистра нужны для победы на машине.\n" +
                    "<b>Аптечка.</b> Если укус обнуляет жизни — аптечка применяется сама и спасает героя.\n" +
                    "<b>Зомби.</b> После героев каждый раунд ходят все монстры на поле и преследуют ближайших героев. Их шаг виден в окне «Ходят зомби» и в журнале справа. Доски замедляют монстров (3 шага на заколоченный проход).\n" +
                    "<b>Пульт.</b> Стрелки — выбор клетки/кнопки, OK/Enter — действие, Пробел — крутить вертушку, Esc/Back — пауза или закрыть окно зомби.", labelStyle);
                GUILayout.Space(8);
                if (FocusButton("Назад", menuButtonStyle, () => showHelp = false, true, true)) showHelp = false;
            });
        }
    }
}
