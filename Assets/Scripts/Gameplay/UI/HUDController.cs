using UnityEngine;
using UnityEngine.UI;
using UnityEngine.InputSystem;
using TMPro;

public class HUDController : MonoBehaviour
{
    [Header("Tham chiếu Hệ thống & Player")]
    [SerializeField] private PlayerStatus playerStatus;
    [SerializeField] private GameTimer gameTimer;

    [Header("Thanh Máu (Health Bar)")]
    [SerializeField] private Image healthFillImage;
    [SerializeField] private TextMeshProUGUI healthText;
    [SerializeField] private float smoothSpeed = 8f;

    [Header("Hệ thống 3 Trái Tim (Hearts UI)")]
    [SerializeField] private System.Collections.Generic.List<Image> heartImages = new System.Collections.Generic.List<Image>();
    [SerializeField] private Sprite heartFullSprite;
    [SerializeField] private Sprite heartEmptySprite;
    [SerializeField] private TextMeshProUGUI heartText;

    [Header("Thanh Kinh Nghiệm (XP Bar)")]
    [SerializeField] private Image xpFillImage;
    [SerializeField] private TextMeshProUGUI xpText;
    [SerializeField] private TextMeshProUGUI levelText;

    [Header("Đồng hồ Sinh Tồn (Timer)")]
    [SerializeField] private TextMeshProUGUI timerText;
    [SerializeField] private TextMeshProUGUI waveWarningText;
    [Tooltip("Bật để hiển thị đồng hồ đếm ngược RemainingTime (05:00 -> 00:00). Tắt để đếm xuôi ElapsedTime (00:00 -> 05:00).")]
    [SerializeField] private bool displayRemainingTime = true;
    [SerializeField] private float targetSurvivalSeconds = 1200f; // Fallback khi không có GameTimer
    [SerializeField] private float finalWaveSeconds = 1170f;     // Fallback khi không có GameTimer

    [Header("Debug / Phím Tắt Thử Nghiệm")]
    [Tooltip("Bật để dùng phím tắt kiểm tra: T (Tua thời gian), H (Mất máu), J (Hồi máu), X (Nhận EXP)")]
    [SerializeField] private bool enableDebugHotkeys = true;

    private float currentSurvivalTime = 0f;
    private float currentRemainingTime = 0f;
    private bool isGameRunning = true;
    private bool isFinalWaveActive = false;
    private bool isBossActive = false;
    private bool isUsingGameTimer = false;
    private bool isSubscribedToGameManager = false;
    private bool hasTimedAnnouncement = false;
    private float announcementTimer = 0f;

    public float CurrentSurvivalTime => isUsingGameTimer && gameTimer != null
        ? gameTimer.ElapsedTime
        : currentSurvivalTime;

    private float targetHealthFill = 1f;
    private float targetXpFill = 0f;

    private readonly System.Collections.Generic.List<Image> runtimeHearts = new System.Collections.Generic.List<Image>();
    private bool isRuntimeHeartsInitialized;
    private bool hasCachedHeartLayout;
    private Vector2 heartBaseStartPos;
    private Vector2 heartBaseStep;
    private Vector2 initialHeartTextPos;
    private bool hasCachedHeartTextPos;

    private void Start()
    {
        // 1. Tự động tìm PlayerStatus & GameTimer nếu chưa gán thủ công
        if (playerStatus == null)
        {
            playerStatus = FindFirstObjectByType<PlayerStatus>();
        }

        if (gameTimer == null)
        {
            gameTimer = GameTimer.Instance != null ? GameTimer.Instance : FindFirstObjectByType<GameTimer>();
        }

        // 2. Đăng ký sự kiện từ PlayerStatus
        if (playerStatus != null)
        {
            playerStatus.OnHealthChanged += UpdateHealthUI;
            playerStatus.OnExperienceChanged += UpdateXpUI;
            playerStatus.OnLevelUp += UpdateLevelUI;
            playerStatus.OnDied += HandlePlayerDeath;

            // Khởi tạo hiển thị giá trị ban đầu
            UpdateHealthUI(playerStatus.currentHealth, playerStatus.maxHealth);
            UpdateXpUI(playerStatus.currentExperience, playerStatus.experienceToNextLevel);
            UpdateLevelUI(playerStatus.currentLevel);
        }
        else
        {
            Debug.LogWarning("HUDController: Không tìm thấy PlayerStatus trong Scene!");
        }

        // 3. Khởi tạo Timer và cảnh báo
        if (waveWarningText != null)
        {
            waveWarningText.gameObject.SetActive(false);
        }

        if (gameTimer != null)
        {
            isUsingGameTimer = true;
            targetSurvivalSeconds = gameTimer.SurvivalDuration;
            finalWaveSeconds = gameTimer.FinalWaveThreshold;

            gameTimer.OnTimerUpdated += HandleGameTimerUpdated;
            gameTimer.OnFinalWaveReached += HandleFinalWaveReached;
            gameTimer.OnBossPhaseReached += HandleBossPhaseReached;
            gameTimer.OnVictoryReached += HandleVictoryReached;

            HandleGameTimerUpdated(gameTimer.RemainingTime);
        }
        else
        {
            currentSurvivalTime = 0f;
            currentRemainingTime = targetSurvivalSeconds;
            UpdateTimerDisplay();
        }

        if (GameManager.Instance != null)
        {
            GameManager.Instance.OnGameStateChanged += HandleGameStateChanged;
            isSubscribedToGameManager = true;
        }
    }

