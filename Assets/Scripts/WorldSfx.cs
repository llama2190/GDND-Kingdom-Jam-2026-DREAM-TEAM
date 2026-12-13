using System.Collections.Generic;
using UnityEngine;

// Dünyadaki bir noktadan gelen efekt sesleri: yalnızca kameraya yakınsa çalar, uzaklaştıkça kısılır.
// (Sfx 2D çalar; ekranda olmayan taret ya da lazer duyulmasın diye mesafe burada süzülür.)
public static class WorldSfx
{
    const float RangeX = 17f, RangeY = 11f;
    static readonly Dictionary<int, bool> laserOn = new Dictionary<int, bool>();
    static float nextGrunt;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { laserOn.Clear(); nextGrunt = 0f; }

    // 0: duyulmaz, 1: tam yakın
    static float Near(Vector3 pos)
    {
        var cam = Camera.main;
        if (cam == null) return 0f;
        Vector3 c = cam.transform.position;
        float dx = Mathf.Abs(pos.x - c.x) / RangeX, dy = Mathf.Abs(pos.y - c.y) / RangeY;
        float d = Mathf.Max(dx, dy);
        return d >= 1f ? 0f : Mathf.Clamp01((1f - d) * 2.5f);
    }

    public static void At(string clip, Vector3 pos, float volume = 0.6f, float pitchJitter = 0.06f)
    {
        float n = Near(pos);
        if (n <= 0f) return;
        Sfx.Play(clip, volume * n, 1f + Random.Range(-pitchJitter, pitchJitter));
    }

    // Lazer her karede çağırır: açıldığı an cızırtı, açık kaldıkça hafif uğultu
    public static void Laser(Object laser, bool on, Vector3 pos)
    {
        int id = laser.GetInstanceID();
        laserOn.TryGetValue(id, out bool was);
        laserOn[id] = on;
        if (!on || Time.timeScale <= 0f) return;
        float n = Near(pos);
        if (n <= 0f) return;
        if (!was && Time.timeSinceLevelLoad > 0.5f) Sfx.Play("laser_zap", 0.35f * n, 1f + Random.Range(-0.05f, 0.05f));
        Sfx.Loop("laser_hum", "laser_hum_loop", true, 0.1f);
    }

    // Lav yaratığı her karede çağırır: yakındayken arada bir homurdanır (hepsi için tek sayaç)
    public static void Grunt(Vector3 pos)
    {
        if (Time.time < nextGrunt) return;
        float n = Near(pos);
        if (n <= 0f) return;
        nextGrunt = Time.time + Random.Range(2.5f, 4.5f);
        Sfx.Play("enemy_grunt", 0.3f * n, Random.Range(0.85f, 1.1f));
    }
}
