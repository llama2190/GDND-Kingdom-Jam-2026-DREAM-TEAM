using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

// Bölüm kurucu: Level5'i Level2'de çalıştığı bilinen parçalardan kurar, Level4'ü sadeleştirir.
// Tekrar çalıştırılabilir: Level5'te kendi eklediği "L5_" objelerini silip yeniden kurar.
// Batch: -executeMethod LevelBuilder.Batch
public static class LevelBuilder
{
    public static void Batch()
    {
        try { BuildLevel5(); SimplifyLevel4(); Debug.Log("[LevelBuilder] tamam"); }
        catch (System.Exception e) { Debug.LogError("[LevelBuilder] HATA: " + e); EditorApplication.Exit(1); return; }
        EditorApplication.Exit(0);
    }

    static GameObject Root(Scene s, string name) => s.GetRootGameObjects().FirstOrDefault(g => g.name == name);

    [MenuItem("Tools/Levels/Level5'i yeniden kur")]
    public static void BuildLevel5()
    {
        var l5 = EditorSceneManager.OpenScene("Assets/Scenes/Level5.unity", OpenSceneMode.Single);
        var l2 = EditorSceneManager.OpenScene("Assets/Scenes/Level2.unity", OpenSceneMode.Additive);

        foreach (var g in l5.GetRootGameObjects().Where(g => g.name.StartsWith("L5_")).ToArray()) Object.DestroyImmediate(g);

        GameObject Copy(GameObject src, string name, Vector3 pos)
        {
            var c = Object.Instantiate(src);
            SceneManager.MoveGameObjectToScene(c, l5);
            c.name = "L5_" + name;
            c.transform.position = pos;
            return c;
        }
        GameObject Src(string name)
        {
            var g = Root(l2, name);
            if (g == null) throw new System.Exception("Level2'de '" + name + "' yok");
            return g;
        }

        // Oyuncular: solda yan yana, önlerinde güvenli boş alan
        var p1 = Root(l5, "PlayerOne"); var p2 = Root(l5, "PlayerTwo");
        if (p1 == null || p2 == null) throw new System.Exception("Level5'te oyuncular yok");
        p1.transform.position = new Vector3(-13f, p1.transform.position.y, 0f);
        p2.transform.position = new Vector3(-10.5f, p2.transform.position.y, 0f);

        var spike = Src("Spike");            // (12.63, -6.06)
        var bastard = Src("Lava Bastard");   // (0.59, -5.92)
        var crate = Src("Crate_0 (1)");      // (6.57, -6.05)
        var plank = Src("Plank");            // (23.38, -4.88) 7.7 genişlik
        var gate = Src("Gate (2)");          // (30.87, -4.60)
        var finish = Src("LevelFinish");     // (42.40, -2.20)
        float sy = spike.transform.position.y, by = bastard.transform.position.y, cy = crate.transform.position.y;

        // 1) İlk Lava Bastard: dar devriye, üstünden zıplanır
        var b1 = Copy(bastard, "LavaBastard_A", new Vector3(4f, by, 0f));
        b1.GetComponent<LavaBastard>().patrolDistance = 2f;

        // 2) İki dikenlik şerit (yaklaşık 3,3 birim), önünde ve arkasında geniş iniş alanı
        Copy(spike, "Spike_A1", new Vector3(14.5f, sy, 0f));
        Copy(spike, "Spike_A2", new Vector3(16.0f, sy, 0f));

        // 3) Sandık + ikinci şerit
        Copy(crate, "Crate_A", new Vector3(21.5f, cy, 0f));
        Copy(spike, "Spike_B1", new Vector3(27.0f, sy, 0f));
        Copy(spike, "Spike_B2", new Vector3(28.5f, sy, 0f));

        // 4) İkinci Lava Bastard
        var b2 = Copy(bastard, "LavaBastard_B", new Vector3(36.5f, by, 0f));
        b2.GetComponent<LavaBastard>().patrolDistance = 2f;

        // 5) Alçak tahta: üstüne zıplanıp geçilir (altından geçilmez), ardından son diken şeridi
        Copy(plank, "Plank_A", new Vector3(46f, plank.transform.position.y, 0f));
        Copy(spike, "Spike_C1", new Vector3(52.5f, sy, 0f));
        Copy(spike, "Spike_C2", new Vector3(54.0f, sy, 0f));

        // 6) Kapı ve bitiş (Level2'deki düzenin aynısı, 33 birim sağa)
        const float dx = 33f;
        Copy(gate, "Gate", gate.transform.position + new Vector3(dx, 0f, 0f));
        var f = Copy(finish, "LevelFinish", finish.transform.position + new Vector3(dx, 0f, 0f));
        var lf = f.GetComponent<LevelFinish>();
        lf.playerOne = p1.GetComponent<Player>();
        lf.playerTwo = p2.GetComponent<Player>();

        EditorSceneManager.MarkSceneDirty(l5);
        EditorSceneManager.SaveScene(l5);
        EditorSceneManager.CloseScene(l2, true);
    }

