using System;
using System.Reflection;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.TextCore;

/**
 * Иконки ресурсов для TMP-текстов: <sprite name="Food">. Атлас и TMP_SpriteAsset собираются при первом обращении.
 * По умолчанию иконки рисуются кодом (пиксель-арт 16x16). Чтобы заменить своей,
 * положите спрайт в Resources/ResourceIcons/<ResourceType> (например Resources/ResourceIcons/Iron)
 * с включённым Read/Write.
 */
public static class ResourceIcons {
    private const int Size = 16;
    private const int Padding = 1;
    // Иконка относительно высоты букв
    private const float IconScale = 1.45f;

    private static TMP_SpriteAsset _asset;

    public static TMP_SpriteAsset SpriteAsset => _asset != null ? _asset : _asset = Build();

    /** Тег иконки ресурса для TMP-текста. */
    public static string Tag(ResourceType type) => $"<sprite name=\"{type}\">";

    /** "20<icon> 5<icon>" (несколько штук — умноженная цена). */
    public static string Format(in Price price, int times = 1) {
        if (price.IsFree) return "бесплатно";
        var sb = new StringBuilder();
        foreach (ResourceType type in Enum.GetValues(typeof(ResourceType))) {
            var amount = price.Amount(type) * times;
            if (amount <= 0) continue;
            if (sb.Length > 0) sb.Append("  ");
            sb.Append(amount).Append(Tag(type));
        }

        return sb.ToString();
    }

    public static string Format(ResourceType type, int amount) => $"{amount}{Tag(type)}";

    /** Чего не хватает: "3/10<icon>". Пустая строка — хватает всего. */
    public static string Missing(ResourceBank bank, in Price price, int times = 1) {
        var sb = new StringBuilder();
        foreach (ResourceType type in Enum.GetValues(typeof(ResourceType))) {
            var need = price.Amount(type) * times;
            if (bank[type] >= need) continue;
            if (sb.Length > 0) sb.Append("  ");
            sb.Append(bank[type]).Append('/').Append(need).Append(Tag(type));
        }

        return sb.ToString();
    }

    // ---------- Сборка атласа ----------

    private static TMP_SpriteAsset Build() {
        var count = ResourceBank.Count;
        var cell = Size + Padding * 2;
        var atlas = new Texture2D(cell * count, cell, TextureFormat.RGBA32, false) {
            filterMode = FilterMode.Point,
            wrapMode = TextureWrapMode.Clamp,
            name = "ResourceIconsAtlas",
        };
        atlas.SetPixels32(new Color32[atlas.width * atlas.height]);

        var asset = ScriptableObject.CreateInstance<TMP_SpriteAsset>();
        asset.name = "ResourceIcons";
        asset.spriteSheet = atlas;

        for (var i = 0; i < count; i++) {
            var type = (ResourceType)i;
            var pixels = LoadOverride(type) ?? Draw(type);
            atlas.SetPixels32(i * cell + Padding, Padding, Size, Size, pixels);

            // Без метрик ассета TMP подгоняет высоту спрайта под ascent шрифта; IconScale делает иконку крупнее,
            // bearingY опускает её так, чтобы низ был чуть ниже базовой линии
            var glyph = new TMP_SpriteGlyph((uint)i,
                new GlyphMetrics(Size, Size, 0f, Size * 0.78f, Size * 1.08f),
                new GlyphRect(i * cell + Padding, Padding, Size, Size), IconScale, 0);
            asset.spriteGlyphTable.Add(glyph);
            asset.spriteCharacterTable.Add(new TMP_SpriteCharacter(0xE000u + (uint)i, glyph) { name = type.ToString() });
        }

        atlas.Apply(false, false);

        // Ассет собран в новом формате: без версии TMP попытается "обновить" его из старого списка и очистит таблицы
        typeof(TMP_Asset).GetField("m_Version", BindingFlags.Instance | BindingFlags.NonPublic)?.SetValue(asset, "1.1.0");

        var shader = Shader.Find("TextMeshPro/Sprite");
        if (shader != null) {
            asset.material = new Material(shader) { mainTexture = atlas, name = "ResourceIcons Material" };
        }

        asset.UpdateLookupTables();
        return asset;
    }

    private static Color32[] LoadOverride(ResourceType type) {
        var sprite = Resources.Load<Sprite>($"ResourceIcons/{type}");
        if (sprite == null || !sprite.texture.isReadable) return null;

        // Масштабируем спрайт в 16x16 ближайшим соседом
        var rect = sprite.textureRect;
        var result = new Color32[Size * Size];
        for (var y = 0; y < Size; y++) {
            for (var x = 0; x < Size; x++) {
                var sx = (int)(rect.x + (x + 0.5f) / Size * rect.width);
                var sy = (int)(rect.y + (y + 0.5f) / Size * rect.height);
                result[y * Size + x] = sprite.texture.GetPixel(sx, sy);
                // result[y * Size + x] = sprite.texture.GetPixel(x, y);
            }
        }

        return result;
    }

    // ---------- Пиксель-арт по умолчанию ----------

    private sealed class Canvas {
        public readonly Color32[] Pixels = new Color32[Size * Size];

        public void Set(int x, int y, Color32 color) {
            if (x < 0 || y < 0 || x >= Size || y >= Size) return;
            Pixels[y * Size + x] = color;
        }

