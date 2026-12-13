using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// Oyun bitti geçişi: önce ölüm anı ağır çekimde görünür, sonra ekran yumuşakça kararır,
// bölüm baştan yüklenir ve karartı açılır.
// Sahneler arası yaşar (DontDestroyOnLoad); ilk kullanıldığında kendini kurar.
public class ScreenFader : MonoBehaviour
{
    public static float showDeathTime = 1.1f;   // ölüm anı ağır çekimde ne kadar görünsün (gerçek saniye)
    public static float fadeOutTime = 0.5f;
    public static float holdTime = 0.15f;
    public static float fadeInTime = 0.5f;

    static ScreenFader inst;
    Image black;
    bool busy;

    public static bool Busy => inst != null && inst.busy;

    static ScreenFader Get()
    {
        if (inst != null) return inst;
        var go = new GameObject("ScreenFader");
        DontDestroyOnLoad(go);
        var canvas = go.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 32000;
        var img = new GameObject("Black").AddComponent<Image>();
        img.transform.SetParent(go.transform, false);
        img.color = new Color(0f, 0f, 0f, 0f);
        img.raycastTarget = false;
        var rt = img.rectTransform;
        rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero;
        inst = go.AddComponent<ScreenFader>();
        inst.black = img;
        return inst;
    }

    public static void RestartLevel()
    {
        var f = Get();
        if (f.busy) return;
        f.StartCoroutine(f.Restart());
    }

    IEnumerator Restart()
    {
        busy = true;
        // ölüm anı: ağır çekim, ekran hafifçe kızarır/kararır
        for (float t = 0f; t < showDeathTime; t += Time.unscaledDeltaTime)
        {
            float k = t / showDeathTime;
            Time.timeScale = Mathf.Lerp(0.6f, 0.3f, k);
            SetAlpha(0.15f * k);
            yield return null;
        }
        for (float t = 0f; t < fadeOutTime; t += Time.unscaledDeltaTime)
        {
            float k = t / fadeOutTime;
            SetAlpha(Mathf.Lerp(0.15f, 1f, Mathf.SmoothStep(0f, 1f, k)));
            Time.timeScale = Mathf.Lerp(0.3f, 0.1f, k);
            yield return null;
        }
        SetAlpha(1f);
        Time.timeScale = 0f;
        yield return new WaitForSecondsRealtime(holdTime);
        Time.timeScale = 1f;

        var op = LoadActiveSceneAgain();
        if (op != null) while (!op.isDone) yield return null;
        yield return null; // yeni sahnenin ilk karesi otursun

        for (float t = 0f; t < fadeInTime; t += Time.unscaledDeltaTime)
        {
            SetAlpha(1f - Mathf.SmoothStep(0f, 1f, t / fadeInTime));
            yield return null;
        }
        SetAlpha(0f);
        busy = false;
    }

    void SetAlpha(float a) => black.color = new Color(0f, 0f, 0f, a);

    static AsyncOperation LoadActiveSceneAgain()
    {
        var scene = SceneManager.GetActiveScene();
        if (scene.buildIndex >= 0) return SceneManager.LoadSceneAsync(scene.buildIndex);
#if UNITY_EDITOR
        // Build Settings'e eklenmemiş sahne (ör. yeni bölüm ya da Test): Editor'da yine de yeniden başlasın
        return UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode(scene.path, new LoadSceneParameters(LoadSceneMode.Single));
#else
        return SceneManager.LoadSceneAsync(scene.name);
#endif
    }
}
