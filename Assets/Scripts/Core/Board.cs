using System;
using System.Collections.Generic;

namespace Zombies {

    public enum Side {
        North = 0,
        East = 1,
        South = 2,
        West = 3
    }

    public enum Opening {
        None = 0,
        Wall = 1,
        Door = 2,
        Window = 3
    }

    public static class SideExtensions {
        public static Side Opposite(this Side side) {
            return (Side)(((int)side + 2) % 4);
        }

        public static int Dx(this Side side) {
            return side == Side.East ? 1 : side == Side.West ? -1 : 0;
        }

        public static int Dy(this Side side) {
            return side == Side.North ? 1 : side == Side.South ? -1 : 0;
        }
    }

    public class Cell {
        public readonly int x;
        public readonly int y;
        public readonly int index;

        /// <summary>Индекс по стороне (Side). Край поля считается стеной.</summary>
        public readonly Opening[] openings = new Opening[4];

        /// <summary>Забито ли отверстие доской (Door/Window).</summary>
        public readonly bool[] boarded = new bool[4];

        public bool isOutdoor;
        public bool isStart;
        public bool isCar;

        /// <summary>Закрытая карточка на клетке. Сквозь неё пройти нельзя.</summary>
        public Card card;

        /// <summary>Вещи, лежащие на клетке (сброшенные или найденные).</summary>
        public readonly List<Card> loot = new List<Card>();

        public Monster monster;
        public readonly List<Hero> heroes = new List<Hero>();

        public Cell(int x, int y, int index) {
            this.x = x;
            this.y = y;
            this.index = index;
        }

        public bool HasClosedCard {
            get { return card != null; }
        }

        public bool HasLoot {
            get { return loot.Count > 0; }
        }

        public bool IsOpening {
            get {
                foreach (var opening in openings) {
                    if (opening != Opening.None) return true;
                }
                return false;
            }
        }
    }

    /// <summary>
    /// Игровое поле 12x12. Схема задаётся строками по принципу лабиринта:
    /// столбец 2x строки 2 * (Size - 1 - y) + 1; между клетками и через строку — стены.
    /// '#' стена, 'D' дверь, 'W' окно, '.' свободный переход,
    /// 'o' улица, '.' (клетка) пол дома, 'S' старт, 'C' машина.
    /// </summary>
    public class Board {
        public const int Size = 12;

        // y = 11 сверху.
        public static readonly string[] Layout = {
            "#########################",
            "o.o.o.o.o.o.o.o.o.o.o.C.",
            "........................",
            "o.o.o.o.o.o.o.o.o.o.o.o.",
            ".....#.W.#.#.D.#.#.W....",
            "o.o#...#...#.......#o.o.",
            "........................",
            "o.o#...D...#.......Wo.o.",
            "........................",
            "o.oW...#...D.......#o.o.",
            "........................",
            "o.o#...#...#.......Do.o.",
            ".....#.D.#.#.#.#.D.#....",
            "o.o#.......#...#...#o.o.",
            "........................",
            "o.oW.......#...D...#o.o.",
            "........................",
            "o.o#.......D...#...Wo.o.",
            "........................",
            "o.o#.......#...#...#o.o.",
            ".....D.#.#.W.#.#.W.#....",
            "o.o.S.o.o.o.o.o.o.o.o.o.",
            "........................",
            "o.o.o.o.o.o.o.o.o.o.o.o.",
            "#########################",
        };

        public readonly Cell[] cells = new Cell[Size * Size];
        public readonly Cell startCell;
        public readonly Cell carCell;
        public readonly List<Cell> houseCells = new List<Cell>();

        public Board() : this(Layout) {
        }