        public Color32 Get(int x, int y) {
            return x < 0 || y < 0 || x >= Size || y >= Size ? default : Pixels[y * Size + x];
        }

        public void Fill(Func<int, int, bool> inside, Color32 color) {
            for (var y = 0; y < Size; y++) {
                for (var x = 0; x < Size; x++) {
                    if (inside(x, y)) Set(x, y, color);
                }
            }
        }

        public void Circle(float cx, float cy, float r, Color32 color) {
            Fill((x, y) => (x + 0.5f - cx) * (x + 0.5f - cx) + (y + 0.5f - cy) * (y + 0.5f - cy) <= r * r, color);
        }

        public void Rect(int x0, int y0, int x1, int y1, Color32 color) {
            Fill((x, y) => x >= x0 && x <= x1 && y >= y0 && y <= y1, color);
        }

        /** Тёмный контур вокруг непрозрачных пикселей. */
        public void Outline(Color32 color) {
            var copy = (Color32[])Pixels.Clone();
            for (var y = 0; y < Size; y++) {
                for (var x = 0; x < Size; x++) {
                    if (copy[y * Size + x].a > 0) continue;
                    if (Opaque(copy, x - 1, y) || Opaque(copy, x + 1, y) || Opaque(copy, x, y - 1) ||
                        Opaque(copy, x, y + 1)) {
                        Set(x, y, color);
                    }
                }
            }
        }

        private static bool Opaque(Color32[] pixels, int x, int y) {
            return x >= 0 && y >= 0 && x < Size && y < Size && pixels[y * Size + x].a > 0;
        }
    }

    private static Color32 C(byte r, byte g, byte b) => new(r, g, b, 255);

    private static Color32[] Draw(ResourceType type) {
        var c = new Canvas();
        var outline = C(25, 20, 20);
        switch (type) {
            case ResourceType.Food: // окорок с косточкой
                c.Circle(6.5f, 9.5f, 5f, C(170, 70, 45));
                c.Circle(5.5f, 10.5f, 2.5f, C(215, 110, 80));
                c.Rect(10, 3, 12, 5, C(235, 230, 215));
                c.Rect(9, 5, 10, 6, C(235, 230, 215));
                c.Circle(13f, 3f, 1.6f, C(235, 230, 215));
                c.Circle(12f, 2f, 1.4f, C(235, 230, 215));
                break;
            case ResourceType.Flint: // острый осколок
                c.Fill((x, y) => y >= 1 && y <= 14 && Mathf.Abs(x - 7.5f) <= (14 - y) * 0.45f + 1f, C(120, 125, 135));
                c.Fill((x, y) => y >= 4 && y <= 12 && x >= 6 && x <= 7 && Mathf.Abs(x - 7.5f) <= (14 - y) * 0.45f,
                    C(185, 190, 200));
                break;
            case ResourceType.Bronze: // слиток
                c.Fill((x, y) => y >= 4 && y <= 10 && x >= 2 + (y - 4) / 3 && x <= 13 - (y - 4) / 3, C(190, 115, 50));
                c.Rect(5, 10, 10, 11, C(235, 165, 85));
                break;
            case ResourceType.Iron: // слиток
                c.Fill((x, y) => y >= 4 && y <= 10 && x >= 2 + (y - 4) / 3 && x <= 13 - (y - 4) / 3, C(110, 120, 135));
                c.Rect(5, 10, 10, 11, C(170, 180, 195));
                break;
            case ResourceType.Saltpeter: // кристаллы
                c.Fill((x, y) => y >= 2 && y <= 11 && Mathf.Abs(x - 5.5f) <= 2f - Mathf.Max(0, y - 8) * 0.6f, C(225, 225, 235));
                c.Fill((x, y) => y >= 2 && y <= 13 && Mathf.Abs(x - 9.5f) <= 2.2f - Mathf.Max(0, y - 9) * 0.6f, C(245, 245, 250));
                c.Rect(2, 1, 13, 2, C(200, 200, 210));
                break;
            case ResourceType.Coal: // кусок угля
                c.Circle(7.5f, 7f, 5.5f, C(45, 45, 50));
                c.Circle(9.5f, 9.5f, 2f, C(85, 85, 95));
                c.Set(5, 5, C(85, 85, 95));
                break;
            case ResourceType.Oil: // капля
                c.Circle(7.5f, 5.5f, 4.5f, C(30, 30, 40));
                c.Fill((x, y) => y >= 6 && y <= 14 && Mathf.Abs(x + 0.5f - 7.5f) <= (14.5f - y) * 0.55f, C(30, 30, 40));
                c.Circle(6f, 6f, 1.3f, C(110, 100, 150));
                break;
            case ResourceType.Uranium: // светящаяся капсула
                c.Circle(7.5f, 7.5f, 6f, C(70, 200, 60));
                c.Circle(7.5f, 7.5f, 3.5f, C(160, 255, 120));
                c.Circle(7.5f, 7.5f, 1.5f, C(40, 90, 30));
                break;
            case ResourceType.Microchips: // чип с ножками
                for (var i = 3; i <= 12; i += 3) {
                    c.Rect(i, 1, i, 14, C(200, 200, 205));
                }

                c.Rect(2, 3, 13, 12, C(40, 110, 70));
                c.Rect(5, 6, 10, 9, C(25, 25, 30));
                break;
        }

        c.Outline(outline);
        return c.Pixels;
    }
}
