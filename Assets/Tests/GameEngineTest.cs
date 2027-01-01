using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Zombies;

namespace Tests {
    public class GameEngineTest {

        /// <summary>Клетка (3,1) — тупик: герой может зайти туда только со старта и не может убежать.</summary>
        private static Board PocketBoard() {
            var rows = Board.Layout.ToList();
            char[] row = rows[21].ToCharArray();
            row[8] = '#';
            rows[21] = new string(row);
            return new Board(rows.ToArray());
        }

        private GameEngine engine;

        [SetUp]
        public void SetUp() {
            engine = new GameEngine(2, 42);
        }

        private void ClearCards() {
            foreach (Cell cell in engine.board.cells) cell.card = null;
        }

        private Hero Hero0 {
            get { return engine.players[0].heroes[0]; }
        }

        private Hero Hero1 {
            get { return engine.players[1].heroes[0]; }
        }

        /// <summary>Герой игрока 0 открывает карточку с зомби на соседней клетке (3,1).</summary>
        private void WalkIntoZombie() {
            ClearCards();
            engine.board[3, 1].card = new Card(CardKind.Zombie);
            engine.Spin();
            engine.lastRoll = 1;
            engine.MoveHeroTo(engine.board[3, 1]);
            Assert.AreEqual(Phase.Battle, engine.phase);
        }

        [Test]
        public void CanNailBoardAfterSafeMoveBeforeTurnEnds() {
            ClearCards();
            Side side = Side.North;
            Cell from = null, to = null;
            foreach (Cell c in engine.board.cells) {
                for (int s = 0; s < 4; s++) {
                    Cell n = engine.board.Neighbour(c, (Side)s);
                    if (n == null || c.openings[s] != Opening.Door) continue;
                    if (c.heroes.Count > 0 || n.heroes.Count > 0 || n.monster != null) continue;
                    c.card = null;
                    n.card = null;
                    c.loot.Clear();
                    n.loot.Clear();
                    if (engine.board.CanPass(c, (Side)s)) {
                        from = c;
                        to = n;
                        side = (Side)s;
                        break;
                    }
                }
                if (from != null) break;
            }
            Assert.IsNotNull(from, "не нашли свободную дверь");
            Hero hero = Hero0;
            hero.cell.heroes.Remove(hero);
            hero.cell = from;
            from.heroes.Add(hero);
            hero.items.Add(new Card(CardKind.Boards));
            hero.items.Add(new Card(CardKind.Boards));

            engine.Spin();
            engine.lastRoll = 1;
            Assert.IsTrue(engine.Reachable(hero).ContainsKey(to), "дверь должна быть достижима за 1 шаг");
            engine.MoveHeroTo(to);

            Assert.AreEqual(Phase.AfterMove, engine.phase, "после хода должна быть возможность заколотить дверь за собой");
            Assert.AreEqual(engine.players[0], engine.current, "ход ещё не передан другому игроку");
            Assert.IsTrue(engine.board.CanPass(to, side.Opposite()), "до забивания проход свободен");
            engine.NailBoard(side.Opposite());
            Assert.IsFalse(engine.board.CanPass(to, side.Opposite()), "после забивания дверь закрыта");
            if (engine.phase == Phase.AfterMove) engine.FinishMove();
            Assert.AreNotEqual(Phase.AfterMove, engine.phase);
        }

