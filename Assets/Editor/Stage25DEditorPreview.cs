using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

// Oyunu başlatmadan da 2.5D: editörde Game penceresi oyundaki gibi perspektif ve derinlikli çizilir.
//  - Stage25D / StageDepth'in oyun başındaki (Awake) hesabının aynısını yapar.
//  - Değişiklikler SADECE Game penceresi çizilirken uygulanır ve çizim biter bitmez geri alınır:
//    sahne dosyasına, Undo geçmişine ya da prefab'lara hiçbir şey yazılmaz.
//  - Scene penceresi düz kalır (level yerleştirmek kolay olsun diye).
// Aç/kapat: Tools > 2.5D > Editörde Önizleme
[InitializeOnLoad]
static class Stage25DEditorPreview
{
    const string PrefKey = "Stage25D.EditorPreview";
    const string MenuPath = "Tools/2.5D/Editörde Önizleme";

    static bool Enabled
    {
        get => EditorPrefs.GetBool(PrefKey, true);
        set => EditorPrefs.SetBool(PrefKey, value);
    }

    // Geri almak için tutulan orijinal değerler
    struct CamSave { public Camera cam; public bool ortho; public float fov, far; public Vector3 pos; }
    struct LayerSave { public Transform t; public Vector3 localPos, localScale; }
    struct LightSave { public Light2D light; public float outer, inner; }
    struct TileSave { public SpriteRenderer sr; public SpriteDrawMode mode; public Vector2 size; }

    static bool applied;
    static CamSave camSave;
    static readonly List<LayerSave> layerSaves = new List<LayerSave>();
    static readonly List<LightSave> lightSaves = new List<LightSave>();
    static readonly List<TileSave> tileSaves = new List<TileSave>();

    static Stage25DEditorPreview()
    {
        RenderPipelineManager.beginContextRendering += OnBeginContext;
        RenderPipelineManager.endContextRendering += OnEndContext;
        // Güvenlik ağı: çizim yarıda kesilse bile hiçbir şey kalıcı olmasın
        EditorSceneManager.sceneSaving += (scene, path) => Restore();
        EditorSceneManager.sceneClosing += (scene, removing) => Restore();
        EditorApplication.playModeStateChanged += _ => Restore();
        AssemblyReloadEvents.beforeAssemblyReload += Restore;
        EditorApplication.quitting += Restore;
    }

    [MenuItem(MenuPath)]
    static void Toggle()
    {
        Enabled = !Enabled;
        Restore();
        UnityEditorInternal.InternalEditorUtility.RepaintAllViews();
    }

    [MenuItem(MenuPath, true)]
    static bool ToggleValidate()
    {
        Menu.SetChecked(MenuPath, Enabled);
        return true;
    }

    static void OnBeginContext(ScriptableRenderContext context, List<Camera> cameras)
    {
        Restore(); // bir önceki çizim yarım kaldıysa
        if (!Enabled || EditorApplication.isPlayingOrWillChangePlaymode) return;
        if (UnityEditor.SceneManagement.PrefabStageUtility.GetCurrentPrefabStage() != null) return;

        Stage25D stage = null;
        foreach (var c in cameras)
        {
            if (c == null || c.cameraType != CameraType.Game) continue; // Scene penceresi düz kalsın
            var s = c.GetComponent<Stage25D>();
            if (s != null && s.enabled && s.gameObject.activeInHierarchy) { stage = s; break; }
        }
        if (stage == null) return;

        try { Apply(stage); }
        catch (System.Exception e) { Restore(); Debug.LogException(e); }
    }

    static void OnEndContext(ScriptableRenderContext context, List<Camera> cameras) => Restore();

