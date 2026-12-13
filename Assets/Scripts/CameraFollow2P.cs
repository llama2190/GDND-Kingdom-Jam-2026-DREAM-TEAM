
using UnityEngine;

[RequireComponent(typeof(Camera))]
public class CameraFollow2P : MonoBehaviour
{
    [Header("Players")]
    public Transform playerOne;
    public Transform playerTwo;

    public Vector2 offset = Vector2.zero;
    public float smoothTime = 0.4f;

    [Header("Boundaries")]
    public bool clampX = true;
    public float minX = 0f;
    public float maxX = 1000f;

    public bool clampY = true;
    public float minY = 0f;
    public float maxY = 4f;

    [Header("Zoom")]
    public float baseSize = 9f;
    public float maxSize = 17f;
    public float margin = 4f;

    [Tooltip("Higher values make the camera zoom out more aggressively.")]
    public float zoomSensitivity = 1.8f;

    public float zoomSmooth = 0.25f;

    [Header("2.5D Sway (yalnızca perspektif kamerada)")]
    [Tooltip("En fazla dönüş açısı. 3'ü geçme: kenarlarda arka plan boşluğu görünür.")]
    [Range(0f, 3f)] public float swayMaxDegrees = 2.5f;
    [Tooltip("Kamera yatay hızı başına derece")]
    public float swayPerSpeed = 0.25f;
    public float swaySmooth = 0.35f;

    [Header("Backgrounds")]
    public Transform[] backgrounds;

    private Camera cam;

    private Vector3 basePos;
    private Vector3 vel;

    private float zoomVel;
    private float swayAngle, swayVel;

    private float shakeT;
    private float shakeDur;
    private float shakeAmt;

    // Kameranın z=0 oyun düzleminde gördüğü yarı yükseklik.
    // Ortografikte orthographicSize; perspektifte (2.5D, Stage25D) kamera uzaklığından gelir
    // ve zoom kamerayı geri çekerek yapılır.
    private float ViewSize
    {
        get => cam.orthographic ? cam.orthographicSize : -basePos.z * TanHalfFov;
        set
        {
            if (cam.orthographic) cam.orthographicSize = value;
            else basePos.z = -value / TanHalfFov;
        }
    }

    private float TanHalfFov => Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad);

    private void Awake()
    {
        cam = GetComponent<Camera>();

        basePos = transform.position;

        if (baseSize <= 0f)
            baseSize = cam.orthographicSize;

        if (playerOne == null)
        {
            var p = Player.FindInScene(true);

            if (p != null)
                playerOne = p.transform;
        }

        if (playerTwo == null)
        {
            var p = Player.FindInScene(false);

            if (p != null)
                playerTwo = p.transform;
        }
    }

    // Camera shake
    public void Shake(float duration, float amount)
    {
        shakeDur = Mathf.Max(0.01f, duration);
        shakeT = shakeDur;
        shakeAmt = amount;
    }

    private void LateUpdate()
    {
        if (playerOne != null && playerTwo != null)
        {
            Vector2 a = playerOne.position;
            Vector2 b = playerTwo.position;

            // Find midpoint between players
            Vector2 mid = (a + b) * 0.5f + offset;

            // Calculate required camera size
            float needX =
                (Mathf.Abs(a.x - b.x) * 0.5f + margin) / cam.aspect;

            float needY =
                Mathf.Abs(a.y - b.y) * 0.5f + margin;

            // Apply zoom sensitivity
            float requiredSize = Mathf.Max(baseSize, needX, needY);

            float targetSize = Mathf.Clamp(
                baseSize + (requiredSize - baseSize) * zoomSensitivity,
                baseSize,
                maxSize
            );

            // Smooth zoom
            ViewSize = Mathf.SmoothDamp(
                ViewSize,
                targetSize,
                ref zoomVel,
                zoomSmooth
            );

            // Camera follows midpoint
            Vector3 goal = new Vector3(
                mid.x,
                mid.y,
                basePos.z
            );

            if (clampX)
                goal.x = Mathf.Clamp(goal.x, minX, maxX);

            if (clampY)
                goal.y = Mathf.Clamp(goal.y, minY, maxY);

            basePos = Vector3.SmoothDamp(
                basePos,
                goal,
                ref vel,
                smoothTime
            );
        }

        // Camera shake
        Vector3 shake = Vector3.zero;

        if (shakeT > 0f)
        {
            shakeT -= Time.deltaTime;

            shake = (Vector3)(
                Random.insideUnitCircle *
                shakeAmt *
                Mathf.Clamp01(shakeT / shakeDur)
            );
        }

        transform.position = basePos + shake;

        // 2.5D: kamera yürüme yönüne hafifçe döner (karton tiyatro hissi). Ortografikte kapalı.
        if (!cam.orthographic && swayMaxDegrees > 0f)
        {
            float target = Mathf.Clamp(vel.x * swayPerSpeed, -swayMaxDegrees, swayMaxDegrees);
            swayAngle = Mathf.SmoothDamp(swayAngle, target, ref swayVel, swaySmooth);
            transform.rotation = Quaternion.Euler(0f, swayAngle, 0f);
        }

        // Move and scale backgrounds with camera
        if (backgrounds != null)
        {
            float k = ViewSize / baseSize;

            foreach (var bg in backgrounds)
            {
                // 2.5D'de derinlik katmanını StageDepth taşır
                if (bg == null || StageDepth.Handles(bg))
                    continue;

                bg.position = new Vector3(
                    basePos.x,
                    basePos.y,
                    bg.position.z
                );

                bg.localScale = new Vector3(k, k, 1f);
            }
        }
    }
}