        [Test]
        public void BoardsPickedUpFromCardAlsoOfferNailingBeforeTurnEnds() {
            ClearCards();
            Cell from = null, to = null;
            foreach (Cell c in engine.board.cells) {
                if (c.monster != null || c.heroes.Count > 0) continue;
                bool hasBoardableOpening = Enumerable.Range(0, 4).Any(s =>
                    (c.openings[s] == Opening.Door || c.openings[s] == Opening.Window) && !c.boarded[s]);
                if (!hasBoardableOpening) continue;
                foreach (Side fs in System.Enum.GetValues(typeof(Side))) {
                    Cell n = engine.board.Neighbour(c, fs);
                    if (n == null || n.monster != null || n.heroes.Count > 0) continue;
                    if (engine.board.CanPass(n, Board.SideBetween(n, c))) {
                        from = n;
                        to = c;
                        break;
                    }
                }
                if (from != null) break;
            }
            Assert.IsNotNull(from, "не нашли клетку с дверью рядом со свободной соседкой");
            Hero hero = Hero0;
            hero.cell.heroes.Remove(hero);
            hero.cell = from;
            from.heroes.Add(hero);
            to.card = new Card(CardKind.Boards);
            to.loot.Clear();
            hero.items.Clear();

            engine.Spin();
            engine.lastRoll = 1;
            Assert.IsTrue(engine.Reachable(hero).ContainsKey(to), "клетка с картой досок должна быть достижима");
            engine.MoveHeroTo(to);

            Assert.IsTrue(hero.Has(CardKind.Boards), "доски подняты с карточки");
            Assert.AreEqual(Phase.AfterMove, engine.phase, "после подбора досок должна быть возможность ими воспользоваться до конца хода");
        }

        [Test]
        public void FoundHeroAppearsOnCardCellInsteadOfStart() {
            ClearCards();
            Cell to = engine.board.cells.First(c => c.monster == null && c.heroes.Count == 0 &&
                engine.board.Neighbour(c, Side.South) != null);
            Hero hero = Hero0;
            hero.cell.heroes.Remove(hero);
            Cell from = null;
            foreach (Side s in System.Enum.GetValues(typeof(Side))) {
                Cell n = engine.board.Neighbour(to, s);
                if (n != null && n.monster == null && n.heroes.Count == 0 && engine.board.CanPass(n, s.Opposite())) {
                    from = n;
                    break;
                }
            }
            Assert.IsNotNull(from);
            hero.cell = from;
            from.heroes.Add(hero);
            to.card = new Card(HeroDef.All[4]);

            int before = hero.owner.heroes.Count;
            engine.Spin();
            engine.lastRoll = 1;
            Assert.IsTrue(engine.Reachable(hero).ContainsKey(to));
            engine.MoveHeroTo(to);

            Assert.AreEqual(before + 1, hero.owner.heroes.Count, "у владельца должен появиться ещё один герой");
            Hero added = hero.owner.heroes[hero.owner.heroes.Count - 1];
            Assert.AreEqual(to, added.cell, "новый герой должен появиться на клетке, где найдена его карточка");
            Assert.IsTrue(to.heroes.Contains(added));
        }

        [Test]
        public void MedkitUsedAutomaticallyWhenLivesRunOut() {
            GameEngine found = null;
            Hero survivor = null;
            for (int seed = 1; seed < 500 && found == null; seed++) {
                var candidate = new GameEngine(2, seed);
                foreach (Cell c in candidate.board.cells) c.card = null;
                candidate.board[3, 1].card = new Card(CardKind.Zombie);
                candidate.Spin();
                candidate.lastRoll = 1;
                candidate.MoveHeroTo(candidate.board[3, 1]);
                Hero hero = candidate.players[0].heroes[0];
                hero.items.Clear();
                hero.items.Add(new Card(CardKind.Medkit));
                hero.lives = 1;
                candidate.BattleSpin();
                if (candidate.lastSector == Sector.Bite) {
                    found = candidate;
                    survivor = hero;
                }
            }
            Assert.IsNotNull(found, "не нашли seed для укуса");
            Assert.IsTrue(survivor.alive, "аптечка должна спасти героя при смертельном укусе");
            Assert.Greater(survivor.lives, 0);
            Assert.IsFalse(survivor.Has(CardKind.Medkit), "аптечка должна быть потрачена");
        }

