using UnityEngine;

public class Spikes : MonoBehaviour
{
    private GameManager gameManager;

    void Start()
    {
        gameManager = GameManager.FindInScene();
        if (gameManager == null)
            Debug.LogWarning("Spikes: Sahnede GameManager yok, diken oyuncuyu öldüremez.", this);
    }
    void OnTriggerEnter2D(Collider2D collider)
    {
        if (collider.CompareTag("Player"))
        {
            if (gameManager == null) gameManager = GameManager.FindInScene();
            var p = collider.GetComponentInParent<Player>();
            if (gameManager != null) gameManager.Die(p); // o oyuncu ölür
        }
    }
}
