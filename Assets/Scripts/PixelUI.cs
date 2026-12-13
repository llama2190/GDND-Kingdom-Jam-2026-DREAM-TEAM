using System.Collections.Generic;
using UnityEngine;

// Oyunun ortak piksel arayüzü (menüler, ipuçları, can barı, pil sayacı).
//  - 5x7 piksel yazı tipi (büyük harf; küçük harfler büyüğe çevrilir), <color=#rrggbb> etiketini tanır
//  - Taş buton: başlık ekranındaki PLAY / QUIT butonlarının görünümü
//  - Çerçeveli panel: sol yarısı kırmızı, sağ yarısı mavi şeritli, köşeleri altın çivili
// Hepsi OnGUI içinde, 1920x1080 tasarım alanında çizilir (PixelUI.Begin / End).
public static class PixelUI
{
    public static readonly Color Red = new Color32(232, 72, 60, 255), Blue = new Color32(60, 150, 240, 255),
        Gold = new Color32(255, 214, 90, 255), Ink = new Color32(22, 18, 30, 255), Cream = new Color32(246, 240, 222, 255),
        Navy = new Color32(30, 28, 52, 255), Stone = new Color32(138, 138, 146, 255), StoneLight = new Color32(186, 186, 194, 255),
        StoneDark = new Color32(88, 88, 98, 255), Muted = new Color32(170, 174, 190, 255);

    const int CellW = 6, CellH = 8, Cols = 16;
    static Texture2D atlas;
    static readonly Dictionary<char, int> index = new Dictionary<char, int>();
    static Matrix4x4 saved;

    static readonly string[] Glyphs = {
        "A.###./#...#/#...#/#####/#...#/#...#/#...#", "B####./#...#/#...#/####./#...#/#...#/####.",
        "C.####/#..../#..../#..../#..../#..../.####", "D####./#...#/#...#/#...#/#...#/#...#/####.",
        "E#####/#..../#..../####./#..../#..../#####", "F#####/#..../#..../####./#..../#..../#....",
        "G.####/#..../#..../#.###/#...#/#...#/.###.", "H#...#/#...#/#...#/#####/#...#/#...#/#...#",
        "I#####/..#../..#../..#../..#../..#../#####", "J..###/...#./...#./...#./...#./#..#./.##..",
        "K#...#/#..#./#.#../##.../#.#../#..#./#...#", "L#..../#..../#..../#..../#..../#..../#####",
        "M#...#/##.##/#.#.#/#.#.#/#...#/#...#/#...#", "N#...#/##..#/#.#.#/#.#.#/#..##/#...#/#...#",
        "O.###./#...#/#...#/#...#/#...#/#...#/.###.", "P####./#...#/#...#/####./#..../#..../#....",
        "Q.###./#...#/#...#/#...#/#.#.#/#..#./.##.#", "R####./#...#/#...#/####./#.#../#..#./#...#",
        "S.####/#..../#..../.###./....#/....#/####.", "T#####/..#../..#../..#../..#../..#../..#..",
        "U#...#/#...#/#...#/#...#/#...#/#...#/.###.", "V#...#/#...#/#...#/#...#/.#.#./.#.#./..#..",
        "W#...#/#...#/#...#/#.#.#/#.#.#/##.##/#...#", "X#...#/#...#/.#.#./..#../.#.#./#...#/#...#",
        "Y#...#/#...#/.#.#./..#../..#../..#../..#..", "Z#####/....#/...#./..#../.#.../#..../#####",
        "0.###./#...#/#..##/#.#.#/##..#/#...#/.###.", "1..#../.##../..#../..#../..#../..#../.###.",
        "2.###./#...#/....#/...#./..#../.#.../#####", "3####./....#/....#/.###./....#/....#/####.",
        "4...#./..##./.#.#./#..#./#####/...#./...#.", "5#####/#..../####./....#/....#/#...#/.###.",
        "6.###./#..../#..../####./#...#/#...#/.###.", "7#####/....#/...#./..#../..#../..#../..#..",
        "8.###./#...#/#...#/.###./#...#/#...#/.###.", "9.###./#...#/#...#/.####/....#/....#/.###.",
        "....../...../...../...../...../.##../.##..", ",...../...../...../...../.##../.##../.#...",
        ":...../.##../.##../...../.##../.##../.....", "!..#../..#../..#../..#../..#../...../..#..",
        "?.###./#...#/....#/...#./..#../...../..#..", "'..#../..#../...../...../...../...../.....",
        "-...../...../...../#####/...../...../.....", "/....#/....#/...#./..#../.#.../#..../#....",
        "(...#./..#../.#.../.#.../.#.../..#../...#.", ").#.../..#../...#./...#./...#./..#../.#...",
        "[.###./.#.../.#.../.#.../.#.../.#.../.###.", "].###./...#./...#./...#./...#./...#./.###.",
        "+...../..#../..#../#####/..#../..#../.....", "<...#./..#../.#.../#..../.#.../..#../...#.",
        ">.#.../..#../...#./....#/...#./..#../.#...", "%##..#/##..#/...#./..#../.#.../#..##/#..##",
        "=...../...../#####/...../#####/...../.....", "^..#../.###./#.#.#/..#../..#../..#../..#..",
        "_..#../..#../..#../..#../#.#.#/.###./..#..",
    };

