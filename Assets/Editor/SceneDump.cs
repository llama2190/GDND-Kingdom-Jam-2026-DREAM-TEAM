using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Sahne dökümü: her objenin yolu, konumu, ölçeği, prefabı, collider boyutu ve bileşenleri (bölüm tasarımı/inceleme için).
// Kullanım (batch): -executeMethod SceneDump.Batch   ortam: BOND_DUMP_SCENES=Level4;Level5  BOND_DUMP_OUT=klasör
public static class SceneDump
{
    public static void Batch()
    {
        string scenes = System.Environment.GetEnvironmentVariable("BOND_DUMP_SCENES") ?? "Level4;Level5";
        string outDir = System.Environment.GetEnvironmentVariable("BOND_DUMP_OUT") ?? "SceneDumps";
        Directory.CreateDirectory(outDir);
        foreach (var n in scenes.Split(';'))
        {
            var sc = EditorSceneManager.OpenScene("Assets/Scenes/" + n + ".unity", OpenSceneMode.Single);
            var sb = new StringBuilder();
            foreach (var root in sc.GetRootGameObjects().OrderBy(g => g.transform.position.x)) Dump(root.transform, "", sb);
            File.WriteAllText(Path.Combine(outDir, n + ".txt"), sb.ToString());
        }
        EditorApplication.Exit(0);
    }

    static void Dump(Transform t, string indent, StringBuilder sb)
    {
        var go = t.gameObject;
        var src = PrefabUtility.GetCorrespondingObjectFromSource(go);
        string prefab = src != null && PrefabUtility.IsAnyPrefabInstanceRoot(go) ? " prefab=" + Path.GetFileNameWithoutExtension(AssetDatabase.GetAssetPath(src)) : "";
        var comps = go.GetComponents<Component>().Where(c => c != null && !(c is Transform)).Select(c => c.GetType().Name);
        string col = "";
        foreach (var c in go.GetComponents<Collider2D>())
            col += " col[" + c.GetType().Name.Replace("Collider2D", "") + (c.isTrigger ? ",trig" : "") + " min(" + c.bounds.min.x.ToString("0.0") + "," + c.bounds.min.y.ToString("0.0") + ") max(" + c.bounds.max.x.ToString("0.0") + "," + c.bounds.max.y.ToString("0.0") + ")]";
        var sr = go.GetComponent<SpriteRenderer>();
        string spr = sr != null ? " spr=" + (sr.sprite ? sr.sprite.name : "-") + " size(" + sr.bounds.size.x.ToString("0.0") + "x" + sr.bounds.size.y.ToString("0.0") + ") layer=" + sr.sortingLayerName + ":" + sr.sortingOrder : "";
        sb.AppendLine(indent + go.name + (go.activeSelf ? "" : " [OFF]") + " pos(" + t.position.x.ToString("0.00") + "," + t.position.y.ToString("0.00") + "," + t.position.z.ToString("0.0") + ") scale(" + t.lossyScale.x.ToString("0.00") + "," + t.lossyScale.y.ToString("0.00") + ")" + (go.tag != "Untagged" ? " tag=" + go.tag : "") + " L=" + LayerMask.LayerToName(go.layer) + prefab + spr + col + " {" + string.Join(",", comps) + "}");
        if (indent.Length < 8) foreach (Transform ch in t) Dump(ch, indent + "  ", sb);
    }
}
