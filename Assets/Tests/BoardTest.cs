using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Zombies;

namespace Tests {
    public class BoardTest {

        [Test]
        public void LayoutShape() {
            Assert.AreEqual(25, Zombies.Board.Layout.Length);
            foreach (string row in Zombies.Board.Layout) {
                Assert.IsTrue(row.Length == 24 || row.Length == 25, row);
            }
            var board = new Zombies.Board();
            Assert.AreEqual(144, board.cells.Length);
            Assert.AreEqual(64, board.houseCells.Count);
            Assert.IsTrue(board[2, 1].isStart);
            Assert.IsTrue(board[11, 11].isCar);
            Assert.IsFalse(board[2, 2].isOutdoor);
        }

        [Test]
        public void WallsMatchOnBothSides() {
            var board = new Zombies.Board();
            foreach (var cell in board.cells) {
                foreach (var side in System.Enum.GetValues(typeof(Zombies.Side))) {
                    var neighbour = board.Neighbour(cell, (Side)side);
                    if (neighbour == null) {
                        Assert.AreEqual(Zombies.Opening.Wall, cell.openings[(int)side]);
                    } else {
                        Assert.AreEqual(cell.openings[(int)side], neighbour.openings[(int)((Zombies.Side)side).Opposite()]);
                    }
                }
            }
            // Вход в дом — дверь от старта, стены вокруг дома сплошные.
            Assert.AreEqual(Zombies.Opening.Door, board[2, 1].openings[(int)Zombies.Side.North]);
            Assert.AreEqual(Zombies.Opening.Wall, board[3, 1].openings[(int)Zombies.Side.North]);
            Assert.AreEqual(Zombies.Opening.Window, board[5, 1].openings[(int)Zombies.Side.North]);
        }

        [Test]
        public void EveryHouseCellReachableFromStart() {
            var board = new Zombies.Board();
            var paths = board.Reachable(board.startCell, 60, board.CanPass, c => true, c => true);
            Assert.AreEqual(143, paths.Count);
        }

        [Test]
        public void ClosedCardsAndWallsBlockMovement() {
            var board = new Zombies.Board();
            board[2, 3].card = new Zombies.Card(Zombies.CardKind.Zombie);
            var paths = board.Reachable(board.startCell, 2, board.CanPass,
                c => !c.HasClosedCard, c => c.HasClosedCard);
            Assert.IsFalse(paths.ContainsKey(board[2, 1]), "стартовая клетка не должна быть целью");
            Assert.IsTrue(paths.ContainsKey(board[2, 2]));
            Assert.IsTrue(paths.ContainsKey(board[2, 3]), "закрытую карточку можно открыть, встав на неё");
            Assert.IsFalse(paths.ContainsKey(board[2, 4]), "сквозь закрытую карточку пройти нельзя");
            Assert.IsFalse(paths.ContainsKey(board[3, 3]), "сквозь стену дома пройти нельзя");
            Assert.IsTrue(paths.ContainsKey(board[4, 1]));
        }

        [Test]
        public void BoardedOpeningBlocksPassage() {
            var board = new Zombies.Board();
            Assert.IsTrue(board.CanPass(board[2, 1], Zombies.Side.North));
            board.SetBoarded(board[2, 1], Zombies.Side.North, true);
            Assert.IsFalse(board.CanPass(board[2, 1], Zombies.Side.North));
            Assert.IsFalse(board.CanPass(board[2, 2], Zombies.Side.South));
            Assert.IsTrue(board[2, 2].boarded[(int)Zombies.Side.South]);
        }
    }
}
