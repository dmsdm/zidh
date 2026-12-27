using System;
using System.Collections.Generic;

namespace Zombies {

    public enum CardKind {
        // Монстры
        Zombie,
        Dog,
        Spider,
        Boss,

        // Холодное оружие (клинки на вертушке)
        Knife,
        Axe,
        Crossbow,

        // Огнестрельное оружие (прицел на вертушке)
        Pistol,
        Shotgun,
        MachineGun,

        // Взрывчатка
        Grenade,
        RocketLauncher,

        // Вещи
        Medkit,
        Boards,
        Canister,
        Key,

        // Запасной персонаж
        HeroCard
    }

    public static class CardKindExtensions {
        public static bool IsMonster(this CardKind kind) {
            return kind <= CardKind.Boss;
        }

        public static bool IsMelee(this CardKind kind) {
            return kind >= CardKind.Knife && kind <= CardKind.Crossbow;
        }

        public static bool IsRanged(this CardKind kind) {
            return kind >= CardKind.Pistol && kind <= CardKind.MachineGun;
        }

        public static bool IsWeapon(this CardKind kind) {
            return kind >= CardKind.Knife && kind <= CardKind.RocketLauncher;
        }

        public static string Title(this CardKind kind) {
            switch (kind) {
                case CardKind.Zombie: return "Зомби";
                case CardKind.Dog: return "Дьявольский пёс";
                case CardKind.Spider: return "Паук-мутант";
                case CardKind.Boss: return "Болотный ужас";
                case CardKind.Knife: return "Нож";
                case CardKind.Axe: return "Топор";
                case CardKind.Crossbow: return "Арбалет";
                case CardKind.Pistol: return "Пистолет";
                case CardKind.Shotgun: return "Дробовик";
                case CardKind.MachineGun: return "Автомат";
                case CardKind.Grenade: return "Граната";
                case CardKind.RocketLauncher: return "Гранатомёт";
                case CardKind.Medkit: return "Аптечка";
                case CardKind.Boards: return "Доски";
                case CardKind.Canister: return "Канистра с бензином";
                case CardKind.Key: return "Ключ";
                default: return "Карточка персонажа";
            }
        }
    }

    public class Card {
        public readonly CardKind kind;
        public readonly HeroDef hero;

        public Card(CardKind kind) {
            this.kind = kind;
            this.hero = null;
        }

        public Card(HeroDef hero) {
            this.kind = CardKind.HeroCard;
            this.hero = hero;
        }

        public string Title {
            get {
                return kind == CardKind.HeroCard ? "Персонаж: " + hero.name : kind.Title();
            }
        }
    }

    public enum HeroId {
        Sasha,
        Nastya,
        Max,
        Nadya,
        Boris
    }

    public class HeroDef {
        public readonly HeroId id;
        public readonly string name;
        public readonly int lives;
        public readonly CardKind? startingWeapon;
        public readonly int speedBonus;
        public readonly int medkitBonus;
        public readonly string trait;

        private HeroDef(HeroId id, string name, int lives, CardKind? startingWeapon, int speedBonus, int medkitBonus,
            string trait) {
            this.id = id;
            this.name = name;
            this.lives = lives;
            this.startingWeapon = startingWeapon;
            this.speedBonus = speedBonus;
            this.medkitBonus = medkitBonus;
            this.trait = trait;
        }

        public static readonly HeroDef[] All = {
            new HeroDef(HeroId.Sasha, "Саша", 3, CardKind.Knife, 0, 1,
                "Начинает с ножом, который можно выбросить или применить."),
            new HeroDef(HeroId.Nastya, "Настя", 3, null, 0, 2,
                "Медсестра: аптечка восстанавливает сразу две жизни."),
            new HeroDef(HeroId.Max, "Макс", 3, null, 1, 1,
                "Передвигается на 1 клетку дальше других."),
            new HeroDef(HeroId.Nadya, "Надя", 3, CardKind.Pistol, 0, 1,
                "Начинает с пистолетом."),
            new HeroDef(HeroId.Boris, "Борис", 5, null, 0, 1,
                "Повышенный запас здоровья."),
        };
    }

