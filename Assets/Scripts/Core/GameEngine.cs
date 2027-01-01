using System;
using System.Collections.Generic;
using System.Linq;

namespace Zombies {

    public enum Sector {
        Escape,
        Bite,
        Melee,
        Ranged
    }

    public enum Phase {
        Roll,
        ChooseHero,
        Move,
        Battle,
        BattleEscape,
        ZombieChoose,
        ZombieMove,
        GameOver,
        AfterMove
    }

    public class Player {
        public readonly int index;
        public readonly List<Hero> heroes = new List<Hero>();

        public Player(int index) {
            this.index = index;
        }

        public string name {
            get { return "Игрок " + (index + 1); }
        }

        public bool IsAlive {
            get { return heroes.Any(h => h.alive); }
        }
    }

    public class Hero {
        public readonly HeroDef def;
        public readonly Player owner;
        public int lives;
        public bool alive = true;
        public Cell cell;
        public readonly List<Card> items = new List<Card>();

        public Hero(HeroDef def, Player owner) {
            this.def = def;
            this.owner = owner;
            this.lives = def.lives;
        }

        public bool Has(CardKind kind) {
            return items.Any(c => c.kind == kind);
        }

        public void Remove(CardKind kind) {
            items.Remove(items.First(c => c.kind == kind));
        }
    }

    public class Monster {
        public readonly CardKind kind;
        public readonly int stepBonus;
        public Cell cell;
        public bool alive = true;
        public bool movedThisRound;

        public Monster(CardKind kind) {
            this.kind = kind;
            stepBonus = kind == CardKind.Zombie ? -1 : kind == CardKind.Dog ? 1 : 0;
        }

        public string name {
            get { return kind.Title(); }
        }
    }

    public class Battle {
        public readonly Hero hero;
        public readonly Monster monster;

        public Battle(Hero hero, Monster monster) {
            this.hero = hero;
            this.monster = monster;
        }
    }

    /// <summary>
    /// Состояние партии и правила. Не знает про Unity — визуальная часть
    /// (Game) только вызывает методы и читает поля.
    /// </summary>
    public class GameEngine {
        public readonly Board board;
        public readonly Random rng;
        public readonly List<Player> players = new List<Player>();
        public readonly List<Monster> monsters = new List<Monster>();
        public readonly List<string> log = new List<string>();
        public readonly DifficultyDef level;

        public Phase phase;
        public Player current;
        public Hero activeHero;
        public Monster activeMonster;
        public Battle battle;
        public int lastRoll;
        public Sector lastSector;
        public int round;
        public string gameOverText;

        private bool isMonsterTurn;

        public GameEngine(int playerCount, int seed) : this(playerCount, seed, Difficulty.Normal, new Board()) {
        }

        public GameEngine(int playerCount, int seed, Board board) : this(playerCount, seed, Difficulty.Normal, board) {
        }

        public GameEngine(int playerCount, int seed, Difficulty difficulty) : this(playerCount, seed, difficulty, new Board()) {
        }

        public GameEngine(int playerCount, int seed, Difficulty difficulty, Board board) {
            this.board = board;
            level = DifficultyDef.Get(difficulty);
            rng = new Random(seed);
            phase = Phase.Roll;
            round = 1;

            // Каждый игрок берёт не глядя карту персонажа.
            var defs = HeroDef.All.ToList();
            Deck.Shuffle(defs, rng);
            for (int i = 0; i < playerCount; i++) {
                var player = new Player(i);
                Hero hero = new Hero(defs[i], player);
                hero.lives += level.livesBonus;
                if (hero.def.startingWeapon.HasValue) hero.items.Add(new Card(hero.def.startingWeapon.Value));
                hero.cell = board.startCell;
                hero.cell.heroes.Add(hero);
                player.heroes.Add(hero);
                players.Add(player);
            }

            // Карточки раскладываются рубашкой вверх на случайные клетки дома и улицы (кроме старта и машины).
            var cards = Deck.Build(playerCount, difficulty);
            Deck.Shuffle(cards, rng);
            var cells = board.cells.Where(c => !c.isStart && !c.isCar).ToList();
            Deck.Shuffle(cells, rng);
            for (int i = 0; i < cards.Count; i++) {
                cells[i].card = cards[i];
            }

            current = players[0];
            BeginHeroTurn();
            Log(string.Format("Партия на {0} игроков. {1} начинает.", playerCount, current.name));
        }