    static void Build()
    {
        if (atlas != null) return;
        int rows = (Glyphs.Length + Cols - 1) / Cols;
        atlas = new Texture2D(Cols * CellW, rows * CellH, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
        var clear = new Color32[atlas.width * atlas.height];
        atlas.SetPixels32(clear);
        index.Clear();
        for (int g = 0; g < Glyphs.Length; g++)
        {
            index[Glyphs[g][0]] = g;
            var lines = Glyphs[g].Substring(1).Split('/');
            int ox = (g % Cols) * CellW, oy = atlas.height - (g / Cols + 1) * CellH;
            for (int y = 0; y < 7; y++)
                for (int x = 0; x < 5; x++)
                    if (lines[y][x] == '#') atlas.SetPixel(ox + x, oy + (CellH - 1 - y), Color.white);
        }
        atlas.Apply();
    }

    // ---- tasarım alanı ----
    public static void Begin()
    {
        saved = GUI.matrix;
        float k = Mathf.Min(Screen.width / 1920f, Screen.height / 1080f);
        GUI.matrix = Matrix4x4.TRS(new Vector3((Screen.width - 1920f * k) * 0.5f, (Screen.height - 1080f * k) * 0.5f, 0f), Quaternion.identity, new Vector3(k, k, 1f));
    }

    public static void End() { GUI.matrix = saved; GUI.color = Color.white; }

    public static void Fill(Rect r, Color c)
    {
        var old = GUI.color; GUI.color = new Color(c.r, c.g, c.b, c.a * old.a); GUI.DrawTexture(r, Texture2D.whiteTexture); GUI.color = old;
    }

    // Tam ekran bir menü açıkken (duraklatma, kontrol seçimi, bitiş) oyun içi göstergeler çizilmesin diye
    public static int ModalFrame = -10;
    public static bool ModalOpen { get { int d = Time.frameCount - ModalFrame; return d >= 0 && d <= 1; } }
    public static void Dim(float a) { ModalFrame = Time.frameCount; Fill(new Rect(-4000, -4000, 9920, 9080), new Color(0.04f, 0.03f, 0.08f, a)); }

    // ---- yazı ----
    struct Run { public string text; public Color color; public bool tinted; }

    static List<Run> Parse(string s)
    {
        var runs = new List<Run>();
        var sb = new System.Text.StringBuilder();
        Color cur = Color.white; bool tinted = false;
        for (int i = 0; i < s.Length; i++)
        {
            if (s[i] == '<')
            {
                int e = s.IndexOf('>', i);
                if (e > i)
                {
                    string tag = s.Substring(i + 1, e - i - 1);
                    bool known = tag.StartsWith("color=") || tag == "/color" || tag.StartsWith("size=") || tag == "/size" || tag == "b" || tag == "/b";
                    if (known)
                    {
                        if (sb.Length > 0) { runs.Add(new Run { text = sb.ToString(), color = cur, tinted = tinted }); sb.Length = 0; }
                        if (tag.StartsWith("color=")) { tinted = ColorUtility.TryParseHtmlString(tag.Substring(6), out cur); }
                        else if (tag == "/color") tinted = false;
                        i = e;
                        continue;
                    }
                }
            }
            sb.Append(char.ToUpperInvariant(s[i]));
        }
        if (sb.Length > 0) runs.Add(new Run { text = sb.ToString(), color = cur, tinted = tinted });
        return runs;
    }

    public static float Width(string s, float px)
    {
        int n = 0;
        foreach (var r in Parse(s)) n += r.text.Length;
        return Mathf.Max(0f, n * CellW * px - px);
    }

    // px: bir yazı pikselinin tasarım alanındaki boyu (ör. 4 -> harf 28 birim yüksek). anchor: -1 sol, 0 orta, 1 sağ
    public static void Text(Rect r, string s, float px, Color color, int anchor = 0, bool shadow = true)
    {
        if (string.IsNullOrEmpty(s)) return;
        Build();
        var runs = Parse(s);
        int n = 0; foreach (var run in runs) n += run.text.Length;
        float w = n * CellW * px - px;
        float x0 = anchor < 0 ? r.x : anchor > 0 ? r.xMax - w : r.x + (r.width - w) * 0.5f;
        float y0 = r.y + (r.height - 7 * px) * 0.5f;
        x0 = Mathf.Round(x0); y0 = Mathf.Round(y0);
        float baseA = GUI.color.a;
        for (int pass = shadow ? 0 : 1; pass < 2; pass++)
        {
            float x = x0 + (pass == 0 ? px : 0f), y = y0 + (pass == 0 ? px : 0f);
            foreach (var run in runs)
            {
                Color c = pass == 0 ? new Color(0f, 0f, 0f, 0.75f * color.a) : (run.tinted ? new Color(run.color.r, run.color.g, run.color.b, color.a) : color);
                GUI.color = new Color(c.r, c.g, c.b, c.a * baseA);
                foreach (char ch in run.text)
                {
                    if (index.TryGetValue(ch, out int g))
                    {
                        var uv = new Rect((g % Cols) * CellW / (float)atlas.width, 1f - (g / Cols + 1) * CellH / (float)atlas.height, CellW / (float)atlas.width, CellH / (float)atlas.height);
                        GUI.DrawTextureWithTexCoords(new Rect(x, y - px, CellW * px, CellH * px), atlas, uv);
                    }
                    x += CellW * px;
                }
            }
        }
        GUI.color = new Color(1f, 1f, 1f, baseA);
    }

    // ---- taş buton (başlık ekranındaki PLAY / QUIT gibi) ----
    public static void StoneButton(Rect r, string label, bool selected, float px = 4f, float u = 4f)
    {
        Fill(new Rect(r.x - u, r.y - u, r.width + 2 * u, r.height + 2 * u), selected ? Gold : Ink);
        Fill(r, Ink);
        var inner = new Rect(r.x + u, r.y + u, r.width - 2 * u, r.height - 2 * u);
        Fill(inner, selected ? StoneLight : Stone);
        Fill(new Rect(inner.x, inner.y, inner.width, u), selected ? Color.white : StoneLight);          // üst ışık
        Fill(new Rect(inner.x, inner.y, u, inner.height), selected ? Color.white : StoneLight);
        Fill(new Rect(inner.x, inner.yMax - u, inner.width, u), StoneDark);                               // alt gölge
        Fill(new Rect(inner.xMax - u, inner.y, u, inner.height), StoneDark);
        // taş dokusu: birkaç çentik
        Fill(new Rect(inner.x + inner.width * 0.12f, inner.y + inner.height * 0.3f, u * 3, u), StoneDark * new Color(1, 1, 1, 0.35f));
        Fill(new Rect(inner.x + inner.width * 0.8f, inner.y + inner.height * 0.62f, u * 4, u), StoneDark * new Color(1, 1, 1, 0.35f));
        Fill(new Rect(inner.x + inner.width * 0.55f, inner.y + inner.height * 0.18f, u * 2, u), StoneDark * new Color(1, 1, 1, 0.25f));
        // kabartma yazı
        Text(new Rect(r.x, r.y + px * 0.5f, r.width, r.height), label, px, new Color(1f, 1f, 1f, 0.55f), 0, false);
        Text(r, label, px, selected ? Ink : new Color32(52, 50, 62, 255), 0, false);
        if (selected)
        {
            // iki yanda mıknatıs renklerinde işaret
            Fill(new Rect(r.x - u * 5, r.y + r.height * 0.5f - u * 1.5f, u * 3, u * 3), Red);
            Fill(new Rect(r.xMax + u * 2, r.y + r.height * 0.5f - u * 1.5f, u * 3, u * 3), Blue);
        }
    }

    // ---- çerçeveli panel: sol kırmızı, sağ mavi ----
    public static void Frame(Rect r, float u = 4f, float fillAlpha = 0.94f)
    {
        float half = Mathf.Round(r.width * 0.5f);
        Fill(new Rect(r.x - u, r.y - u, r.width + 2 * u, r.height + 2 * u), Ink);                        // dış kontur
        Fill(new Rect(r.x, r.y, half, r.height), Red);                                                    // renkli şerit
        Fill(new Rect(r.x + half, r.y, r.width - half, r.height), Blue);
        Fill(new Rect(r.x, r.y, half, u), Color.Lerp(Red, Color.white, 0.35f));                           // şerit üst ışığı
        Fill(new Rect(r.x + half, r.y, r.width - half, u), Color.Lerp(Blue, Color.white, 0.35f));
        Fill(new Rect(r.x + 3 * u, r.y + 3 * u, r.width - 6 * u, r.height - 6 * u), Ink);                // iç kontur
        Fill(new Rect(r.x + 4 * u, r.y + 4 * u, r.width - 8 * u, r.height - 8 * u), new Color(Navy.r, Navy.g, Navy.b, fillAlpha));
        // köşe çivileri
        foreach (var c in new[] { new Vector2(r.x, r.y), new Vector2(r.xMax - 5 * u, r.y), new Vector2(r.x, r.yMax - 5 * u), new Vector2(r.xMax - 5 * u, r.yMax - 5 * u) })
        {
            Fill(new Rect(c.x - u, c.y - u, 7 * u, 7 * u), Ink);
            Fill(new Rect(c.x, c.y, 5 * u, 5 * u), Gold);
            Fill(new Rect(c.x + u, c.y + u, 2 * u, 2 * u), Color.white);
            Fill(new Rect(c.x + 3 * u, c.y + 3 * u, 2 * u, 2 * u), new Color32(190, 140, 40, 255));
        }
        // üst ortada bağ düğümü: kırmızı ile mavinin birleştiği yerde altın elmas
        float cx = r.x + half, cy = r.y + 1.5f * u;
        for (int i = 0; i < 4; i++)
        {
            float w = (4 - i) * 2 * u;
            Fill(new Rect(cx - w * 0.5f - u, cy - (i + 1) * u - u, w + 2 * u, u), Ink);
            Fill(new Rect(cx - w * 0.5f - u, cy + i * u + u, w + 2 * u, u), Ink);
        }
        for (int i = 0; i < 4; i++)
        {
            float w = (4 - i) * 2 * u;
            Fill(new Rect(cx - w * 0.5f, cy - (i + 1) * u, w, u), Gold);
            Fill(new Rect(cx - w * 0.5f, cy + i * u, w, u), i == 0 ? Gold : new Color32(190, 140, 40, 255));
        }
    }
}