    public enum Difficulty {
        Easy,
        Normal,
        Hard
    }

    /// <summary>
    /// Уровень сложности: меняет только состав колоды, запас жизней и частоту
    /// секторов вертушки в бою. Сами правила остаются настольными.
    /// </summary>
    public class DifficultyDef {
        public readonly Difficulty id;
        public readonly string name;
        public readonly string description;
        public readonly int livesBonus;
        /// <summary>Веса секторов вертушки в бою (по индексу Sector).</summary>
        public readonly int[] sectorWeight = new int[4];
        public readonly int zombies;
        public readonly int dogs;
        public readonly int spiders;
        public readonly int medkits;

        private DifficultyDef(Difficulty id, string name, string description, int livesBonus, int escape, int bite,
            int melee, int ranged, int zombies, int dogs, int spiders, int medkits) {
            this.id = id;
            this.name = name;
            this.description = description;
            this.livesBonus = livesBonus;
            sectorWeight[(int)Sector.Escape] = escape;
            sectorWeight[(int)Sector.Bite] = bite;
            sectorWeight[(int)Sector.Melee] = melee;
            sectorWeight[(int)Sector.Ranged] = ranged;
            this.zombies = zombies;
            this.dogs = dogs;
            this.spiders = spiders;
            this.medkits = medkits;
        }

        public static readonly DifficultyDef[] All = {
            new DifficultyDef(Difficulty.Easy, "Лёгкий",
                "+1 жизнь каждому · укус на вертушке реже (20%) · монстров меньше, аптечек больше",
                1, 2, 1, 1, 1, 6, 3, 2, 8),
            new DifficultyDef(Difficulty.Normal, "Обычный",
                "По правилам настольной игры · секторы вертушки равновероятны (по 25%)",
                0, 1, 1, 1, 1, 9, 4, 3, 6),
            new DifficultyDef(Difficulty.Hard, "Сложный",
                "Укус на вертушке чаще (40%) · монстров больше, аптечек меньше",
                0, 1, 2, 1, 1, 11, 5, 4, 4),
        };

        public int Monsters {
            get { return zombies + dogs + spiders + 1; }
        }

        public static DifficultyDef Get(Difficulty difficulty) {
            return All[(int)difficulty];
        }
    }

    public static class Deck {
        public static List<Card> Build(int playerCount) {
            return Build(playerCount, Difficulty.Normal);
        }

        /// <summary>Карточки для партии на playerCount игроков (без запасных персонажов сверх числа игроков).</summary>
        public static List<Card> Build(int playerCount, Difficulty difficulty) {
            DifficultyDef level = DifficultyDef.Get(difficulty);
            var cards = new List<Card>();
            Add(cards, CardKind.Zombie, level.zombies);
            Add(cards, CardKind.Dog, level.dogs);
            Add(cards, CardKind.Spider, level.spiders);
            Add(cards, CardKind.Boss, 1);
            Add(cards, CardKind.Knife, 2);
            Add(cards, CardKind.Axe, 1);
            Add(cards, CardKind.Crossbow, 1);
            Add(cards, CardKind.Pistol, 2);
            Add(cards, CardKind.Shotgun, 2);
            Add(cards, CardKind.MachineGun, 2);
            Add(cards, CardKind.Grenade, 1);
            Add(cards, CardKind.RocketLauncher, 1);
            Add(cards, CardKind.Medkit, level.medkits);
            Add(cards, CardKind.Boards, 8);
            Add(cards, CardKind.Canister, 1);
            Add(cards, CardKind.Key, 1);
            for (int i = playerCount; i < HeroDef.All.Length; i++) {
                cards.Add(new Card(HeroDef.All[i]));
            }
            return cards;
        }

        private static void Add(List<Card> cards, CardKind kind, int count) {
            for (int i = 0; i < count; i++) {
                cards.Add(new Card(kind));
            }
        }

        public static void Shuffle<T>(List<T> list, System.Random rng) {
            for (int i = list.Count - 1; i > 0; i--) {
                int j = rng.Next(i + 1);
                T tmp = list[i];
                list[i] = list[j];
                list[j] = tmp;
            }
        }
    }
}
