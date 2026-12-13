using UnityEngine;

// Kodla oluşturulan efekt sprite'ları karanlıkta da parlasın diye
// ışıktan etkilenmeyen (Unlit) materyal verir.
public static class UnlitFX
{
    static Material mat;

    public static void Apply(SpriteRenderer r)
    {
        if (mat == null)
        {
            var sh = Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default");
            if (sh == null) return;
            mat = new Material(sh);
        }
        r.sharedMaterial = mat;
    }
}
