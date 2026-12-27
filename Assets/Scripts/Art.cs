using System.Collections.Generic;
using UnityEngine;

namespace Zombies {
    /// <summary>
    /// Пиксельные спрайты из Resources/Sprites, нарисованные на квадратах
    /// без освещения — так они остаются чёткими при виде сверху.
    /// </summary>
    public static class Art {
        private static readonly Dictionary<string, Texture2D> textures = new Dictionary<string, Texture2D>();

        public static Texture2D Texture(string sprite) {
            Texture2D texture;
            if (!textures.TryGetValue(sprite, out texture)) {
                // Спрайты лежат в Sprites/, картинки интерфейса — в Ui/.
                texture = Resources.Load<Texture2D>(sprite.StartsWith("Ui/") ? sprite : "Sprites/" + sprite);
                // Пиксельные спрайты оставляем резкими, циферблат и стрелку сглаживаем.
                bool smooth = sprite == "Ui/dial" || sprite.StartsWith("Ui/Arrow/");
                if (texture != null) texture.filterMode = smooth ? FilterMode.Bilinear : FilterMode.Point;
                textures[sprite] = texture;
            }
            return texture;
        }

        /// <summary>Картинки интерфейса (циферблат, стрелка, значки событий) из Resources/Ui.</summary>
        public static Texture2D Ui(string name) {
            return Texture("Ui/" + name);
        }

        /// <summary>Загружает все картинки интерфейса заранее и сообщает, каких не хватает.</summary>
        public static void WarmUp() {
            foreach (string name in new[] { "Ui/dial", "Ui/escape", "Ui/bite", "Ui/melee", "Ui/ranged", "Ui/steps", "Ui/skull" }) {
                if (Texture(name) == null) Debug.LogWarning("Не найдена картинка " + name);
            }
        }

        public static Material Material(string sprite, Color tint) {
            var material = new Material(Shader.Find("Zombies/Sprite"));
            material.mainTexture = Texture(sprite);
            material.color = tint;
            return material;
        }

        private static Mesh quadMesh;

        /// <summary>Квадрат 1x1, обращённый к камере (вдоль -Z), с текстурными координатами.</summary>
        public static Mesh QuadMesh() {
            if (quadMesh == null) {
                quadMesh = new Mesh { name = "SpriteQuad" };
                quadMesh.vertices = new[] {
                    new Vector3(-0.5f, -0.5f, 0f), new Vector3(0.5f, -0.5f, 0f),
                    new Vector3(-0.5f, 0.5f, 0f), new Vector3(0.5f, 0.5f, 0f)
                };
                quadMesh.uv = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 1), new Vector2(1, 1) };
                quadMesh.normals = new[] { Vector3.back, Vector3.back, Vector3.back, Vector3.back };
                quadMesh.triangles = new[] { 0, 1, 2, 2, 1, 3 };
            }
            return quadMesh;
        }

        /// <summary>Квадрат со спрайтом; size — длина стороны в клетках.</summary>
        public static GameObject Quad(string sprite, Vector3 position, float size, Color tint, string name) {
            var quad = new GameObject(name);
            quad.AddComponent<MeshFilter>().mesh = QuadMesh();
            quad.AddComponent<MeshRenderer>().material = Material(sprite, tint);
            // Спрайты не должны перехватывать клики по клеткам.
            quad.layer = 2;
            quad.transform.position = position;
            quad.transform.localScale = new Vector3(size, size, 1f);
            return quad;
        }
    }
}
