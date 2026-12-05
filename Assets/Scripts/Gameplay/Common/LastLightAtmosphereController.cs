using UnityEngine;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Điều khiển bầu không khí ánh sáng URP 2D (Last Light):
/// - Player Point Light 2D thở nhẹ (Zero-GC).
/// - Global Light 2D chuyển tông kịch tính khi vào BossPhase.
/// </summary>
public class LastLightAtmosphereController : MonoBehaviour
{
    public static LastLightAtmosphereController Instance { get; private set; }

    [Header("Tham chiếu Đèn URP 2D")]
    [SerializeField] private Light2D globalLight;
    [SerializeField] private Light2D playerLight;

    [Header("Tông Sáng Bình Thường vs BossPhase")]
    [SerializeField] private Color normalGlobalColor = new Color(0.58f, 0.64f, 0.82f, 1f);
    [SerializeField] private float normalGlobalIntensity = 0.42f;
    [SerializeField] private Color bossGlobalColor = new Color(0.75f, 0.42f, 0.38f, 1f);
    [SerializeField] private float bossGlobalIntensity = 0.36f;

    [Header("Hiệu ứng Đèn Player (Nhịp thở Zero-GC)")]
    [SerializeField] private float basePlayerLightIntensity = 1.25f;
    [SerializeField] private float flickerAmplitude = 0.08f;
    [SerializeField] private float flickerSpeed = 4.2f;
    [SerializeField] private float moodTransitionSpeed = 2.5f;

    private float flickerTimer;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        ResolveLights();
    }

    private void OnDestroy()
    {
        if (Instance == this)
        {
            Instance = null;
        }
    }

    private void Update()
    {
        if (playerLight != null)
        {
            flickerTimer += Time.deltaTime * flickerSpeed;
            playerLight.intensity = basePlayerLightIntensity + Mathf.Sin(flickerTimer) * flickerAmplitude;
        }

        if (globalLight != null)
        {
            bool isBoss = GameManager.Instance != null && GameManager.Instance.IsBossPhase;
            Color targetColor = isBoss ? bossGlobalColor : normalGlobalColor;
            float targetIntensity = isBoss ? bossGlobalIntensity : normalGlobalIntensity;

            globalLight.color = Color.Lerp(globalLight.color, targetColor, Time.deltaTime * moodTransitionSpeed);
            globalLight.intensity = Mathf.Lerp(globalLight.intensity, targetIntensity, Time.deltaTime * moodTransitionSpeed);
        }
    }

    public void SetLights(Light2D global, Light2D player)
    {
        globalLight = global;
        playerLight = player;
    }

    private void ResolveLights()
    {
        if (globalLight == null || playerLight == null)
        {
            Light2D[] lights = FindObjectsByType<Light2D>(FindObjectsSortMode.None);
            for (int i = 0; i < lights.Length; i++)
            {
                Light2D l = lights[i];
                if (l == null) continue;

                if (globalLight == null && l.lightType == Light2D.LightType.Global)
                {
                    globalLight = l;
                }
                else if (playerLight == null && l.lightType == Light2D.LightType.Point)
                {
                    playerLight = l;
                }
            }
        }
    }
}
