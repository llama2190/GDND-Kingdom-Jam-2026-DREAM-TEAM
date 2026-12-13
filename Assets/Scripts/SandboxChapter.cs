using UnityEngine;
using UnityEngine.InputSystem;

// TestSandbox'taki bir deneme bölümünün başlangıç noktası.
// Oyun çalışırken warpKey'e basınca iki oyuncuyu da bu objenin yanına ışınlar; böylece bölüm tek başına denenebilir.
// Yalnızca test sahnesinde kullanılır.
public class SandboxChapter : MonoBehaviour
{
    public Key warpKey = Key.F2;
    [Tooltip("Oyuncular bu noktanın soluna ve sağına konur")]
    public float spacing = 1.2f;

    void Update()
    {
        var kb = Keyboard.current;
        if (kb == null || !kb[warpKey].wasPressedThisFrame) return;
        for (int i = 0; i < 2; i++)
        {
            var p = Player.FindInScene(i == 0);
            if (p == null) continue;
            p.transform.position = transform.position + new Vector3(i == 0 ? -spacing : spacing, 0f, 0f);
            var rb = p.GetComponent<Rigidbody2D>();
            if (rb != null) rb.linearVelocity = Vector2.zero;
        }
    }

    void OnDrawGizmos()
    {
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(transform.position, 0.5f);
    }
}
