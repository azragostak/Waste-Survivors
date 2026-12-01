using UnityEngine;

// Kamerayı oyuncuya yumuşakça takip ettirir. Main Camera'ya eklemek yeterli;
// target boşsa "Player" tag'li objeyi kendisi bulur.
// AcidRain gibi kameraya göre konumlanan scriptler güncel pozisyonu görsün diye onlardan önce çalışır.
[DefaultExecutionOrder(-50)]
public class CameraFollow : MonoBehaviour
{
    [SerializeField] private Transform target;
    [Tooltip("0 = anında takip, büyüdükçe kamera daha geriden gelir")]
    [SerializeField, Min(0f)] private float smoothTime = 0.15f;
    [SerializeField] private Vector2 offset = Vector2.zero;

    private const float CoopMaxZoomOut = 1.6f;
    private const float CoopScreenMargin = 1.5f;
    private const float CoopZoomSmoothTime = 0.35f;

    // Co-op'ta iki oyuncunun aynı kameraya sığacağı en büyük uzaklık (tek oyuncuda sıfır: sınır yok)
    public static Vector2 MaxPlayerSeparation { get; private set; }

    private Vector3 velocity;
    private Camera cam;
    private float baseSize;
    private float zoomVelocity;

    private static bool IsCoop => PlayerController.All.Count > 1;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => MaxPlayerSeparation = Vector2.zero;

    void Start()
    {
        cam = GetComponent<Camera>();
        if (cam != null)
            baseSize = cam.orthographicSize;

        if (target == null)
        {
            var player = GameObject.FindGameObjectWithTag("Player");
            if (player != null) target = player.transform;
        }

        // İlk karede oyuncunun üstünde başlasın, sahne açılırken kayma olmasın
        if (target != null)
            transform.position = GetTargetPosition();
    }

    // Player Rigidbody2D interpolate kullandığı için LateUpdate'te takip ediyoruz, titreme olmaz
    void LateUpdate()
    {
        if (target == null) return;

        if (IsCoop && cam != null)
            UpdateCoopZoom();

        Vector3 desired = GetTargetPosition();
        transform.position = smoothTime > 0f
            ? Vector3.SmoothDamp(transform.position, desired, ref velocity, smoothTime)
            : desired;
    }

    // İki oyuncu uzaklaştıkça kamera da en fazla CoopMaxZoomOut katına kadar geri çekilir
    private void UpdateCoopZoom()
    {
        // Oyun durmuşken SmoothDamp sıfıra böler ve kamera boyutu bozulur
        if (Time.deltaTime <= 0f) return;

        float maxSize = baseSize * CoopMaxZoomOut;
        MaxPlayerSeparation = new Vector2(maxSize * cam.aspect - CoopScreenMargin, maxSize - CoopScreenMargin) * 2f;

        Vector2 spread = PlayerController.Spread;
        float needed = Mathf.Max(baseSize, spread.y * 0.5f + CoopScreenMargin, (spread.x * 0.5f + CoopScreenMargin) / cam.aspect);
        cam.orthographicSize = Mathf.SmoothDamp(cam.orthographicSize, Mathf.Min(needed, maxSize), ref zoomVelocity, CoopZoomSmoothTime);
    }

    // Kameranın z'si korunur, yoksa 2D'de sahneyi göremez
    private Vector3 GetTargetPosition()
    {
        Vector3 pos = IsCoop ? (Vector3)PlayerController.FocusPoint : target.position;
        return new Vector3(pos.x + offset.x, pos.y + offset.y, transform.position.z);
    }
}
