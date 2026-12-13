using UnityEngine;

// Müzik sahne değişince kesilmesin: ilk müzik objesi kalır, sonradan gelen kopyalar silinir.
public class MusicPersist : MonoBehaviour
{
    static MusicPersist instance;

    void Awake()
    {
        if (instance != null && instance != this) { Destroy(gameObject); return; }
        instance = this;
        DontDestroyOnLoad(gameObject);
    }
}
