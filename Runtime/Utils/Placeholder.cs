using UnityEngine;

namespace GameCore
{
    /// <summary>
    /// 그래픽 없이 프로토타입을 만들기 위한 임시 도형. 네모와 원 스프라이트를 코드로 만들어 준다.
    /// <code>
    /// var player = Placeholder.Square(Vector3.zero, Color.cyan, 1f, "Player");
    /// var coin   = Placeholder.Circle(new Vector3(2, 0, 0), Color.yellow, 0.5f, "Coin");
    /// spriteRenderer.sprite = Placeholder.SquareSprite;
    /// </code>
    /// 크기 1 = 월드 1유닛. 조명(Light 2D)이 없어도 보이도록 Unlit 머티리얼을 쓴다.
    /// </summary>
    public static class Placeholder
    {
        const string UnlitShaderName = "Universal Render Pipeline/2D/Sprite-Unlit-Default";

        static Sprite _square;
        static Sprite _circle;
        static Material _unlitMaterial;
        static bool _materialSearched;

        /// <summary>1×1 유닛 흰색 네모 스프라이트.</summary>
        public static Sprite SquareSprite
        {
            get
            {
                if (_square == null) _square = CreateSquareSprite();
                return _square;
            }
        }

        /// <summary>지름 1 유닛 흰색 원 스프라이트.</summary>
        public static Sprite CircleSprite
        {
            get
            {
                if (_circle == null) _circle = CreateCircleSprite(128);
                return _circle;
            }
        }

        /// <summary>조명 없이도 원래 색으로 보이는 스프라이트 머티리얼. 찾지 못하면 null.</summary>
        public static Material UnlitMaterial
        {
            get
            {
                if (_unlitMaterial == null && !_materialSearched)
                {
                    _materialSearched = true;
                    var shader = Shader.Find(UnlitShaderName);
                    if (shader != null) _unlitMaterial = new Material(shader);
                }
                return _unlitMaterial;
            }
        }

        public static GameObject Square(Vector3 position, Color color, float size = 1f, string name = "Square", Transform parent = null) =>
            Create(SquareSprite, position, color, new Vector2(size, size), name, parent);

        public static GameObject Rect(Vector3 position, Color color, Vector2 size, string name = "Rect", Transform parent = null) =>
            Create(SquareSprite, position, color, size, name, parent);

        public static GameObject Circle(Vector3 position, Color color, float diameter = 1f, string name = "Circle", Transform parent = null) =>
            Create(CircleSprite, position, color, new Vector2(diameter, diameter), name, parent);

        /// <summary>이미 있는 오브젝트에 임시 도형 렌더러를 붙인다.</summary>
        public static SpriteRenderer AddRenderer(GameObject target, bool circle, Color color, int sortingOrder = 0)
        {
            var sr = target.GetComponent<SpriteRenderer>();
            if (sr == null) sr = target.AddComponent<SpriteRenderer>();
            sr.sprite = circle ? CircleSprite : SquareSprite;
            sr.color = color;
            sr.sortingOrder = sortingOrder;
            var mat = UnlitMaterial;
            if (mat != null) sr.sharedMaterial = mat;
            return sr;
        }

        static GameObject Create(Sprite sprite, Vector3 position, Color color, Vector2 size, string name, Transform parent)
        {
            var go = new GameObject(name);
            if (parent != null) go.transform.SetParent(parent, false);
            go.transform.position = position;
            go.transform.localScale = new Vector3(size.x, size.y, 1f);

            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.color = color;
            var mat = UnlitMaterial;
            if (mat != null) sr.sharedMaterial = mat;
            return go;
        }

        static Sprite CreateSquareSprite()
        {
            var tex = new Texture2D(4, 4, TextureFormat.RGBA32, false)
            {
                name = "Placeholder Square",
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
            };
            var pixels = new Color32[16];
            for (int i = 0; i < pixels.Length; i++) pixels[i] = new Color32(255, 255, 255, 255);
            tex.SetPixels32(pixels);
            tex.Apply();
            var sprite = Sprite.Create(tex, new UnityEngine.Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f), 4f);
            sprite.name = "Placeholder Square";
            return sprite;
        }

        static Sprite CreateCircleSprite(int resolution)
        {
            var tex = new Texture2D(resolution, resolution, TextureFormat.RGBA32, false)
            {
                name = "Placeholder Circle",
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
            };
            var pixels = new Color32[resolution * resolution];
            float radius = resolution * 0.5f;
            for (int y = 0; y < resolution; y++)
            {
                for (int x = 0; x < resolution; x++)
                {
                    float dx = x + 0.5f - radius;
                    float dy = y + 0.5f - radius;
                    float dist = Mathf.Sqrt(dx * dx + dy * dy);
                    // 가장자리 1픽셀은 부드럽게 (안티앨리어싱)
                    float alpha = Mathf.Clamp01(radius - dist);
                    pixels[y * resolution + x] = new Color32(255, 255, 255, (byte)(alpha * 255f));
                }
            }
            tex.SetPixels32(pixels);
            tex.Apply();
            var sprite = Sprite.Create(tex, new UnityEngine.Rect(0, 0, resolution, resolution), new Vector2(0.5f, 0.5f), resolution);
            sprite.name = "Placeholder Circle";
            return sprite;
        }
    }
}