    private void OnDestroy()
    {
        // Hủy đăng ký sự kiện tránh rò rỉ bộ nhớ
        if (playerStatus != null)
        {
            playerStatus.OnHealthChanged -= UpdateHealthUI;
            playerStatus.OnExperienceChanged -= UpdateXpUI;
            playerStatus.OnLevelUp -= UpdateLevelUI;
            playerStatus.OnDied -= HandlePlayerDeath;
        }

        if (isUsingGameTimer && gameTimer != null)
        {
            gameTimer.OnTimerUpdated -= HandleGameTimerUpdated;
            gameTimer.OnFinalWaveReached -= HandleFinalWaveReached;
            gameTimer.OnBossPhaseReached -= HandleBossPhaseReached;
            gameTimer.OnVictoryReached -= HandleVictoryReached;
        }

        if (isSubscribedToGameManager && GameManager.Instance != null)
        {
            GameManager.Instance.OnGameStateChanged -= HandleGameStateChanged;
            isSubscribedToGameManager = false;
        }
    }

    private void Update()
    {
        // Chỉ tự đếm thời gian trong chế độ fallback khi chưa có GameTimer
        if (!isUsingGameTimer && isGameRunning)
        {
            bool canTick = GameManager.Instance == null || GameManager.Instance.IsPlaying;
            if (canTick)
            {
                currentSurvivalTime += Time.deltaTime;
                currentRemainingTime = Mathf.Max(0f, targetSurvivalSeconds - currentSurvivalTime);
                GameSessionData.SurvivalTime = currentSurvivalTime;
                CheckMilestones();
                UpdateTimerDisplay();
            }
        }

        // Chạy hiệu ứng trượt mượt mà cho thanh Máu và XP
        SmoothUpdateBars();

        // Đếm ngược ẩn thông báo tạm thời (Elite / Boss / Phase 2)
        if (hasTimedAnnouncement)
        {
            announcementTimer -= Time.deltaTime;
            if (announcementTimer <= 0f)
            {
                hasTimedAnnouncement = false;
                if (waveWarningText != null)
                {
                    waveWarningText.gameObject.SetActive(false);
                }
            }
        }

        // Xử lý phím tắt test nhanh
        if (enableDebugHotkeys)
        {
            HandleDebugHotkeys();
        }
    }

    public void ResetHUD()
    {
        isGameRunning = true;
        isFinalWaveActive = false;
        isBossActive = false;
        hasTimedAnnouncement = false;
        announcementTimer = 0f;
        currentSurvivalTime = 0f;
        currentRemainingTime = gameTimer != null ? gameTimer.SurvivalDuration : targetSurvivalSeconds;

        if (waveWarningText != null)
        {
            waveWarningText.gameObject.SetActive(false);
        }

        if (playerStatus != null)
        {
            UpdateHealthUI(playerStatus.currentHealth, playerStatus.maxHealth);
            UpdateXpUI(playerStatus.currentExperience, playerStatus.experienceToNextLevel);
            UpdateLevelUI(playerStatus.currentLevel);
        }

        UpdateTimerDisplay();
    }

    // =========================================================================
    // HỆ THỐNG MÁU & LEVEL & XP
    // =========================================================================

    public void SetHeartComponents(System.Collections.Generic.List<Image> hearts, Sprite fullSprite, Sprite emptySprite, TextMeshProUGUI text)
    {
        heartImages = hearts;
        heartFullSprite = fullSprite;
        heartEmptySprite = emptySprite;
        heartText = text;
        isRuntimeHeartsInitialized = false;
        hasCachedHeartLayout = false;
        hasCachedHeartTextPos = false;
    }

