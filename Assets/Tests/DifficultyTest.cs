using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Zombies;

namespace Tests {
    public class DifficultyTest {

        private const int Rolls = 6000;

        private static Dictionary<Sector, int> CountSectors(Difficulty difficulty) {
            var counts = new Dictionary<Sector, int>();
            var engine = new GameEngine(2, 1, difficulty);
            for (int i = 0; i < Rolls; i++) {
                Sector sector = engine.RollSector();
                counts[sector] = counts.ContainsKey(sector) ? counts[sector] + 1 : 1;
            }
            return counts;
        }

        private static void AssertShare(Dictionary<Sector, int> counts, Sector sector, double expected) {
            double share = (double)counts[sector] / Rolls;
            Assert.That(share, Is.EqualTo(expected).Within(0.03), difficultyLabel + " " + sector);
        }

        private static string difficultyLabel = "";

        [Test]
        public void EasyMakesBiteRarerAndEscapeMoreLikely() {
            difficultyLabel = "Лёгкий:";
            Dictionary<Sector, int> counts = CountSectors(Difficulty.Easy);
            AssertShare(counts, Sector.Bite, 0.20);
            AssertShare(counts, Sector.Escape, 0.40);
            AssertShare(counts, Sector.Melee, 0.20);
            AssertShare(counts, Sector.Ranged, 0.20);
        }

        [Test]
        public void NormalKeepsEqualOdds() {
            difficultyLabel = "Обычный:";
            Dictionary<Sector, int> counts = CountSectors(Difficulty.Normal);
            foreach (Sector sector in System.Enum.GetValues(typeof(Sector))) {
                AssertShare(counts, sector, 0.25);
            }
        }

        [Test]
        public void HardMakesBiteMoreLikely() {
            difficultyLabel = "Сложный:";
            Dictionary<Sector, int> counts = CountSectors(Difficulty.Hard);
            AssertShare(counts, Sector.Bite, 0.40);
            AssertShare(counts, Sector.Escape, 0.20);
        }

        [Test]
        public void LivesBonusAppliesOnEasyOnly() {
            foreach (Difficulty difficulty in System.Enum.GetValues(typeof(Difficulty))) {
                var engine = new GameEngine(5, 3, difficulty);
                int bonus = DifficultyDef.Get(difficulty).livesBonus;
                foreach (Hero hero in engine.players.SelectMany(p => p.heroes)) {
                    Assert.AreEqual(hero.def.lives + bonus, hero.lives, hero.def.name + " на " + difficulty);
                }
            }
        }

        [Test]
        public void DeckDependsOnDifficulty() {
            Assert.AreEqual(12 + 12 + 8 + 8 + 2, Deck.Build(2, Difficulty.Easy).Count(c => c.kind != CardKind.HeroCard));
            Assert.AreEqual(17 + 12 + 6 + 8 + 2, Deck.Build(2, Difficulty.Normal).Count(c => c.kind != CardKind.HeroCard));
            Assert.AreEqual(21 + 12 + 4 + 8 + 2, Deck.Build(2, Difficulty.Hard).Count(c => c.kind != CardKind.HeroCard));
            Assert.AreEqual(8, Deck.Build(2, Difficulty.Easy).Count(c => c.kind == CardKind.Medkit));
            Assert.AreEqual(4, Deck.Build(2, Difficulty.Hard).Count(c => c.kind == CardKind.Medkit));
            Assert.AreEqual(1, Deck.Build(2, Difficulty.Hard).Count(c => c.kind == CardKind.Boss));
        }
    }
}
