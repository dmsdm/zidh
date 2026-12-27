using UnityEngine;

namespace Zombies {
    /// <summary>Клетка поля. Клик по клетке передаётся в Game.</summary>
    public class Tile : MonoBehaviour {
        [Header("Set Dynamically")]
        public int x;
        public int y;

        public Tile top;
        public Tile bottom;
        public Tile left;
        public Tile right;

        public Cell cell;

        private void OnMouseUpAsButton() {
            if (cell != null) {
                Game.instance.CellClicked(cell);
            }
        }

        public void SetColor(Color color) {
            GetComponent<MeshRenderer>().material.color = color;
        }
    }
}
