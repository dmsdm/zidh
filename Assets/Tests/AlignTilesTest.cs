using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using Zombies;

namespace Tests {
    public class AlignTilesTest {

        private GameObject main;

        [TearDown]
        public void TearDown() {
            if (main != null) Object.DestroyImmediate(main);
        }

        private AlignTiles Build(out GameObject tilePrefab) {
            main = new GameObject();
            var alignTiles = main.AddComponent<AlignTiles>();
            tilePrefab = new GameObject();
            tilePrefab.AddComponent<Tile>();
            alignTiles.tilePrefab = tilePrefab;
            alignTiles.Build(new Board());
            return alignTiles;
        }

        [Test]
        public void TilesInstantiated() {
            GameObject tilePrefab;
            var alignTiles = Build(out tilePrefab);

            var tiles = alignTiles.tiles;
            Assert.AreEqual(144, tiles.Length);
            Assert.AreEqual(0, tiles[0].x);
            Assert.AreEqual(0, tiles[0].y);
            Assert.AreEqual(11, tiles[143].x);
            Assert.AreEqual(11, tiles[143].y);
            Assert.AreEqual(new Vector3(7, 3, 0), tiles[3 * 12 + 7].transform.position);
            Object.DestroyImmediate(tilePrefab);
        }

        [Test]
        public void TilesHaveCellsAndAdjacency() {
            GameObject tilePrefab;
            var alignTiles = Build(out tilePrefab);

            var start = alignTiles.tiles[1 * 12 + 2];
            Assert.IsTrue(start.cell.isStart);
            Assert.AreEqual(alignTiles.tiles[1 * 12 + 3], start.right);
            Assert.AreEqual(alignTiles.tiles[2 * 12 + 2], start.top);
            Assert.IsNull(alignTiles.tiles[0].left);
            Assert.IsNull(alignTiles.tiles[0].bottom);
            Assert.IsNull(alignTiles.tiles[143].right);
            Assert.IsNull(alignTiles.tiles[143].top);
            Object.DestroyImmediate(tilePrefab);
        }
    }
}
