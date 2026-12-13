using UnityEngine;

// Ölüm kuralları:
//  - Bir oyuncu ölünce (Die(oyuncu)) yere düşer ve ruhu üstünde süzülür; arkadaşı yanına gelip mıknatısını
//    basılı tutarak onu diriltebilir (MagnetEnergy). Belli süre içinde diriltilmezse oyun biter.
//  - İkisi de ölürse oyun biter: an görülsün diye kısa bir ağır çekim, sonra ekran yumuşakça kararır ve
//    bölüm baştan başlar (ScreenFader; Space'e basmayı beklemez).
public class GameManager : MonoBehaviour
{
    [Tooltip("Artık kullanılmıyor: oyun bitince ekran kararıp bölüm kendiliğinden baştan başlar")]
    public GameObject deathScreen;
    bool gameOver = false;

    // Sahnedeki GameManager: önce "GameManager" adlı obje, o yoksa adı ne olursa olsun ilk GameManager
    public static GameManager FindInScene()
    {
        var go = GameObject.Find("GameManager");
        var gm = go != null ? go.GetComponent<GameManager>() : null;
        return gm != null ? gm : FindFirstObjectByType<GameManager>();
    }

    void Start()
    {
        if (deathScreen != null) deathScreen.SetActive(false);
        VolcanoEmbers.Ensure();
    }

    // Kimin öldüğü bilinmiyorsa: doğrudan oyun biter
    public void Die() => GameOver();

    public void Die(Player p)
    {
        if (gameOver) return;
        var e = p != null ? p.GetComponent<MagnetEnergy>() : null;
        if (e == null) { GameOver(); return; }
        if (e.Dead) return;           // ceset tehlikenin üstünde yatıyor olabilir: ikinci kez ölmez
        e.Kill();
        Sfx.Play("death_zap", 0.6f);
        var other = MagnetEnergy.Of(!p.isPlayerOne);
        if (other == null || other.Dead) GameOver();
    }

    public void GameOver()
    {
        if (gameOver) return;
        gameOver = true;
        ScreenFader.RestartLevel();
    } // yooo
}