    [MenuItem("Tools/Levels/Level4'ü sadeleştir")]
    public static void SimplifyLevel4()
    {
        var l4 = EditorSceneManager.OpenScene("Assets/Scenes/Level4.unity", OpenSceneMode.Single);
        int removed = 0;
        // Sağ taraftaki zemin dikenleri kalkar: mıknatıstan düşen oyuncu ölmez, yerden yeniden dener
        foreach (var s in Object.FindObjectsByType<Spikes>(FindObjectsInactive.Include, FindObjectsSortMode.None).OrderByDescending(s => Depth(s.transform)).ToArray())
        {
            if (s == null || s.transform.position.x < 5.5f) continue;
            // çocukları olan kök dikeni silmek soldakileri de götürür: çocukları önce kurtar
            while (s.transform.childCount > 0) s.transform.GetChild(0).SetParent(s.transform.parent, true);
            Object.DestroyImmediate(s.gameObject); removed++;
        }
        // Lazerler kalkar: ortadaki ışın yere kadar inip yerden geçişi de kapatıyordu (bot ekran görüntüsü)
        foreach (var n in new[] { "Laser 1 (1)", "Laser 1 (2)", "Laser 1" }) { var g = Root(l4, n); if (g != null) { Object.DestroyImmediate(g); removed++; } }
        // Sondaki mıknatıs yalnızca Kırmızı'yı bitişe kaldırıyordu; Mavi aşağıda kalıyordu (bot: Kırmızı bitişte, Mavi alt tahtada).
        // Aynı mıknatıs artık iki oyuncuya da aynı şekilde etki eder.
        var endMagnet = Root(l4, "RedMagnet Variant");
        var blue = Root(l4, "PlayerTwo");
        if (endMagnet != null && blue != null)
        {
            var mo = endMagnet.GetComponent<MagneticObject>();
            Debug.Log("[LevelBuilder] Level4 son mıknatıs önce: pull1=" + mo.pullsPlayerOne + " push1=" + mo.pushesPlayerOne + " pull2=" + mo.pullsPlayerTwo + " push2=" + mo.pushesPlayerTwo);
            mo.pullsPlayerTwo = mo.pullsPlayerOne; mo.pushesPlayerTwo = mo.pushesPlayerOne;
            mo.playerTwo = blue.GetComponent<Rigidbody2D>();
            EditorUtility.SetDirty(mo); PrefabUtility.RecordPrefabInstancePropertyModifications(mo);
        }
        Debug.Log("[LevelBuilder] Level4: " + removed + " obje kaldırıldı");
        EditorSceneManager.MarkSceneDirty(l4);
        EditorSceneManager.SaveScene(l4);
    }

    static int Depth(Transform t) { int d = 0; while (t.parent != null) { d++; t = t.parent; } return d; }
}
