using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UIImage = UnityEngine.UI.Image;

// Sinematikten oyuna yumuşak geçiş: yeni sahne siyahtan açılır,
// kamera biraz uzaktan başlayıp yavaşça normal oyun kadrajına oturur.
public class GameEntryTransition : MonoBehaviour
{
    public float holdTime = 0.15f;
    public float fadeTime = 1.3f;
    public float zoomTime = 2.4f;
    public float startZoomMultiplier = 1.45f;

    UIImage black;

    public static void Begin()
    {
        var g = new GameObject("GameEntryTransition");
        DontDestroyOnLoad(g);
        g.AddComponent<GameEntryTransition>();
    }

    void Awake()
    {
        var canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 999;
        var img = new GameObject("Black", typeof(RectTransform));
        img.transform.SetParent(transform, false);
        var rt = (RectTransform)img.transform;
        rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = rt.offsetMax = Vector2.zero;
        black = img.AddComponent<UIImage>();
        black.color = Color.black;
        black.raycastTarget = false;
        SceneManager.sceneLoaded += OnLoaded;
    }

    void OnDestroy() { SceneManager.sceneLoaded -= OnLoaded; }

    void OnLoaded(Scene s, LoadSceneMode m)
    {
        SceneManager.sceneLoaded -= OnLoaded;
        StartCoroutine(Run());
    }

    IEnumerator Run()
    {
        var follow = FindFirstObjectByType<CameraFollow2P>();
        float baseSize = follow ? follow.baseSize : 0f;
        if (follow) follow.baseSize = baseSize * startZoomMultiplier;
        yield return new WaitForSeconds(holdTime);
        float t = 0f, total = Mathf.Max(fadeTime, zoomTime);
        while (t < total)
        {
            t += Time.deltaTime;
            black.color = new Color(0f, 0f, 0f, 1f - Mathf.Clamp01(t / fadeTime));
            if (follow) follow.baseSize = Mathf.Lerp(baseSize * startZoomMultiplier, baseSize, Mathf.SmoothStep(0f, 1f, t / zoomTime));
            yield return null;
        }
        if (follow) follow.baseSize = baseSize;
        Destroy(gameObject);
    }
}