        public bool IsHeroTurn {
            get { return phase == Phase.Roll || phase == Phase.Move; }
        }

        public int Steps(Hero hero) {
            return lastRoll + hero.def.speedBonus;
        }

        public void Log(string message) {
            log.Add(message);
            if (log.Count > 200) log.RemoveRange(0, 100);
        }

        // ---------- Ход выжившего ----------

        private void BeginHeroTurn() {
            battle = null;
            activeMonster = null;
            isMonsterTurn = false;
            List<Hero> living = current.heroes.Where(h => h.alive).ToList();
            activeHero = null;
            if (living.Count == 1) {
                activeHero = living[0];
                phase = Phase.Roll;
            } else {
                phase = Phase.ChooseHero;
            }
        }

        public void ChooseHero(Hero hero) {
            if (phase != Phase.ChooseHero || !hero.alive || hero.owner != current) return;
            activeHero = hero;
            phase = Phase.Roll;
            Log(current.name + " ходит за " + hero.def.name);
        }

        /// <summary>Сектор вертушки в бою — с весами, зависящими от сложности.</summary>
        public Sector RollSector() {
            int total = 0;
            foreach (int weight in level.sectorWeight) total += weight;
            int roll = rng.Next(total);
            for (int sector = 0; sector < 4; sector++) {
                roll -= level.sectorWeight[sector];
                if (roll < 0) return (Sector)sector;
            }
            return Sector.Escape;
        }

        /// <summary>Крутит вертушку в начале хода: выпавшее число — количество шагов.</summary>
        public void Spin() {
            if (phase != Phase.Roll || activeHero == null) return;
            lastRoll = Roll();
            lastSector = (Sector)rng.Next(4);
            phase = Phase.Move;
            Log(string.Format("{0} ({1}): выпало {2}", activeHero.def.name, current.name, Steps(activeHero)));
        }

        private int Roll() {
            return 1 + rng.Next(4);
        }

        private static bool IsFree(Cell cell) {
            return !cell.HasClosedCard && cell.monster == null && cell.heroes.Count == 0;
        }

        /// <summary>Клетки, куда герой может пройти. Сквозь закрытые карточки, монстров и других героов нельзя.</summary>
        public Dictionary<Cell, Cell[]> Reachable(Hero hero) {
            return board.Reachable(hero.cell, Steps(hero), board.CanPass, IsFree,
                cell => cell.HasClosedCard || cell.monster != null);
        }

        public void Stay() {
            if (phase != Phase.Move) return;
            Log(activeHero.def.name + " остаётся на месте");
            EndTurn();
        }

        public void MoveHeroTo(Cell target) {
            if (phase != Phase.Move || !Reachable(activeHero).ContainsKey(target)) return;
            activeHero.cell.heroes.Remove(activeHero);
            target.heroes.Add(activeHero);
            activeHero.cell = target;
            ResolveArrival(activeHero);
        }

        private void ResolveArrival(Hero hero) {
            Cell cell = hero.cell;
            if (cell.HasClosedCard) {
                Reveal(hero, cell);
            } else if (cell.monster != null) {
                StartBattle(hero, cell.monster);
            } else {
                Pickup(hero);
                EndSafeStepOrOfferBoards(hero);
            }
        }

        private void EndSafeStepOrOfferBoards(Hero hero) {
            if (!isMonsterTurn && HasBoardActions(hero)) {
                battle = null;
                activeHero = hero;
                phase = Phase.AfterMove;
                Log(hero.def.name + " может заколотить проход перед концом хода.");
            } else {
                EndTurn();
            }
        }

        private bool HasBoardActions(Hero hero) {
            return hero != null && hero.Has(CardKind.Boards) &&
                Enumerable.Range(0, 4).Any(i => CanBoard(hero, (Side)i));
        }

        /// <summary>Завершить фазу после хода (когда заколачивать проходы больше не нужно).</summary>
        public void FinishMove() {
            if (phase != Phase.AfterMove) return;
            EndTurn();
        }