        [Test]
        public void MonstersMoveAndChaseHeroesWithoutDeadPlayers() {
            ClearCards();
            Cell start = engine.board.startCell;
            Cell spawn = engine.board.cells.First(c =>
                c != start && !c.isOutdoor && c.openings.All(o => o != Opening.Wall) && c.monster == null);
            var monster = new Monster(CardKind.Zombie);
            monster.cell = spawn;
            spawn.monster = monster;
            engine.monsters.Add(monster);

            bool battleStarted = false;
            int guard = 0;
            while (guard++ < 50 && !battleStarted) {
                Assert.IsTrue(engine.players.All(p => p.IsAlive), "никто из игроков ещё не выбывал");
                if (engine.phase == Phase.Roll) {
                    engine.Spin();
                    engine.Stay();
                } else if (engine.phase == Phase.Battle) {
                    battleStarted = true;
                } else if (engine.phase == Phase.BattleEscape) {
                    engine.EscapeTo(engine.EscapeReachable().Keys.First());
                }
            }
            Assert.IsTrue(battleStarted, "монстр должен преследовать и атаковать героя ещё до выбытия игроков");
        }

        [Test]
        public void BoardedOpeningCostsMonsterExtraSteps() {
            ClearCards();
            Side doorSide = Side.North;
            Cell from = engine.board.cells.First(c => {
                for (int s = 0; s < 4; s++) {
                    Cell n = engine.board.Neighbour(c, (Side)s);
                    if ((c.openings[s] == Opening.Door || c.openings[s] == Opening.Window) &&
                        n != null && !n.HasClosedCard && n.monster == null) {
                        doorSide = (Side)s;
                        return true;
                    }
                }
                return false;
            });
            Cell to = engine.board.Neighbour(from, doorSide);
            foreach (Side s in System.Enum.GetValues(typeof(Side))) {
                Cell n = engine.board.Neighbour(from, s);
                if (n != null) { n.card = null; n.monster = null; }
            }
            var monster = new Monster(CardKind.Zombie);
            monster.cell = from;
            from.monster = monster;
            engine.board.SetBoarded(from, doorSide, true);

            engine.lastRoll = 3; // зомби: 3 − 1 = 2 шага — сквозь доски не пройти
            Assert.IsFalse(engine.MonsterReachable(monster).ContainsKey(to));

            engine.lastRoll = 4; // зомби: 4 − 1 = 3 шага — ровно хватает на вырывание досок
            Assert.IsTrue(engine.MonsterReachable(monster).ContainsKey(to));
        }

        [Test]
        public void SetupDealsCardsAndHeroes() {
            Assert.AreEqual(2, engine.players.Count);
            Assert.AreEqual(Deck.Build(2).Count, engine.board.cells.Count(c => c.card != null));
            Assert.Greater(engine.board.houseCells.Count(c => c.card != null), 0, "карточки должны быть в доме");
            Assert.Greater(engine.board.cells.Count(c => c.isOutdoor && c.card != null), 0, "карточки должны быть снаружи");
            Assert.IsNull(engine.board.startCell.card);
            Assert.IsNull(engine.board.carCell.card);
            Assert.AreEqual(2, engine.players.SelectMany(p => p.heroes).Count());
            foreach (Hero hero in engine.players.SelectMany(p => p.heroes).Where(h => h.def.startingWeapon.HasValue)) {
                Assert.IsTrue(hero.Has(hero.def.startingWeapon.Value), hero.def.name + " должен начать со своим оружием");
            }
            foreach (Hero hero in engine.players.SelectMany(p => p.heroes)) {
                Assert.AreEqual(engine.board.startCell, hero.cell);
                Assert.AreEqual(hero.def.lives, hero.lives);
            }
            Assert.AreEqual(Phase.Roll, engine.phase);
            Assert.AreEqual(engine.players[0], engine.current);
        }

        [Test]
        public void SpinGivesFromOneToFourStepsPlusMaxBonus() {
            for (int seed = 0; seed < 200; seed++) {
                engine = new GameEngine(2, seed);
                ClearCards();
                engine.Spin();
                Assert.AreEqual(Phase.Move, engine.phase);
                int steps = engine.Steps(engine.activeHero);
                Assert.IsTrue(steps >= 1 && steps <= 5, "steps " + steps);
            }
        }

