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

        private void PlaceMonsterNextTo(Monster monster, Hero hero) {
            monster.cell.monster = null;
            foreach (Side side in System.Enum.GetValues(typeof(Side))) {
                Cell next = engine.board.Neighbour(hero.cell, side);
                if (next != null && hero.cell.openings[(int)side] != Opening.Wall && !next.HasClosedCard && next.monster == null) {
                    monster.cell = next;
                    next.monster = monster;
                    return;
                }
            }
            Assert.Fail("Нет свободной клетки рядом с героем");
        }

        [Test]
        public void SetupDealsCardsAndHeroes() {
            Assert.AreEqual(2, engine.players.Count);
            Assert.AreEqual(Deck.Build(2).Count, engine.board.houseCells.Count(c => c.card != null));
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
                    // Убежать можно только обратно на старт; после побега ход у игрока 1.
                    engine.EscapeTo(engine.EscapeReachable().Keys.First());
                    Assert.AreEqual(engine.players[1], engine.current);
                    engine.Spin();
                    engine.Stay();
                    Assert.AreEqual(engine.players[0], engine.current);
                    engine.Spin();
                    engine.lastRoll = 1;
                    engine.MoveHeroTo(engine.board[3, 1]);
                    Assert.AreEqual(Phase.Battle, engine.phase, "монстр остаётся на клетке");
                } else {
                    Assert.Fail("Неожиданная фаза " + engine.phase);
                }
            }
            Assert.IsTrue(guard < 1000, "бой не закончился");
            Assert.IsFalse(Hero0.alive);
            Assert.IsTrue(engine.board[3, 1].loot.Any(c => c.kind == CardKind.Key), "вещи остаются под охраной монстра");
            Assert.IsFalse(engine.players[0].IsAlive);
            Assert.AreEqual(engine.players[1], engine.current);

            // После хода последнего выжившего ходят монстры.
            engine.Spin();
            engine.Stay();
            Assert.AreEqual(Phase.ZombieChoose, engine.phase);
            Assert.AreEqual(engine.players[0], engine.current);
            Assert.AreEqual(1, engine.AvailableMonsters().Count);

            Monster monster = engine.monsters[0];
            engine.SelectMonster(monster);
            Assert.AreEqual(Phase.ZombieMove, engine.phase);
            engine.lastRoll = 2; // зомби ходит на 1 клетку
            Assert.IsTrue(engine.MonsterReachable(monster).ContainsKey(engine.board.startCell));
            engine.MoveMonsterTo(engine.board.startCell);
            Assert.AreEqual(Phase.Battle, engine.phase);
            Assert.AreEqual(Hero1, engine.battle.hero);

            // После побега героя ход монстра заканчивается — нападаем снова в следующем раунде.
            Hero1.lives = 1;
            guard = 0;
            while (Hero1.alive && guard++ < 1000) {
                if (engine.phase == Phase.Roll) {
                    engine.Spin();
                    engine.Stay();
                    Assert.AreEqual(Phase.ZombieChoose, engine.phase);
                    PlaceMonsterNextTo(monster, Hero1);
                    engine.SelectMonster(monster);
                    engine.lastRoll = 2;
                    Assert.AreEqual(Phase.ZombieMove, engine.phase, "монстр должен дотянуться до героя за 1 шаг");
                    engine.MoveMonsterTo(Hero1.cell);
                    Assert.AreEqual(Hero1, engine.battle.hero);
                } else if (engine.phase == Phase.BattleEscape) {
                    engine.EscapeTo(engine.EscapeReachable().Keys.First());
                    Assert.AreEqual(Phase.Roll, engine.phase);
                } else {
                    engine.BattleSpin();
                }
            }
            Assert.IsTrue(guard < 1000, "герой так и не погиб");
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