        private void Reveal(Hero hero, Cell cell) {
            Card card = cell.card;
            cell.card = null;
            if (card.kind.IsMonster()) {
                var monster = new Monster(card.kind);
                monster.cell = cell;
                cell.monster = monster;
                monsters.Add(monster);
                Log(string.Format("{0} открывает карточку: {1}!", hero.def.name, monster.name));
                StartBattle(hero, monster);
            } else if (card.kind == CardKind.HeroCard) {
                Hero spare = new Hero(card.hero, hero.owner);
                if (spare.def.startingWeapon.HasValue) spare.items.Add(new Card(spare.def.startingWeapon.Value));
                spare.cell = cell;
                cell.heroes.Add(spare);
                hero.owner.heroes.Add(spare);
                Log(string.Format("{0} находит карточку персонажа ({1} появляется здесь же): теперь {2} играет и за {1}",
                    hero.def.name, spare.def.name, hero.owner.name));
                EndSafeStepOrOfferBoards(hero);
            } else {
                cell.loot.Add(card);
                Log(hero.def.name + " находит: " + card.Title);
                Pickup(hero, false);
                EndSafeStepOrOfferBoards(hero);
            }
        }

        private void Pickup(Hero hero, bool logPickup = true) {
            if (hero.cell.loot.Count == 0) return;
            if (logPickup) Log(hero.def.name + " подбирает: " + string.Join(", ", hero.cell.loot.Select(c => c.Title)));
            foreach (Card card in hero.cell.loot) {
                hero.items.Add(card);
            }
            hero.cell.loot.Clear();
        }

        // ---------- Бой ----------

        private void StartBattle(Hero hero, Monster monster) {
            battle = new Battle(hero, monster);
            activeHero = hero;
            phase = Phase.Battle;
            Log(string.Format("{0} сражается с {1}", hero.def.name, monster.name));
        }

        private void KillMonster() {
            Monster monster = battle.monster;
            monster.alive = false;
            monster.cell.monster = null;
            monsters.Remove(monster);
            battle = null;
            Pickup(activeHero);
            Log(activeHero.def.name + " убивает " + monster.name);
            EndTurn();
        }

        /// <summary>Крутит вертушку в бою: выпавший сектор решает, что происходит.</summary>
        public void BattleSpin() {
            if (phase != Phase.Battle || battle == null) return;
            Hero hero = battle.hero;
            lastRoll = Roll();
            lastSector = RollSector();
            switch (lastSector) {
                case Sector.Escape:
                    if (EscapeReachable().Count == 0) {
                        Log(hero.def.name + ": побег, но бежать некуда — крутите ещё раз.");
                        break;
                    }
                    Log(hero.def.name + ": побег! Нужно отойти.");
                    phase = Phase.BattleEscape;
                    break;
                case Sector.Bite:
                    hero.lives--;
                    Log(string.Format("{0}: укус! Осталось жизней: {1}", hero.def.name, Math.Max(0, hero.lives)));
                    while (hero.lives <= 0 && hero.Has(CardKind.Medkit)) {
                        hero.Remove(CardKind.Medkit);
                        hero.lives += hero.def.medkitBonus;
                        Log(string.Format("{0} автоматически применяет аптечку: жизней теперь {1}", hero.def.name, hero.lives));
                    }
                    if (hero.lives <= 0) {
                        HeroDies(hero);
                    }
                    break;
                case Sector.Melee:
                    UseWeapon(hero, true);
                    break;
                case Sector.Ranged:
                    UseWeapon(hero, false);
                    break;
            }
        }

        private void UseWeapon(Hero hero, bool melee) {
            Card weapon = hero.items.FirstOrDefault(c => melee ? c.kind.IsMelee() : c.kind.IsRanged());
            if (weapon == null) {
                Log(string.Format("{0}: {1}, но {2} оружия нет — крутите ещё раз.", hero.def.name,
                    melee ? "скрещенные клинки" : "прицел", melee ? "холодного" : "огнестрельного"));
                return;
            }
            hero.items.Remove(weapon);
            Log(hero.def.name + " применяет " + weapon.kind.Title());
            KillMonster();
        }