    public void UpdateHealthUI(float current, float max)
    {
        if (max <= 0) max = 1;
        targetHealthFill = Mathf.Clamp01(current / max);

        int currentHearts = Mathf.RoundToInt(current);
        int maxHearts = Mathf.RoundToInt(max);
        int targetMaxHearts = Mathf.Clamp(maxHearts, 1, 10);

        EnsureRuntimeHearts(targetMaxHearts);

        // Cập nhật từng Trái Tim trên giao diện HUD
        if (runtimeHearts.Count > 0)
        {
            for (int i = 0; i < runtimeHearts.Count; i++)
            {
                Image heartImg = runtimeHearts[i];
                if (heartImg == null) continue;

                bool isVisible = i < targetMaxHearts;
                if (heartImg.gameObject.activeSelf != isVisible)
                {
                    heartImg.gameObject.SetActive(isVisible);
                }

                if (!isVisible) continue;

                if (i < currentHearts)
                {
                    if (heartFullSprite != null) heartImg.sprite = heartFullSprite;
                    heartImg.color = Color.white;
                    heartImg.transform.localScale = Vector3.one;
                }
                else
                {
                    if (heartEmptySprite != null) heartImg.sprite = heartEmptySprite;
                    heartImg.color = new Color(1f, 1f, 1f, 0.35f);
                    heartImg.transform.localScale = Vector3.one * 0.9f;
                }
            }

            if (currentHearts == 1 && runtimeHearts[0] != null && runtimeHearts[0].gameObject.activeInHierarchy)
            {
                StartCoroutine(HeartPulseRoutine(runtimeHearts[0].transform));
            }
        }

        if (heartText != null)
        {
            heartText.text = $"{currentHearts} / {maxHearts}";
        }

        if (healthText != null)
        {
            healthText.text = $"HP  {currentHearts} / {maxHearts}";
        }
    }

    private void EnsureRuntimeHearts(int targetMaxHearts)
    {
        if (!isRuntimeHeartsInitialized)
        {
            runtimeHearts.Clear();
            if (heartImages != null)
            {
                for (int i = 0; i < heartImages.Count; i++)
                {
                    if (heartImages[i] != null && !runtimeHearts.Contains(heartImages[i]))
                    {
                        runtimeHearts.Add(heartImages[i]);
                    }
                }
            }
            isRuntimeHeartsInitialized = true;
        }

        if (runtimeHearts.Count == 0) return;

        Image templateHeart = runtimeHearts[runtimeHearts.Count - 1];
        if (templateHeart == null) return;

        Transform parent = templateHeart.transform.parent;
        RectTransform firstRect = runtimeHearts[0].rectTransform;

        if (!hasCachedHeartLayout && firstRect != null)
        {
            heartBaseStartPos = firstRect.anchoredPosition;
            if (runtimeHearts.Count >= 2 && runtimeHearts[1] != null)
            {
                heartBaseStep = runtimeHearts[1].rectTransform.anchoredPosition - heartBaseStartPos;
            }
            else
            {
                heartBaseStep = new Vector2(firstRect.sizeDelta.x + 6f, 0f);
            }
            hasCachedHeartLayout = true;
        }

        if (!hasCachedHeartTextPos && heartText != null)
        {
            initialHeartTextPos = heartText.rectTransform.anchoredPosition;
            hasCachedHeartTextPos = true;
        }

        while (runtimeHearts.Count < targetMaxHearts)
        {
            Image clone = Instantiate(templateHeart, parent);
            clone.name = $"HeartSlot_{runtimeHearts.Count + 1}";
            clone.transform.localScale = templateHeart.transform.localScale;
            clone.rectTransform.sizeDelta = templateHeart.rectTransform.sizeDelta;
            runtimeHearts.Add(clone);
        }

        // Nếu parent không dùng LayoutGroup, tự dàn hàng ngang đều đặn và tránh đè HeartCountText
        LayoutGroup layoutGroup = parent != null ? parent.GetComponent<LayoutGroup>() : null;
        if (layoutGroup == null && firstRect != null)
        {
            Vector2 step = heartBaseStep;
            float minStepX = Mathf.Max(24f, firstRect.sizeDelta.x * 0.78f);

            if (targetMaxHearts > 1 && heartText != null && heartText.transform.parent == parent)
            {
                float availableSpan = initialHeartTextPos.x - 10f - heartBaseStartPos.x - firstRect.sizeDelta.x;
                float neededSpan = (targetMaxHearts - 1) * heartBaseStep.x;
                if (neededSpan > availableSpan && availableSpan > 0f)
                {
                    step.x = Mathf.Max(minStepX, availableSpan / (targetMaxHearts - 1));
                }
            }

            for (int i = 0; i < targetMaxHearts && i < runtimeHearts.Count; i++)
            {
                if (runtimeHearts[i] != null)
                {
                    runtimeHearts[i].rectTransform.anchoredPosition = heartBaseStartPos + step * i;
                }
            }

            if (heartText != null && heartText.transform.parent == parent && hasCachedHeartTextPos)
            {
                float lastHeartRight = heartBaseStartPos.x + step.x * (targetMaxHearts - 1) + firstRect.sizeDelta.x;
                Vector2 textPos = initialHeartTextPos;
                if (lastHeartRight + 10f > textPos.x)
                {
                    textPos.x = lastHeartRight + 10f;
                }
                heartText.rectTransform.anchoredPosition = textPos;
            }
        }
    }

