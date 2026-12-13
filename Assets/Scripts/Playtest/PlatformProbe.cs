using System.IO;
using System.Linq;
using System.Text;
using UnityEngine;

// Manyetik platform sondası (ikiye bölme): oyuncu platformda dururken sırayla bileşenleri kapatır,
// her adımda oyuncunun yükseklik oynamasını ölçer. Yalnızca BOND_PROBE=1 ile çalışır.
public class PlatformProbe : MonoBehaviour
{
    Player p1; Rigidbody2D r1; MagneticObject plat; Rigidbody2D prb;
    int frame, step = -1; StringBuilder sb = new StringBuilder();
    float min, max; const int N = 120;
    string[] names = { "taban", "carryPlayers=false", "carry=true, MagneticObject kapalı", "MagneticObject yeniden açık", "useFullKinematicContacts=false", "oyuncu platformun 3 birim üstünden bırakıldı (taban ayarlar)", "platform sağa itildi (hız 4): oyuncu taşınıyor mu" };
    float px0, plx0;
    StringBuilder tr = new StringBuilder();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        if (System.Environment.GetEnvironmentVariable("BOND_PROBE") != "1") return;
        new GameObject("PlatformProbe").AddComponent<PlatformProbe>();
    }

    void Start()
    {
        Time.captureDeltaTime = 0.02f; Application.runInBackground = true;
        p1 = Player.FindInScene(true); r1 = p1.GetComponent<Rigidbody2D>();
        foreach (var m in FindObjectsByType<MagneticObject>(FindObjectsSortMode.None)) if (m.CompareTag("Ground")) plat = m;
        prb = plat.GetComponent<Rigidbody2D>();
        sb.AppendLine("platform betikleri: " + string.Join(",", plat.GetComponentsInChildren<MonoBehaviour>().Select(c => c.GetType().Name)));
        sb.AppendLine("platform collider'ları: " + string.Join(" | ", plat.GetComponentsInChildren<Collider2D>().Select(c => c.name + ":" + c.GetType().Name + (c.isTrigger ? ":trig" : ":katı") + " y" + c.bounds.min.y.ToString("0.00") + ".." + c.bounds.max.y.ToString("0.00"))));
        sb.AppendLine("oyuncu betikleri: " + string.Join(",", p1.GetComponentsInChildren<MonoBehaviour>().Select(c => c.GetType().Name)) + " | rb interp " + r1.interpolation + " collisionDetection " + r1.collisionDetectionMode + " gravity " + r1.gravityScale);
        sb.AppendLine("platform rb: type " + prb.bodyType + " interp " + prb.interpolation + " fullKinematic " + prb.useFullKinematicContacts + " simulated " + prb.simulated);
    }

    float Top()
    {
        float t = float.MinValue;
        foreach (var c in plat.GetComponentsInChildren<Collider2D>()) if (!c.isTrigger) t = Mathf.Max(t, c.bounds.max.y);
        return t;
    }

    void Update()
    {
        if (plat == null) return;
        if (frame % N == 0)
        {
            if (step >= 0) sb.AppendLine("   iz: " + tr);
            if (step >= 0) sb.AppendLine(names[step] + ": oynama " + (max - min).ToString("0.000") + " (y " + min.ToString("0.000") + ".." + max.ToString("0.000") + ")");
            step++;
            if (step >= names.Length) { File.WriteAllText(System.Environment.GetEnvironmentVariable("BOND_PROBE_OUT") ?? "probe.txt", sb.ToString()); plat = null;
#if UNITY_EDITOR
                UnityEditor.EditorApplication.Exit(0);
#endif
                return; }
            switch (step)
            {
                case 1: plat.carryPlayers = false; break;
                case 2: plat.carryPlayers = true; plat.enabled = false; break;
                case 3: plat.enabled = true; break;
                case 4: prb.useFullKinematicContacts = false; break;
                case 5: prb.useFullKinematicContacts = true; break;
                case 6: break;
            }
            tr.Length = 0;
            r1.position = new Vector2(prb.position.x, Top() + (step == 5 ? 3f : 1.3f)); r1.linearVelocity = Vector2.zero;
            min = float.MaxValue; max = float.MinValue;
        }
        if (frame % N < 70 && frame % 2 == 0) tr.Append(r1.position.y.ToString("0.00") + (r1.IsAwake() ? "" : "z") + (p1.IsGrounded ? "g " : "a "));
        if (step == 6 && frame % N == 40)
        {
            px0 = r1.position.x; plx0 = prb.position.x;
            typeof(MagneticObject).GetField("magneticVelocity", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).SetValue(plat, new Vector2(4f, 0f));
        }
        if (step == 6 && frame % N == N - 1) sb.AppendLine("   taşıma: platform x " + (prb.position.x - plx0).ToString("0.00") + " kaydı, oyuncu x " + (r1.position.x - px0).ToString("0.00") + " kaydı, oyuncu yerde=" + p1.IsGrounded);
        if (frame % N > 50) { min = Mathf.Min(min, r1.position.y); max = Mathf.Max(max, r1.position.y); }
        frame++;
    }
}
