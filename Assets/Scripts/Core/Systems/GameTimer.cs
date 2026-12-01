using System;
using UnityEngine;

/// <summary>
/// Nguồn thời gian duy nhất (Single Source of Truth) cho trận đấu.
/// Chỉ chạy khi GameState == Playing, dừng khi Paused/LevelUp/GameOver/Victory,
/// phát OnTimerUpdated cho TV3 và kích hoạt GameManager.Victory() khi đạt SurvivalDuration.
/// </summary>
public class GameTimer : MonoBehaviour
{
    public static GameTimer Instance { get; private set; }

    [Header("Cấu hình Thời lượng Trận đấu")]
    [Tooltip("Thời gian sinh tồn mục tiêu (giây). MVP = 300s (5 phút); bản đầy đủ = 1200s (20 phút).")]
    [SerializeField, Min(1f)] private float survivalDuration = 300f;

    [Tooltip("Số giây trước khi kết thúc để kích hoạt cảnh báo Final Wave (mặc định 30 giây).")]
    [SerializeField, Min(0f)] private float finalWaveLeadSeconds = 30f;

    [Header("Debug")]
    [SerializeField] private bool enableLogs = true;

    private bool isFinished;
    private bool hasTriggeredFinalWave;

    public float ElapsedTime { get; private set; }
    public float SurvivalDuration => survivalDuration;
    public float RemainingTime => Mathf.Max(0f, survivalDuration - ElapsedTime);
    public float FinalWaveThreshold => Mathf.Max(0f, survivalDuration - finalWaveLeadSeconds);
    public bool IsFinished => isFinished;

    /// <summary>
    /// Phát mỗi khung hình đang chơi với tham số là RemainingTime (đúng chuẩn tài liệu TV2).
    /// </summary>
    public event Action<float> OnTimerUpdated;

    /// <summary>
    /// Phát đồng thời (ElapsedTime, RemainingTime) cho các hệ thống cần cả hai giá trị.
    /// </summary>
    public event Action<float, float> OnTimeProgressed;

    /// <summary>
    /// Phát đúng 1 lần khi chạm mốc Final Wave.
    /// </summary>
    public event Action OnFinalWaveReached;

    /// <summary>
    /// Phát đúng 1 lần khi đạt đủ thời gian sinh tồn.
    /// </summary>
    public event Action OnVictoryReached;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        ElapsedTime = 0f;
        isFinished = false;
        hasTriggeredFinalWave = false;
        GameSessionData.SurvivalTime = 0f;
    }

    private void Start()
    {
        // Phát giá trị khởi tạo để HUD hiển thị chính xác ngay frame đầu tiên
        NotifyTimerListeners();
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
        if (isFinished)
        {
            return;
        }

        if (!ShouldTick())
        {
            return;
        }

        ElapsedTime = Mathf.Min(survivalDuration, ElapsedTime + Time.deltaTime);
        GameSessionData.SurvivalTime = ElapsedTime;

        CheckFinalWave();
        NotifyTimerListeners();

        if (ElapsedTime >= survivalDuration)
        {
            CompleteSurvivalVictory();
        }
    }

    /// <summary>
    /// Đặt lại toàn bộ trạng thái đồng hồ về 0 (dùng khi Restart trận đấu).
    /// </summary>
    public void ResetTimer()
    {
        ElapsedTime = 0f;
        isFinished = false;
        hasTriggeredFinalWave = false;
        GameSessionData.SurvivalTime = 0f;

        if (enableLogs)
        {
            Debug.Log($"[GameTimer] ResetTimer() -> Elapsed = 0s, Remaining = {FormatTime(RemainingTime)}");
        }

        NotifyTimerListeners();
    }

    /// <summary>
    /// Nhảy tới một mốc thời gian cụ thể (dùng cho phím debug T hoặc kiểm thử Editor).
    /// </summary>
    public void SetElapsedTime(float seconds)
    {
        if (isFinished)
        {
            return;
        }

        if (GameManager.Instance != null && GameManager.Instance.IsGameEnded)
        {
            return;
        }

        ElapsedTime = Mathf.Clamp(seconds, 0f, survivalDuration);
        GameSessionData.SurvivalTime = ElapsedTime;

        CheckFinalWave();
        NotifyTimerListeners();

        if (ElapsedTime >= survivalDuration)
        {
            CompleteSurvivalVictory();
        }
    }

    /// <summary>
    /// Định dạng số giây thành chuỗi mm:ss chuẩn cho TV3.
    /// </summary>
    public static string FormatTime(float seconds)
    {
        int totalSeconds = Mathf.Max(0, Mathf.FloorToInt(seconds));
        int minutes = totalSeconds / 60;
        int secs = totalSeconds % 60;
        return $"{minutes:00}:{secs:00}";
    }

    private bool ShouldTick()
    {
        if (GameManager.Instance != null)
        {
            return GameManager.Instance.CurrentState == GameState.Playing;
        }

        return Time.timeScale > 0.001f;
    }

    private void CheckFinalWave()
    {
        if (hasTriggeredFinalWave || finalWaveLeadSeconds <= 0f)
        {
            return;
        }

        if (ElapsedTime >= FinalWaveThreshold)
        {
            hasTriggeredFinalWave = true;
            if (enableLogs)
            {
                Debug.Log($"[GameTimer] Đã đạt mốc Final Wave ({FormatTime(ElapsedTime)} / {FormatTime(survivalDuration)})");
            }
            OnFinalWaveReached?.Invoke();
        }
    }

    private void CompleteSurvivalVictory()
    {
        if (isFinished)
        {
            return;
        }

        // Tránh kích hoạt Victory nếu trận đấu vừa chuyển sang GameOver ở cùng thời điểm
        if (GameManager.Instance != null && GameManager.Instance.CurrentState != GameState.Playing)
        {
            return;
        }

        isFinished = true;
        ElapsedTime = survivalDuration;
        GameSessionData.SurvivalTime = ElapsedTime;
        NotifyTimerListeners();

        if (enableLogs)
        {
            Debug.Log($"[GameTimer] Đạt mục tiêu sinh tồn ({FormatTime(survivalDuration)}) -> Kích hoạt Victory!");
        }

        OnVictoryReached?.Invoke();

        if (GameManager.Instance != null)
        {
            GameManager.Instance.Victory();
        }
    }

    private void NotifyTimerListeners()
    {
        OnTimerUpdated?.Invoke(RemainingTime);
        OnTimeProgressed?.Invoke(ElapsedTime, RemainingTime);
    }

#if UNITY_EDITOR
    [ContextMenu("Test / Jump to Final Wave (-3s)")]
    private void EditorTestJumpToFinalWave()
    {
        float target = Mathf.Max(0f, FinalWaveThreshold - 3f);
        SetElapsedTime(target);
        Debug.Log($"[GameTimer] Jump -> {FormatTime(ElapsedTime)} (chuẩn bị Final Wave tại {FormatTime(FinalWaveThreshold)})");
    }

    [ContextMenu("Test / Jump to Victory (-3s)")]
    private void EditorTestJumpNearVictory()
    {
        float target = Mathf.Max(0f, survivalDuration - 3f);
        SetElapsedTime(target);
        Debug.Log($"[GameTimer] Jump -> {FormatTime(ElapsedTime)} (còn 3 giây tới Victory)");
    }

    [ContextMenu("Test / Trigger Victory Now")]
    private void EditorTestTriggerVictoryNow()
    {
        SetElapsedTime(survivalDuration);
    }

    [ContextMenu("Test / Reset Timer")]
    private void EditorTestResetTimer()
    {
        ResetTimer();
    }
#endif
}