    // Stage25D.Init + StageDepth.Awake'in edit modundaki karşılığı
    static void Apply(Stage25D stage)
    {
        var cam = stage.GetComponent<Camera>();
        var follow = stage.GetComponent<CameraFollow2P>();
        float halfHeight = follow != null && follow.baseSize > 0f ? follow.baseSize : cam.orthographicSize;
        float refDist = halfHeight / Mathf.Tan(stage.fieldOfView * 0.5f * Mathf.Deg2Rad);

        camSave = new CamSave { cam = cam, ortho = cam.orthographic, fov = cam.fieldOfView, far = cam.farClipPlane, pos = cam.transform.position };
        applied = true;

        cam.orthographic = false;
        cam.fieldOfView = stage.fieldOfView;
        if (cam.farClipPlane < stage.farClip) cam.farClipPlane = stage.farClip;
        var c = cam.transform.position;
        c.z = -refDist;
        cam.transform.position = c;

        // Ebeveynler önce (iç içe StageDepth varsa oyundaki gibi dünyadaki yerine göre hesaplansın)
        var depths = new List<StageDepth>(Object.FindObjectsByType<StageDepth>(FindObjectsInactive.Exclude, FindObjectsSortMode.None));
        depths.Sort((a, b) => Depth(a.transform).CompareTo(Depth(b.transform)));
        foreach (var sd in depths) ApplyLayer(sd, c, refDist);
    }

    static int Depth(Transform t) { int d = 0; while (t.parent != null) { t = t.parent; d++; } return d; }

    static void ApplyLayer(StageDepth sd, Vector3 c, float refDist)
    {
        var t = sd.transform;
        float depth = sd.depth;
        bool lockToCamera = sd.lockToCamera;
        bool repeatX = sd.repeatX;

        var parallax = sd.GetComponent<ParallaxLayer>();
        if (parallax != null && sd.matchParallax)
        {
            float f = parallax.followX;
            if (f >= 0.999f) lockToCamera = true;
            else depth = refDist * f / (1f - f);
            repeatX = parallax.repeatX;
        }

        float s = (refDist + depth) / refDist;
        Vector3 p = t.position;
        layerSaves.Add(new LayerSave { t = t, localPos = t.localPosition, localScale = t.localScale });

        if (parallax != null || lockToCamera)
        {
            t.position = new Vector3(c.x + (p.x - c.x) * s, c.y + (p.y - c.y) * s, depth);
        }
        else
        {
            float cx = p.x;
            var rends = t.GetComponentsInChildren<Renderer>();
            if (rends.Length > 0)
            {
                Bounds b = rends[0].bounds;
                for (int i = 1; i < rends.Length; i++) b.Encapsulate(rends[i].bounds);
                cx = b.center.x;
            }
            t.position = new Vector3(cx - (cx - p.x) * s, c.y + (p.y - c.y) * s, depth);
        }
        t.localScale = t.localScale * s;

        foreach (var l in t.GetComponentsInChildren<Light2D>(true))
        {
            if (l.lightType != Light2D.LightType.Point) continue;
            lightSaves.Add(new LightSave { light = l, outer = l.pointLightOuterRadius, inner = l.pointLightInnerRadius });
            l.pointLightOuterRadius *= s;
            l.pointLightInnerRadius *= s;
        }

        var sr = t.GetComponent<SpriteRenderer>();
        if (repeatX && sr != null && sr.sprite != null)
        {
            tileSaves.Add(new TileSave { sr = sr, mode = sr.drawMode, size = sr.size });
            float w = sr.sprite.bounds.size.x;
            sr.drawMode = SpriteDrawMode.Tiled;
            sr.size = new Vector2(w * 3f, sr.sprite.bounds.size.y);
        }
    }

    static void Restore()
    {
        if (!applied) return;
        applied = false;

        for (int i = tileSaves.Count - 1; i >= 0; i--)
        {
            var ts = tileSaves[i];
            if (ts.sr == null) continue;
            ts.sr.drawMode = ts.mode;
            ts.sr.size = ts.size;
        }
        for (int i = lightSaves.Count - 1; i >= 0; i--)
        {
            var ls = lightSaves[i];
            if (ls.light == null) continue;
            ls.light.pointLightOuterRadius = ls.outer;
            ls.light.pointLightInnerRadius = ls.inner;
        }
        for (int i = layerSaves.Count - 1; i >= 0; i--)
        {
            var s = layerSaves[i];
            if (s.t == null) continue;
            s.t.localPosition = s.localPos;
            s.t.localScale = s.localScale;
        }
        if (camSave.cam != null)
        {
            camSave.cam.orthographic = camSave.ortho;
            camSave.cam.fieldOfView = camSave.fov;
            camSave.cam.farClipPlane = camSave.far;
            camSave.cam.transform.position = camSave.pos;
        }

        tileSaves.Clear();
        lightSaves.Clear();
        layerSaves.Clear();
        camSave = default;
    }
}