        /// <summary>Граната убивает любого монстра, кроме Болотного ужаса. Действует без вертушки.</summary>
        public void UseGrenade() {
            if (phase != Phase.Battle || battle == null || battle.monster.kind == CardKind.Boss) return;
            Hero hero = battle.hero;
            if (!hero.Has(CardKind.Grenade)) return;
            hero.Remove(CardKind.Grenade);
            Log(hero.def.name + " бросает гранату!");
            KillMonster();
        }

        /// <summary>Болотный ужас убивается только гранатомётом.</summary>
        public void UseRocketLauncher() {
            if (phase != Phase.Battle || battle == null || battle.monster.kind != CardKind.Boss) return;
            Hero hero = battle.hero;
            if (!hero.Has(CardKind.RocketLauncher)) return;
            hero.Remove(CardKind.RocketLauncher);
            Log(hero.def.name + " применяет гранатомёт!");
            KillMonster();
        }

        private void HeroDies(Hero hero) {
            hero.alive = false;
            hero.cell.heroes.Remove(hero);
            hero.cell.loot.AddRange(hero.items);
            hero.items.Clear();
            Log(string.Format("{0} погибает. Вещи остаются на клетке под охраной монстра.", hero.def.name));
            battle = null;
            if (!players.Any(p => p.IsAlive)) {
                GameOver("Все герои погибли. Монстры победили!");
                return;
            }
            EndTurn();
        }

        /// <summary>Куда можно убежать: монстр остаётся на месте, отойти нужно на выпавшее число клеток.</summary>
        public Dictionary<Cell, Cell[]> EscapeReachable() {
            Hero hero = battle.hero;
            return board.Reachable(hero.cell, Steps(hero), board.CanPass, IsFree, cell => cell.HasClosedCard);
        }

        public void EscapeTo(Cell target) {
            if (phase != Phase.BattleEscape || !EscapeReachable().ContainsKey(target)) return;
            Hero hero = battle.hero;
            battle = null;
            hero.cell.heroes.Remove(hero);
            target.heroes.Add(hero);
            hero.cell = target;
            Log(string.Format("{0} убегает на ({1},{2})", hero.def.name, target.x, target.y));
            ResolveArrival(hero);
        }

        // ---------- Действия без траты хода (в свой ход) ----------

        public void UseMedkit(Hero hero) {
            if (!IsHeroTurn || hero != activeHero || !hero.Has(CardKind.Medkit)) return;
            hero.Remove(CardKind.Medkit);
            hero.lives += hero.def.medkitBonus;
            Log(string.Format("{0} использует аптечку: жизней теперь {1}", hero.def.name, hero.lives));
        }

        /// <summary>Забить досками дверь или окно рядом с героем.</summary>
        public void NailBoard(Side side) {
            Hero hero = activeHero;
            if (hero == null || (phase != Phase.AfterMove && !IsHeroTurn) || !CanBoard(hero, side) || !hero.Has(CardKind.Boards)) return;
            hero.Remove(CardKind.Boards);
            board.SetBoarded(hero.cell, side, true);
            Log(string.Format("{0} заколачивает {1}", hero.def.name, OpeningName(hero.cell.openings[(int)side])));
            if (phase == Phase.AfterMove && !HasBoardActions(hero)) EndTurn();
        }

        /// <summary>Отодрать доски, чтобы снова пройти.</summary>
        public void PryBoard(Side side) {
            Hero hero = activeHero;
            if (!IsHeroTurn || !hero.cell.boarded[(int)side]) return;
            board.SetBoarded(hero.cell, side, false);
            hero.items.Add(new Card(CardKind.Boards));
            Log(string.Format("{0} отдирает доски и забирает их", hero.def.name));
        }

        public bool CanBoard(Hero hero, Side side) {
            if (hero == null) return false;
            Opening opening = hero.cell.openings[(int)side];
            return (opening == Opening.Door || opening == Opening.Window) && !hero.cell.boarded[(int)side];
        }

        public static string OpeningName(Opening opening) {
            return opening == Opening.Door ? "дверь" : "окно";
        }

