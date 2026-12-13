using UnityEngine;
using UnityEngine.SceneManagement;

// Ultra güç pilleri: yanardağ yolunda Kanzi'nin sandığından çıkar (CinematicIntro.ChestScene) ve
// boss bölümünde iki kahramanı kalıcı olarak güçlendirir: daha yükseğe zıplar, daha hızlı koşar,
// mıknatıs enerjileri daha uzun dayanır. Sahnede elle bir şey yapmak gerekmez.
public static class UltraPower
{
    public const float JumpBoost = 1.3f;    // zıplama yüksekliği ~1,7 katı
    public const float SpeedBoost = 1.15f;
    public const float EnergyBoost = 1.3f;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        SceneManager.sceneLoaded += (s, m) => Apply(s);
        Apply(SceneManager.GetActiveScene());
    }

    static void Apply(Scene s)
    {
        if (!s.name.ToUpperInvariant().Contains("BOSS")) return;
        foreach (var p in Object.FindObjectsByType<Player>(FindObjectsSortMode.None))
        {
            if (p.GetComponent<UltraAura>() != null) continue; // bir kez
            p.jumpPower *= JumpBoost;
            p.maxSpeed *= SpeedBoost;
            var e = p.GetComponent<MagnetEnergy>();
            if (e != null) e.maxSeconds *= EnergyBoost;
            p.gameObject.AddComponent<UltraAura>();
        }
    }
}

// Güçlenmiş kahramanın ayağından ara sıra altın kıvılcım çıkar; bölüm başında kısa bir bilgi yazısı görünür.
public class UltraAura : MonoBehaviour
{
    SpriteRenderer sr; Player player; float next, born;

    void Start() { sr = GetComponent<SpriteRenderer>(); player = GetComponent<Player>(); born = Time.time; }

    void Update()
    {
        if (sr == null || !sr.enabled || Time.time < next) return;
        next = Time.time + Random.Range(0.25f, 0.5f);
        Vector3 at = new Vector3(sr.bounds.center.x + Random.Range(-0.4f, 0.4f), sr.bounds.min.y + 0.15f, 0f);
        PixelArt.Sparks(at, sr, new Color32(255, 220, 90, 255), 1, 1.2f, 1.4f, 0.4f);
    }

    void OnGUI()
    {
        if (player == null || !player.isPlayerOne || Event.current.type != EventType.Repaint) return;
        float t = Time.time - born;
        if (t < 1.2f || t > 7f || PixelUI.ModalOpen || ScreenFader.Busy) return;
        float a = Mathf.Clamp01((t - 1.2f) / 0.4f) * Mathf.Clamp01((7f - t) / 0.6f);
        PixelUI.Begin();
        GUI.color = new Color(1f, 1f, 1f, a);
        PixelUI.Text(new Rect(0, 300, 1920, 36), "ULTRA POWER", 5f, PixelUI.Gold);
        PixelUI.Text(new Rect(0, 350, 1920, 24), "HIGHER JUMP   FASTER   MORE MAGNET ENERGY", 2.5f, PixelUI.Cream);
        PixelUI.End();
    }
}