    private System.Collections.IEnumerator HeartPulseRoutine(Transform heartTf)
    {
        if (heartTf == null) yield break;
        float elapsed = 0f;
        while (elapsed < 0.25f && heartTf != null)
        {
            elapsed += Time.deltaTime;
            float scale = 1f + Mathf.Sin(elapsed * Mathf.PI * 4f) * 0.25f;
            heartTf.localScale = new Vector3(scale, scale, 1f);
            yield return null;
        }
        if (heartTf != null) heartTf.localScale = Vector3.one;
    }

    public void UpdateXpUI(int current, int toNext)
    {
        if (toNext <= 0) toNext = 1;
        targetXpFill = Mathf.Clamp01((float)current / toNext);

        if (xpText != null)
        {
            xpText.text = $"XP  {current} / {toNext}";
        }
    }

    public void UpdateLevelUI(int level)
    {
        if (levelText != null)
        {
            levelText.text = $"LV. {level}";
        }
    }

    private void HandlePlayerDeath()
    {
        isGameRunning = false;
        for (int i = 0; i < runtimeHearts.Count; i++)
        {
            Image h = runtimeHearts[i];
            if (h != null && h.gameObject.activeSelf)
            {
                if (heartEmptySprite != null) h.sprite = heartEmptySprite;
                h.color = new Color(0.4f, 0.4f, 0.4f, 0.25f);
            }
        }
        int maxHearts = playerStatus != null ? Mathf.Max(1, playerStatus.maxHealth) : 3;
        if (heartText != null) heartText.text = $"0 / {maxHearts} (DEAD)";
        if (healthText != null) healthText.text = "HP  0 / DEAD";
        targetHealthFill = 0f;
    }

    private void SmoothUpdateBars()
    {
        if (healthFillImage != null)
        {
            healthFillImage.fillAmount = Mathf.Lerp(healthFillImage.fillAmount, targetHealthFill, Time.deltaTime * smoothSpeed);
        }

        if (xpFillImage != null)
        {
            xpFillImage.fillAmount = Mathf.Lerp(xpFillImage.fillAmount, targetXpFill, Time.deltaTime * smoothSpeed);
        }
    }

    // =========================================================================
    // HỆ THỐNG ĐỒNG HỒ & CẢNH BÁO
    // =========================================================================

    private void HandleGameTimerUpdated(float remainingSeconds)
    {
        currentRemainingTime = remainingSeconds;
        if (gameTimer != null)
        {
            currentSurvivalTime = gameTimer.ElapsedTime;
        }

        if (currentSurvivalTime <= 0.001f)
        {
            isFinalWaveActive = false;
            isBossActive = false;
            if (waveWarningText != null)
            {
                waveWarningText.gameObject.SetActive(false);
            }
        }

        UpdateTimerDisplay();
    }

    public void ShowAnnouncement(string message, Color color, float duration = 3.5f)
    {
        if (waveWarningText == null || string.IsNullOrWhiteSpace(message))
        {
            return;
        }

        waveWarningText.gameObject.SetActive(true);
        waveWarningText.text = message;
        waveWarningText.color = color;

        if (duration > 0f)
        {
            hasTimedAnnouncement = true;
            announcementTimer = duration;
        }
        else
        {
            hasTimedAnnouncement = false;
            announcementTimer = 0f;
        }
    }

    private void HandleGameStateChanged(GameState newState)
    {
        if (newState == GameState.BossPhase)
        {
            isBossActive = true;
            UpdateTimerDisplay();
        }
        else if (newState == GameState.Playing)
        {
            isBossActive = false;
            UpdateTimerDisplay();
        }
    }