        /// <summary>Передать вещь герою на соседней клетке (не через стену).</summary>
        public void Give(Hero from, Hero to, Card card) {
            if (!IsHeroTurn || (from != activeHero && to != activeHero)) return;
            if (!board.AreAdjacent(from.cell, to.cell)) return;
            if (!board.CanPass(from.cell, Board.SideBetween(from.cell, to.cell))) return;
            if (!from.items.Remove(card)) return;
            to.items.Add(card);
            Log(string.Format("{0} передаёт {1} герою {2}", from.def.name, card.Title, to.def.name));
        }

        public bool CanDriveAway(Hero hero) {
            return IsHeroTurn && hero == activeHero && hero.cell.isCar && PooledOnCell(hero.cell).Any(c => c.kind == CardKind.Key) &&
                PooledOnCell(hero.cell).Any(c => c.kind == CardKind.Canister);
        }

        private List<Card> PooledOnCell(Cell cell) {
            var cards = new List<Card>();
            foreach (Hero hero in players.SelectMany(p => p.heroes)) {
                if (hero.alive && hero.cell == cell) cards.AddRange(hero.items);
            }
            return cards;
        }

        /// <summary>Уехать. alone = true — бросить остальных.</summary>
        public void DriveAway(bool alone) {
            if (!CanDriveAway(activeHero)) return;
            var escaped = new List<Hero>();
            foreach (Hero hero in players.SelectMany(p => p.heroes)) {
                if (hero.alive && hero.cell == activeHero.cell && (!alone || hero == activeHero)) escaped.Add(hero);
            }
            string names = string.Join(", ", escaped.Select(h => h.def.name));
            string winners = string.Join(", ", escaped.Select(h => h.owner.name).Distinct());
            GameOver(alone
                ? escaped[0].def.name + " уезжает один, бросив друзей. Победил " + winners + "!"
                : "Уехали: " + names + ". Победили: " + winners + "!");
        }

        // ---------- Ход монстров ----------

        private void EndTurn() {
            if (phase == Phase.GameOver) return;
            battle = null;
            activeHero = null;
            int next = -1;
            for (int i = current.index + 1; i < players.Count; i++) {
                if (players[i].IsAlive) {
                    next = i;
                    break;
                }
            }
            if (isMonsterTurn) {
                NextZombie();
            } else if (next < 0) {
                BeginZombiePhase();
            } else {
                current = players[next];
                BeginHeroTurn();
            }
        }

        private void BeginZombiePhase() {
            foreach (Monster monster in monsters) monster.movedThisRound = false;
            isMonsterTurn = true;
            Log("Ходят монстры.");
            NextZombie();
        }

        private void NextZombie() {
            activeMonster = null;
            if (AvailableMonsters().Count == 0) {
                round++;
                current = players.First(p => p.IsAlive);
                BeginHeroTurn();
                Log("--- Раунд " + round + " ---");
                return;
            }
            phase = Phase.ZombieChoose;
            AutoZombieTurn();
        }

        /// <summary>Автоматический ход одного монстра: крутит и преследует ближайшего героя по кратчайшему пути.</summary>
        private void AutoZombieTurn() {
            List<Monster> available = AvailableMonsters();
            if (available.Count == 0) {
                NextZombie();
                return;
            }
            Monster monster = available[rng.Next(available.Count)];
            SelectMonster(monster);
            int steps = Math.Max(0, Steps(monster));
            Dictionary<Cell, Cell[]> paths = MonsterReachable(monster);
            if (steps == 0 || paths.Count == 0) {
                NextZombie();
                return;
            }

            // Ищем ближайшего по времени героя (заколоченные проходы дороже) и идём вдоль пути к нему.
            Dictionary<Cell, int> costs;
            Dictionary<Cell, Cell[]> fullPaths = MonsterPaths(monster, Board.Size * Board.Size * BoardedStepCost, out costs);
            var heroCells = players.SelectMany(p => p.heroes)
                .Where(h => h.alive && fullPaths.ContainsKey(h.cell))
                .Select(h => h.cell).Distinct().ToList();
            Cell target;
            if (heroCells.Count > 0) {
                int best = heroCells.Min(c => costs[c]);
                var nearest = heroCells.Where(c => costs[c] == best).ToList();
                Cell heroCell = nearest[rng.Next(nearest.Count)];
                Cell[] route = fullPaths[heroCell];
                target = route.Last(c => costs[c] <= steps);
            } else {
                var cells = paths.Keys.ToList();
                target = cells[rng.Next(cells.Count)];
            }
            MoveMonsterTo(target);
        }

