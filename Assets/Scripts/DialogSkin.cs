using UnityEngine;
using UnityEngine.UI;

// Konuşma kutusunun süslü çerçevesi: sol yarısı kırmızı, sağ yarısı mavi şerit, altın köşe çivileri ve
// üst ortada iki rengin birleştiği altın elmas (menülerdeki PixelUI.Frame ile aynı dil).
// Sahnedeki "Dialog/Box" objesine oyun başında kendisi giydirir; sahneye dokunmak gerekmez.
public static class DialogSkin
{
    const float U = 5f; // bir çerçeve pikseli (1920x1080 tasarım alanında)

    public static void Apply(CanvasGroup dialog)
    {
        if (dialog == null) return;
        var box = dialog.transform.Find("Box") as RectTransform;
        if (box == null || box.Find("FrameOuter") != null) return;
        var bg = box.GetComponent<Image>();
        if (bg != null) bg.color = Color.clear;

        int at = 0;
        Piece(box, "FrameOuter", Vector2.zero, Vector2.one, new Vector2(-U, -U), new Vector2(U, U), PixelUI.Ink, at++);
        Piece(box, "FrameRed", Vector2.zero, new Vector2(0.5f, 1f), Vector2.zero, Vector2.zero, PixelUI.Red, at++);
        Piece(box, "FrameBlue", new Vector2(0.5f, 0f), Vector2.one, Vector2.zero, Vector2.zero, PixelUI.Blue, at++);
        Piece(box, "FrameRedLight", new Vector2(0f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -U), Vector2.zero, Color.Lerp(PixelUI.Red, Color.white, 0.35f), at++);
        Piece(box, "FrameBlueLight", new Vector2(0.5f, 1f), Vector2.one, new Vector2(0f, -U), Vector2.zero, Color.Lerp(PixelUI.Blue, Color.white, 0.35f), at++);
        Piece(box, "FrameInner", Vector2.zero, Vector2.one, new Vector2(3 * U, 3 * U), new Vector2(-3 * U, -3 * U), PixelUI.Ink, at++);
        Piece(box, "FrameFill", Vector2.zero, Vector2.one, new Vector2(4 * U, 4 * U), new Vector2(-4 * U, -4 * U), new Color(PixelUI.Navy.r, PixelUI.Navy.g, PixelUI.Navy.b, 0.96f), at++);

        // köşe çivileri
        foreach (var c in new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 1), new Vector2(1, 1) })
        {
            var pivot = c;
            Stud(box, c, pivot, 7 * U, PixelUI.Ink, new Vector2(c.x == 0 ? -U : U, c.y == 0 ? -U : U), at++);
            Stud(box, c, pivot, 5 * U, PixelUI.Gold, Vector2.zero, at++);
            Stud(box, c, pivot, 2 * U, Color.white, new Vector2(c.x == 0 ? U : -2 * U, c.y == 0 ? 2 * U : -U), at++);
        }

        // üst ortada altın elmas
        Diamond(box, 8.5f * U, PixelUI.Ink, at++);
        Diamond(box, 6f * U, PixelUI.Gold, at++);
        Diamond(box, 2.5f * U, Color.white, at++);

        // yerleşim: çerçeveye taşmasın diye kutu biraz yükselir, portre/isim/yazı içeri alınır
        box.sizeDelta = new Vector2(box.sizeDelta.x, 270f);
        var portrait = box.Find("Portrait") as RectTransform;
        if (portrait != null)
        {
            portrait.anchoredPosition = new Vector2(145f, 0f);
            portrait.sizeDelta = new Vector2(186f, 186f);
            var plate = Piece(box, "PortraitPlate", portrait.anchorMin, portrait.anchorMax, Vector2.zero, Vector2.zero, PixelUI.Gold, at++);
            plate.pivot = portrait.pivot; plate.anchoredPosition = portrait.anchoredPosition; plate.sizeDelta = new Vector2(206f, 206f);
            var inner = Piece(box, "PortraitInner", portrait.anchorMin, portrait.anchorMax, Vector2.zero, Vector2.zero, new Color32(16, 14, 30, 255), at++);
            inner.pivot = portrait.pivot; inner.anchoredPosition = portrait.anchoredPosition; inner.sizeDelta = new Vector2(196f, 196f);
        }

        // yazı: krem rengi, isim kalın
        var text = box.Find("Text") ? box.Find("Text").GetComponent<Text>() : null;
        if (text != null)
        {
            text.color = PixelUI.Cream;
            text.rectTransform.offsetMin = new Vector2(280f, 34f);
            text.rectTransform.offsetMax = new Vector2(-44f, -92f);
        }
        var name = box.Find("Name") ? box.Find("Name").GetComponent<Text>() : null;
        if (name != null)
        {
            name.fontStyle = FontStyle.Bold;
            name.rectTransform.anchoredPosition = new Vector2(480f, -60f);
        }
    }

    static RectTransform Piece(RectTransform parent, string n, Vector2 aMin, Vector2 aMax, Vector2 offMin, Vector2 offMax, Color color, int sibling)
    {
        var go = new GameObject(n, typeof(RectTransform));
        var rt = (RectTransform)go.transform;
        rt.SetParent(parent, false);
        rt.anchorMin = aMin; rt.anchorMax = aMax; rt.offsetMin = offMin; rt.offsetMax = offMax;
        var img = go.AddComponent<Image>();
        img.color = color; img.raycastTarget = false;
        rt.SetSiblingIndex(sibling);
        return rt;
    }

    static void Stud(RectTransform parent, Vector2 corner, Vector2 pivot, float size, Color color, Vector2 offset, int sibling)
    {
        var rt = Piece(parent, "Stud", corner, corner, Vector2.zero, Vector2.zero, color, sibling);
        rt.pivot = pivot; rt.sizeDelta = new Vector2(size, size); rt.anchoredPosition = offset;
    }

    static void Diamond(RectTransform parent, float size, Color color, int sibling)
    {
        var a = new Vector2(0.5f, 1f);
        var rt = Piece(parent, "Diamond", a, a, Vector2.zero, Vector2.zero, color, sibling);
        rt.pivot = new Vector2(0.5f, 0.5f); rt.sizeDelta = new Vector2(size, size);
        rt.anchoredPosition = new Vector2(0f, -1.5f * U);
        rt.localRotation = Quaternion.Euler(0f, 0f, 45f);
    }
}
