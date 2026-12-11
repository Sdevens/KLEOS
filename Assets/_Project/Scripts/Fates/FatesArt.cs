using UnityEngine;

namespace SurvivalGame.Fates
{
    /// <summary>Small images drawn in code for the thread motif (no image files needed): the scissors of Atropos.</summary>
    public static class FatesArt
    {
        private const int Size = 64;
        private static Sprite _scissors;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            _scissors = null;
        }

        /// <summary>Open scissors pointing right (white, tint it with the Image colour).</summary>
        public static Sprite Scissors
        {
            get
            {
                if (_scissors == null)
                {
                    _scissors = Draw();
                }

                return _scissors;
            }
        }

        private static Sprite Draw()
        {
            Texture2D texture = new Texture2D(Size, Size, TextureFormat.RGBA32, false);
            texture.wrapMode = TextureWrapMode.Clamp;
            texture.filterMode = FilterMode.Bilinear;
            Color32[] pixels = new Color32[Size * Size];
            for (int y = 0; y < Size; y++)
            {
                for (int x = 0; x < Size; x++)
                {
                    Vector2 p = new Vector2(x + 0.5f, y + 0.5f);
                    float d = float.MaxValue;
                    d = Mathf.Min(d, Blade(p, new Vector2(20f, 22f), new Vector2(61f, 39f)));
                    d = Mathf.Min(d, Blade(p, new Vector2(20f, 42f), new Vector2(61f, 25f)));
                    d = Mathf.Min(d, Ring(p, new Vector2(11f, 17f), 7f, 2.3f));
                    d = Mathf.Min(d, Ring(p, new Vector2(11f, 47f), 7f, 2.3f));
                    float alpha = Mathf.Clamp01(0.5f - d);
                    pixels[y * Size + x] = new Color32(255, 255, 255, (byte)(alpha * 255f));
                }
            }

            texture.SetPixels32(pixels);
            texture.Apply();
            return Sprite.Create(texture, new Rect(0f, 0f, Size, Size), new Vector2(0.5f, 0.5f), 100f);
        }

        // Distance to a blade that tapers from thick at the pivot end to a point.
        private static float Blade(Vector2 p, Vector2 a, Vector2 b)
        {
            Vector2 ab = b - a;
            float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude);
            float radius = Mathf.Lerp(3.6f, 0.7f, t);
            return (p - (a + ab * t)).magnitude - radius;
        }

        // Distance to a ring (a handle).
        private static float Ring(Vector2 p, Vector2 center, float radius, float thickness)
        {
            return Mathf.Abs((p - center).magnitude - radius) - thickness * 0.5f;
        }
    }
}