        [Test]
        public void MoveRevealsMonsterAndStartsBattle() {
            WalkIntoZombie();
            Assert.AreEqual(engine.board[3, 1], Hero0.cell);
            Assert.AreEqual(1, engine.monsters.Count);
            Assert.IsNull(engine.board[3, 1].card);
            Assert.AreEqual(Hero0, engine.battle.hero);
        }

        [Test]
        public void RevealedItemsAreTakenAndTurnEnds() {
            ClearCards();
            engine.board[3, 1].card = new Card(CardKind.Key);
            engine.Spin();
            engine.lastRoll = 1;
            engine.MoveHeroTo(engine.board[3, 1]);
            Assert.IsTrue(Hero0.Has(CardKind.Key));
            Assert.AreEqual(Phase.Roll, engine.phase);
            Assert.AreEqual(engine.players[1], engine.current);
        }

        [Test]
        public void GrenadeKillsMonsterAndEndsTurn() {
            WalkIntoZombie();
            Hero0.items.Add(new Card(CardKind.Grenade));
            engine.UseGrenade();
            Assert.AreEqual(0, engine.monsters.Count);
            Assert.IsFalse(Hero0.Has(CardKind.Grenade));
            Assert.AreEqual(Phase.Roll, engine.phase);
            Assert.AreEqual(engine.players[1], engine.current);
        }

        [Test]
        public void BossNeedsRocketLauncher() {
            ClearCards();
            engine.board[3, 1].card = new Card(CardKind.Boss);
            engine.Spin();
            engine.lastRoll = 1;
            engine.MoveHeroTo(engine.board[3, 1]);
            Hero0.items.Add(new Card(CardKind.Grenade));
            engine.UseGrenade();
            Assert.AreEqual(Phase.Battle, engine.phase, "граната не берёт Болотный ужас");
            Hero0.items.Add(new Card(CardKind.RocketLauncher));
            engine.UseRocketLauncher();
            Assert.AreEqual(0, engine.monsters.Count);
            Assert.AreEqual(Phase.Roll, engine.phase);
        }

        [Test]
        public void DeadHeroDropsItemsAndPlayerBecomesZombie() {
            engine = new GameEngine(2, 7, PocketBoard());
            WalkIntoZombie();
            Hero0.lives = 1;
            Hero0.items.Add(new Card(CardKind.Key));
            int guard = 0;
            while (Hero0.alive && guard++ < 1000) {
                if (engine.phase == Phase.Battle) {
                    engine.BattleSpin();
                } else if (engine.phase == Phase.BattleEscape) {
                    engine.EscapeTo(engine.EscapeReachable().Keys.First());
                } else if (engine.phase == Phase.Roll) {
                    engine.Spin();
                    engine.Stay();
                } else {
                    Assert.Fail("Неожиданная фаза " + engine.phase);
                }
            }
            Assert.IsTrue(guard < 1000, "бой не закончился");
            Assert.IsFalse(Hero0.alive);
            Assert.IsTrue(engine.board.cells.Any(c => c.loot.Any(l => l.kind == CardKind.Key)), "вещи остаются под охраной монстра");
            Assert.IsFalse(engine.players[0].IsAlive);
            Assert.AreEqual(engine.players[1], engine.current);

            // Монстры преследуют героев и в итоге побеждают.
            Hero1.lives = 1;
            guard = 0;
            while (engine.phase != Phase.GameOver && guard++ < 2000) {
                if (engine.phase == Phase.Roll) {
                    engine.Spin();
                    engine.Stay();
                } else if (engine.phase == Phase.ChooseHero) {
                    engine.ChooseHero(engine.current.heroes.First(h => h.alive));
                } else if (engine.phase == Phase.Battle) {
                    engine.BattleSpin();
                } else if (engine.phase == Phase.BattleEscape) {
                    engine.EscapeTo(engine.EscapeReachable().Keys.First());
                } else {
                    Assert.Fail("Неожиданная фаза " + engine.phase);
                }
            }
            Assert.IsTrue(guard < 2000, "монстры так и не победили");
            Assert.IsFalse(Hero1.alive);
            Assert.AreEqual(Phase.GameOver, engine.phase);
            StringAssert.Contains("Монстры победили", engine.gameOverText);
        }