    private void HandleFinalWaveReached()
    {
        if (isFinalWaveActive) return;
        isFinalWaveActive = true;
        ShowAnnouncement("⚠ FINAL WAVE ⚠", new Color(1f, 0.25f, 0.25f, 1f), 4.0f);
    }

    private void HandleBossPhaseReached()
    {
        isBossActive = true;
        UpdateTimerDisplay();
    }

    private void HandleVictoryReached()
    {
        isBossActive = true;
        ShowAnnouncement("SURVIVAL COMPLETE!", new Color(0.25f, 1f, 0.55f, 1f), 0f);
    }

    private void UpdateTimerDisplay()
    {
        if (timerText == null) return;

        bool inBossPhase = (GameManager.Instance != null && GameManager.Instance.IsBossPhase)
            || (isBossActive && !isUsingGameTimer);

        if (inBossPhase)
        {
            timerText.text = "<color=#FF3322>BOSS FIGHT</color>";
            return;
        }

        float timeToShow = displayRemainingTime ? currentRemainingTime : currentSurvivalTime;
        timerText.text = $"TIME  {GameTimer.FormatTime(timeToShow)}";
    }

    private void CheckMilestones()
    {
        if (currentSurvivalTime >= finalWaveSeconds && !isFinalWaveActive && !isBossActive)
        {
            HandleFinalWaveReached();
        }

        if (currentSurvivalTime >= targetSurvivalSeconds && !isBossActive)
        {
            isBossActive = true;
            if (waveWarningText != null)
            {
                waveWarningText.gameObject.SetActive(true);
                waveWarningText.text = "THE ECLIPSE GUARDIAN HAS AWAKENED!";
                waveWarningText.color = new Color(0.95f, 0.15f, 0.15f, 1f);
            }
        }
    }

    // =========================================================================
    // PHÍM TẮT DEBUG DÙNG NEW INPUT SYSTEM
    // =========================================================================

    private void HandleDebugHotkeys()
    {
        if (Keyboard.current == null) return;

        // Phím T: Tua nhanh thời gian
        if (Keyboard.current.tKey.wasPressedThisFrame)
        {
            if (isUsingGameTimer && gameTimer != null)
            {
                float finalThreshold = gameTimer.FinalWaveThreshold;
                float duration = gameTimer.SurvivalDuration;

                if (gameTimer.ElapsedTime < finalThreshold - 5f)
                {
                    gameTimer.SetElapsedTime(Mathf.Max(0f, finalThreshold - 3f));
                    Debug.Log($"[HUD Debug] Nhảy tới {GameTimer.FormatTime(gameTimer.ElapsedTime)} (chuẩn bị Final Wave)");
                }
                else if (gameTimer.ElapsedTime < duration - 5f)
                {
                    gameTimer.SetElapsedTime(Mathf.Max(0f, duration - 3f));
                    Debug.Log($"[HUD Debug] Nhảy tới {GameTimer.FormatTime(gameTimer.ElapsedTime)} (còn 3 giây tới Boss Phase)");
                }
                else
                {
                    gameTimer.SetElapsedTime(duration);
                    Debug.Log("[HUD Debug] Nhảy thẳng tới mốc Boss Phase!");
                }
            }
            else
            {
                if (currentSurvivalTime < finalWaveSeconds - 5f)
                {
                    currentSurvivalTime = finalWaveSeconds - 3f;
                    GameSessionData.SurvivalTime = currentSurvivalTime;
                }
                else if (currentSurvivalTime < targetSurvivalSeconds - 5f)
                {
                    currentSurvivalTime = targetSurvivalSeconds - 3f;
                    GameSessionData.SurvivalTime = currentSurvivalTime;
                }
                else
                {
                    currentSurvivalTime = targetSurvivalSeconds;
                    GameSessionData.SurvivalTime = currentSurvivalTime;
                }
            }
        }

        // Phím H: Trừ 1 tim (Test nhận sát thương)
        if (Keyboard.current.hKey.wasPressedThisFrame && playerStatus != null)
        {
            playerStatus.TakeDamage(1);
        }

        // Phím J: Hồi 1 tim (Test hồi phục)
        if (Keyboard.current.jKey.wasPressedThisFrame && playerStatus != null)
        {
            playerStatus.Heal(1);
        }

        // Phím X: Nhận 35 EXP (Test thanh XP và thăng cấp)
        if (Keyboard.current.xKey.wasPressedThisFrame && playerStatus != null)
        {
            playerStatus.GainExperience(35);
        }
    }
}
