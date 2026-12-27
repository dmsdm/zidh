using System.Collections.Generic;
using UnityEngine;

namespace Zombies {
    public class AlignTiles : MonoBehaviour {
        [Header("Set in Inspector")]
        public GameObject tilePrefab;
        public int horizontalTiles = Board.Size;
        public int verticalTiles = Board.Size;

        [Header("Set Dynamically")]
        public Tile[] tiles;

        /// <summary>Стены, двери и окна: ключ — index клетки * 4 + сторона.</summary>
        private readonly Dictionary<int, GameObject> walls = new Dictionary<int, GameObject>();

        public void Build(Board board) {
            // Повторная партия: снимаем старое поле.
            for (int i = transform.childCount - 1; i >= 0; i--) {
                SafeDestroy(transform.GetChild(i).gameObject);
            }
            tiles = new Tile[horizontalTiles * verticalTiles];
            for (int y = 0; y < verticalTiles; y++) {
                for (int x = 0; x < horizontalTiles; x++) {
                    GameObject tile = Instantiate<GameObject>(tilePrefab, this.transform);
                    Tile tileScript = tile.GetComponent<Tile>();
                    tileScript.x = x;
                    tileScript.y = y;
                    tileScript.cell = board[x, y];
                    tile.transform.position = new Vector3(x, y, 0);
                    tile.name = "Tile " + x + "," + y;
                    tiles[y * horizontalTiles + x] = tileScript;
                }
            }
            SetAdjacent();
            BuildWalls(board);
        }

        private void SetAdjacent() {
            for (int i = 0; i < tiles.Length; i++) {
                if (i % horizontalTiles > 0) {
                    tiles[i].left = tiles[i - 1];
                }
                if ((i + 1) % horizontalTiles > 0) {
                    tiles[i].right = tiles[i + 1];
                }
                if (i + horizontalTiles < tiles.Length) {
                    tiles[i].top = tiles[i + horizontalTiles];
                }
                if (i - horizontalTiles >= 0) {
                    tiles[i].bottom = tiles[i - horizontalTiles];
                }
            }
        }

        private void BuildWalls(Board board) {
            walls.Clear();
            foreach (Cell cell in board.cells) {
                // Северная и западная стороны каждой клетки плюс южный и восточный край поля.
                AddWall(cell, Side.North);
                AddWall(cell, Side.West);
                if (cell.x == Board.Size - 1) AddWall(cell, Side.East);
                if (cell.y == Board.Size - 1) AddWall(cell, Side.South);
            }
        }

        private void AddWall(Cell cell, Side side) {
            if (cell.openings[(int)side] == Opening.None) return;
            var wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
            wall.name = "Wall " + cell.x + "," + cell.y + " " + side;
            wall.transform.parent = this.transform;
            bool horizontal = side == Side.North || side == Side.South;
            float dx = side == Side.East ? 0.5f : side == Side.West ? -0.5f : 0f;
            float dy = side == Side.North ? 0.5f : side == Side.South ? -0.5f : 0f;
            wall.transform.position = new Vector3(cell.x + dx, cell.y + dy, -0.2f);
            wall.transform.localScale = horizontal ? new Vector3(1f, 0.15f, 0.4f) : new Vector3(0.15f, 1f, 0.4f);
            wall.GetComponent<MeshRenderer>().material = Art.Material("wall", Color.white);
            // Стены не должны перехватывать клики по клеткам.
            SafeDestroy(wall.GetComponent<Collider>());
            walls[cell.index * 4 + (int)side] = wall;
        }

        /// <summary>В редакторе (например, в тестах) объекты удаляются сразу, в игре — в конце кадра.</summary>
        private static void SafeDestroy(Object target) {
            if (target == null) return;
            if (Application.isPlaying) Destroy(target); else DestroyImmediate(target);
        }

        public void SetWallColor(Cell cell, Side side, Color color) {
            GameObject wall;
            if (walls.TryGetValue(cell.index * 4 + (int)side, out wall)) {
                wall.GetComponent<MeshRenderer>().material.color = color;
            }
        }
    }
}