        [Test]
        public void DeadHeroLootIsGuardedByMonster() {
            engine = new GameEngine(2, 7, PocketBoard());
            WalkIntoZombie();
            Hero0.lives = 1;
            Hero0.items.Add(new Card(CardKind.Key));
            int guard = 0;
            while (Hero0.alive && guard++ < 1000) {
                engine.BattleSpin();
            }
            Assert.IsFalse(Hero0.alive);
            Assert.IsTrue(engine.board[3, 1].loot.Any(c => c.kind == CardKind.Key), "вещи остаются под охраной монстра");
            Assert.IsNotNull(engine.board[3, 1].monster);
            Assert.AreEqual(0, engine.board[3, 1].heroes.Count);
        }

        [Test]
        public void MedkitHealsAccordingToHero() {
            Hero0.lives = 1;
            Hero0.items.Add(new Card(CardKind.Medkit));
            engine.UseMedkit(Hero0);
            Assert.AreEqual(1 + Hero0.def.medkitBonus, Hero0.lives);
            Assert.IsFalse(Hero0.Has(CardKind.Medkit));
        }

        [Test]
        public void BoardsBlockDoorAndCanBePriedOff() {
            Hero0.items.Add(new Card(CardKind.Boards));
            Hero0.items.Add(new Card(CardKind.Boards));
            ClearCards();
            engine.Spin();
            engine.lastRoll = 1;
            Assert.IsTrue(engine.Reachable(Hero0).ContainsKey(engine.board[2, 2]));

            engine.NailBoard(Side.North);
            Assert.IsTrue(Hero0.cell.boarded[(int)Side.North]);
            Assert.IsFalse(engine.Reachable(Hero0).ContainsKey(engine.board[2, 2]));
            Assert.AreEqual(1, Hero0.items.Count);

            engine.PryBoard(Side.North);
            Assert.IsFalse(Hero0.cell.boarded[(int)Side.North]);
            Assert.IsTrue(engine.Reachable(Hero0).ContainsKey(engine.board[2, 2]));
            Assert.AreEqual(2, Hero0.items.Count);
        }

        [Test]
        public void HeroesTradeOnAdjacentCells() {
            Hero1.cell = engine.board[3, 1];
            Hero0.items.Add(new Card(CardKind.Key));
            engine.Give(Hero0, Hero1, Hero0.items[0]);
            Assert.IsTrue(Hero1.Has(CardKind.Key));

            Hero1.cell = engine.board[4, 1];
            engine.Give(Hero1, Hero0, Hero1.items[0]);
            Assert.IsTrue(Hero1.Has(CardKind.Key), "через две клетки передавать нельзя");
        }

        [Test]
        public void DrivingAwayEndsGame() {
            Hero0.items.Add(new Card(CardKind.Key));
            Hero0.cell.heroes.Remove(Hero0);
            Hero0.cell = engine.board.carCell;
            Hero0.cell.heroes.Add(Hero0);
            Assert.IsFalse(engine.CanDriveAway(Hero0), "без канистры уехать нельзя");
            Hero0.items.Add(new Card(CardKind.Canister));
            Assert.IsTrue(engine.CanDriveAway(Hero0));
            engine.DriveAway(false);
            Assert.AreEqual(Phase.GameOver, engine.phase);
            StringAssert.Contains("Победили: Игрок 1", engine.gameOverText);
        }
    }
}
