using UnityEngine;

// Konuşma animasyonu: Red ve Blue konuşurken ağız kareleri oynar.
// Kareler Resources/Talk altında durur (red_talk_0..3, blue_talk_0..3):
//   0 = kapalı, 1 = yarı açık (normal yüz), 2 = geniş açık, 3 = "o"
// Kullanım:
//   TalkAnim.Set(player, true);   // konuşmaya başla
//   TalkAnim.Set(player, false);  // sus
//   TalkAnim.Frame(isPlayerOne)   // portre gibi yerler için o anki kare
public class TalkAnim : MonoBehaviour
{
    public bool talking;
    [Tooltip("Saniyedeki ağız karesi")]
    public float fps = 11f;

    static readonly int[] Pattern = { 1, 2, 1, 0, 3, 2, 0, 1, 3, 0, 2, 1, 0 };
    static Sprite[] red, blue;

    SpriteRenderer sr;
    bool isPlayerOne;
    Vector3 baseScale;
    bool scaled;

    static Sprite[] Frames(bool playerOne)
    {
        if (red == null || red.Length == 0 || red[0] == null)
        {
            red = new Sprite[4]; blue = new Sprite[4];
            for (int i = 0; i < 4; i++)
            {
                red[i] = Resources.Load<Sprite>("Talk/red_talk_" + i);
                blue[i] = Resources.Load<Sprite>("Talk/blue_talk_" + i);
            }
        }
        return playerOne ? red : blue;
    }

    // O anki ağız karesi (portre için). Kare yoksa null döner.
    public static Sprite Frame(bool playerOne, float fps = 11f)
    {
        var f = Frames(playerOne);
        return f[Pattern[(int)(Time.unscaledTime * fps) % Pattern.Length]];
    }

    public static void Set(Player who, bool on)
    {
        if (who == null) return;
        var t = who.GetComponent<TalkAnim>();
        if (t == null)
        {
            if (!on) return;
            t = who.gameObject.AddComponent<TalkAnim>();
            t.isPlayerOne = who.isPlayerOne;
        }
        t.talking = on;
        if (!on) t.Restore();
    }

    void Awake() { sr = GetComponent<SpriteRenderer>(); }

    // PlayerCuteAnim Update'te sprite'ı seçer; konuşurken ondan sonra ağız karesini koyarız.
    void LateUpdate()
    {
        if (!talking || sr == null) return;
        var s = Frame(isPlayerOne, fps);
        if (s == null) return;
        sr.sprite = s;
        // konuşurken hafif esneme
        if (!scaled) { baseScale = transform.localScale; scaled = true; }
        float k = Mathf.Sin(Time.unscaledTime * fps * 0.9f) * 0.025f;
        transform.localScale = new Vector3(baseScale.x * (1f - k), baseScale.y * (1f + k), baseScale.z);
    }

    void Restore()
    {
        if (scaled) { transform.localScale = baseScale; scaled = false; }
    }

    void OnDisable() { Restore(); }
}