        public List<Monster> AvailableMonsters() {
            return monsters.Where(m => m.alive && !m.movedThisRound).ToList();
        }

        private void SelectMonster(Monster monster) {
            if (phase != Phase.ZombieChoose || !AvailableMonsters().Contains(monster)) return;
            activeMonster = monster;
            lastRoll = Roll();
            int steps = Math.Max(0, Steps(monster));
            phase = Phase.ZombieMove;
            monster.movedThisRound = true;
            Log(string.Format("{0}, выпало {1} шагов", monster.name, steps));
        }

        private int Steps(Monster monster) {
            return lastRoll + monster.stepBonus;
        }

        /// <summary>Стоимость заколоченного прохода для монстра: 1 шаг плюс 2 на вырывание досок.</summary>
        private const int BoardedStepCost = 3;

        /// <summary>Монстры не открывают карточки и не встают друг на друга; герой на клетке — цель. Доски стоят 3 шага.</summary>
        public Dictionary<Cell, Cell[]> MonsterReachable(Monster monster) {
            Dictionary<Cell, int> costs;
            return MonsterPaths(monster, Math.Max(0, Steps(monster)), out costs);
        }

        /// <summary>Поиск кратчайших по стоимости путей (Дейкстра): открытый проход — 1 шаг, заколоченный — 3.</summary>
        private Dictionary<Cell, Cell[]> MonsterPaths(Monster monster, int maxCost, out Dictionary<Cell, int> costs) {
            costs = new Dictionary<Cell, int>();
            var previous = new Dictionary<Cell, Cell>();
            var open = new List<Cell> { monster.cell };
            costs[monster.cell] = 0;

            while (open.Count > 0) {
                Cell current = open[0];
                foreach (Cell candidate in open) {
                    if (costs[candidate] < costs[current]) current = candidate;
                }
                open.Remove(current);
                for (int s = 0; s < 4; s++) {
                    Side side = (Side)s;
                    if (current.openings[s] == Opening.Wall) continue;
                    Cell next = board.Neighbour(current, side);
                    if (next == null || next.HasClosedCard || next.monster != null) continue;
                    int total = costs[current] + (current.boarded[s] ? BoardedStepCost : 1);
                    if (total > maxCost) continue;
                    if (!costs.ContainsKey(next) || total < costs[next]) {
                        costs[next] = total;
                        previous[next] = current;
                        if (!open.Contains(next)) open.Add(next);
                    }
                }
            }

            var paths = new Dictionary<Cell, Cell[]>();
            foreach (Cell cell in costs.Keys) {
                if (cell == monster.cell) continue;
                var path = new List<Cell>();
                for (Cell c = cell; c != null; c = previous.ContainsKey(c) ? previous[c] : null) path.Add(c);
                path.Reverse();
                paths[cell] = path.ToArray();
            }
            return paths;
        }

        private void MoveMonsterTo(Cell target) {
            if (phase != Phase.ZombieMove || activeMonster == null) return;
            Dictionary<Cell, Cell[]> paths = MonsterReachable(activeMonster);
            if (!paths.ContainsKey(target)) return;
            Cell previous = activeMonster.cell;
            foreach (Cell step in paths[target]) {
                if (previous != step) BreakBoards(previous, step);
                previous = step;
            }
            activeMonster.cell.monster = null;
            target.monster = activeMonster;
            activeMonster.cell = target;
            Hero victim = target.heroes.FirstOrDefault();
            if (victim != null) {
                StartBattle(victim, activeMonster);
            } else {
                NextZombie();
            }
        }

        private void BreakBoards(Cell from, Cell to) {
            Side side = Board.SideBetween(from, to);
            if (from.boarded[(int)side]) {
                board.SetBoarded(from, side, false);
                Log(activeMonster.name + " вырывает доски");
            }
        }


        private void GameOver(string text) {
            phase = Phase.GameOver;
            gameOverText = text;
            Log(text);
        }
    }
}