        public Board(string[] layout) {
            if (layout.Length != 2 * Size + 1) {
                throw new ArgumentException("Layout must have " + (2 * Size + 1) + " rows");
            }
            startCell = null;
            carCell = null;
            for (int y = 0; y < Size; y++) {
                for (int x = 0; x < Size; x++) {
                    Cell cell = new Cell(x, y, y * Size + x);
                    cells[cell.index] = cell;
                    char c = At(layout, 2 * x, 2 * (Size - 1 - y) + 1);
                    cell.isOutdoor = c == 'o' || c == 'S' || c == 'C';
                    cell.isStart = c == 'S';
                    cell.isCar = c == 'C';
                    if (!cell.isOutdoor) houseCells.Add(cell);
                    if (cell.isStart) startCell = cell;
                    if (cell.isCar) carCell = cell;
                }
            }
            for (int y = 0; y < Size; y++) {
                for (int x = 0; x < Size; x++) {
                    Cell cell = this[x, y];
                    int row = 2 * (Size - 1 - y) + 1;
                    cell.openings[(int)Side.North] = ToOpening(At(layout, 2 * x + 1, row - 1));
                    cell.openings[(int)Side.South] = ToOpening(At(layout, 2 * x + 1, row + 1));
                    cell.openings[(int)Side.West] = ToOpening(At(layout, 2 * x - 1, row));
                    cell.openings[(int)Side.East] = ToOpening(At(layout, 2 * x + 1, row));
                }
            }
            // Стены, разделяющие две клетки, должны совпадать с обеих сторон.
            foreach (Cell cell in cells) {
                for (int s = 0; s < 4; s++) {
                    Cell neighbour = Neighbour(cell, (Side)s);
                    if (neighbour == null) {
                        cell.openings[s] = Opening.Wall;
                    } else {
                        cell.openings[s] = cell.openings[s] > neighbour.openings[(int)((Side)s).Opposite()]
                            ? cell.openings[s]
                            : neighbour.openings[(int)((Side)s).Opposite()];
                        cell.boarded[s] = cell.boarded[s] || neighbour.boarded[(int)((Side)s).Opposite()];
                    }
                }
            }
            if (startCell == null || carCell == null) {
                throw new ArgumentException("Layout needs 'S' and 'C' cells");
            }
        }

        private static char At(string[] layout, int col, int row) {
            if (row < 0 || row >= layout.Length || col < 0) return '#';
            string line = layout[row];
            return col < line.Length ? line[col] : '.';
        }

        private static Opening ToOpening(char c) {
            switch (c) {
                case '#': return Opening.Wall;
                case 'D': return Opening.Door;
                case 'W': return Opening.Window;
                default: return Opening.None;
            }
        }

        public Cell this[int x, int y] {
            get {
                return cells[y * Size + x];
            }
        }

        public Cell Neighbour(Cell cell, Side side) {
            int nx = cell.x + side.Dx();
            int ny = cell.y + side.Dy();
            if (nx < 0 || nx >= Size || ny < 0 || ny >= Size) return null;
            return this[nx, ny];
        }

        public bool AreAdjacent(Cell a, Cell b) {
            foreach (Side side in Enum.GetValues(typeof(Side))) {
                if (Neighbour(a, side) == b) return true;
            }
            return false;
        }

        /// <summary>Можно ли перейти из клетки через сторону: нет стены и проход не заколочен.</summary>
        public bool CanPass(Cell cell, Side side) {
            return cell.openings[(int)side] != Opening.Wall && !cell.boarded[(int)side];
        }

        public static Side SideBetween(Cell from, Cell to) {
            foreach (Side side in Enum.GetValues(typeof(Side))) {
                if (from.x + side.Dx() == to.x && from.y + side.Dy() == to.y) return side;
            }
            throw new ArgumentException("Cells are not adjacent");
        }

        public void SetBoarded(Cell cell, Side side, bool value) {
            cell.boarded[(int)side] = value;
            Cell neighbour = Neighbour(cell, side);
            if (neighbour != null) {
                neighbour.boarded[(int)side.Opposite()] = value;
            }
        }

        /// <summary>
        /// Поиск в ширину: возвращает для каждой достижимой клетки путь до неё
        /// (без стартовой). extraStep — функция, разрешающая закончить путь
        /// на иначе непроходимой клетке.
        /// </summary>
        public Dictionary<Cell, Cell[]> Reachable(Cell from, int steps, Func<Cell, Side, bool> canPass,
            Func<Cell, bool> canPassThrough, Func<Cell, bool> canEndOn) {
            var paths = new Dictionary<Cell, Cell[]>();
            var queue = new Queue<Cell>();
            var previous = new Dictionary<Cell, Cell>();
            var distance = new Dictionary<Cell, int>();
            queue.Enqueue(from);
            distance[from] = 0;
            while (queue.Count > 0) {
                Cell current = queue.Dequeue();
                int left = steps - distance[current];
                if (left == 0) continue;
                foreach (Side side in Enum.GetValues(typeof(Side))) {
                    Cell next = Neighbour(current, side);
                    if (next == null || distance.ContainsKey(next) || !canPass(current, side)) continue;
                    bool passThrough = canPassThrough(next);
                    if (!passThrough && !(canEndOn != null && canEndOn(next))) continue;
                    previous[next] = current;
                    distance[next] = distance[current] + 1;
                    paths[next] = BuildPath(previous, next);
                    if (passThrough) queue.Enqueue(next);
                }
            }
            return paths;
        }

        private static Cell[] BuildPath(Dictionary<Cell, Cell> previous, Cell target) {
            var path = new List<Cell>();
            for (Cell c = target; c != null; c = previous.ContainsKey(c) ? previous[c] : null) {
                path.Add(c);
            }
            path.Reverse();
            return path.ToArray();
        }
    }
}
