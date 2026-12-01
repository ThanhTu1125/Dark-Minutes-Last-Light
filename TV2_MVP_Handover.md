# DARK MINUTES: LAST LIGHT – Hồ Sơ Bàn Giao TV2 (MVP)

- **Vai trò:** TV2 – Game System Programmer
- **Phiên bản Unity:** `6000.3.23f1` (URP 2D, New Input System, TextMeshPro)
- **Scene tích hợp chính:** `Assets/Scenes/GameScene.unity`
- **Namespace:** Global namespace (đồng bộ toàn dự án)

---

## 1. Danh Mục Script, Prefab & Asset Bàn Giao

### 1.1. File tạo mới thuộc TV2
- **Core (`Assets/Scripts/Core/`):**
  - `GameState.cs` – Enum 6 trạng thái trận đấu (`MainMenu`, `Playing`, `Paused`, `LevelUp`, `GameOver`, `Victory`).
  - `GameManager.cs` – Singleton quản lý state machine, `Time.timeScale`, `OnPlayerDied -> GameOver`, phím `Esc` tạm dừng, `ResetAllSystems()`, `RestartGame()`, `ReturnToHub()`.
  - `ObjectPoolManager.cs` & `PooledObject.cs` – Hệ thống Object Pooling dùng chung hỗ trợ `IPoolable`, tự thu hồi khi `SetActive(false)`.
- **Game Systems (`Assets/Scripts/Core/Systems/`):**
  - `XPSystem.cs` – Quản lý XP/Level đồng bộ với `PlayerStatus`, cung cấp `AddXP()`, `ResetSystem()`, `OnXPChanged`, `OnLevelUp`.
  - `EssenceOrb.cs` – Ngọc XP tương thích Pool (`IPoolable`), tự hút Magnet, chống nhặt trùng.
  - `XPRewardHandler.cs` – Lắng nghe `EnemyController.OnEnemyDied` để rớt `EssenceOrb` từ Pool (hoặc cộng thẳng XP).
  - `UpgradeSystem.cs` – Quản lý hàng đợi lên nhiều cấp, random 3 `UpgradeData`, áp dụng chỉ số thực vào TV1 và hoàn trả khi Reset.
  - `GameTimer.cs` – Nguồn thời gian duy nhất (Single Source of Truth), kích hoạt Final Wave và `GameManager.Victory()`.
- **Data (`Assets/Scripts/Core/Data/` & `Assets/ScriptableObjects/Upgrades/`):**
  - `UpgradeType.cs`, `UpgradeData.cs` (`Create > Dark Minutes > Upgrade Data`).
  - `Upgrade_Damage.asset`, `Upgrade_MoveSpeed.asset`, `Upgrade_MaxHealth.asset`.
- **Prefab (`Assets/Prefab/`):**
  - `EssenceOrb.prefab`.
- **Editor Setup Helpers (`Assets/Scripts/Editor/`):**
  - `TV2Stage1Setup.cs` → `TV2Stage6Setup.cs` (Menu Unity: `Dark Minutes > TV2 Setup`).

### 1.2. Script hiện có đã cập nhật tích hợp (giữ 100% tương thích API cũ)
- `Assets/Scripts/Gameplay/Enemies/EnemySpawner.cs` – Đồng bộ `GameManager.IsPlaying`, `ObjectPoolManager`, `GameTimer`, xử lý sạch `activeEnemies` khi trả về Pool, thêm `ResetSpawner()` và chế độ độ khó `MvpTiered` / `ContinuousLerp`.
- `Assets/Scripts/Gameplay/UI/UpgradeUIController.cs` – Kết nối `UpgradeSystem` hiển thị thẻ từ `UpgradeData` (giữ fallback khi chạy scene test độc lập).
- `Assets/Scripts/Gameplay/UI/HUDController.cs` – Lắng nghe `GameTimer` (`OnTimerUpdated`, `OnFinalWaveReached`, `OnVictoryReached`), thêm `ResetHUD()`.
- `Assets/Scripts/Gameplay/UI/GameOverUIController.cs` – Lắng nghe `GameManager.OnGameStateChanged` (`GameOver` / `Victory`), định tuyến nút `Retry` / `Hub` qua `GameManager`.

---

## 2. Tài Liệu API & Event Tích Hợp Cho TV1 và TV3

| Hệ thống (TV2) | API / Event công khai | Mục đích sử dụng (TV1 / TV3) |
| :--- | :--- | :--- |
| `GameManager.Instance` | `CurrentState`, `IsPlaying`, `IsGameEnded`, `OnGameStateChanged(GameState)`, `OnGameRestarting` | TV1 kiểm tra `IsPlaying`; TV3 ẩn/hiện Pause, Upgrade, Defeat, Victory Panel. |
| `GameManager.Instance` | `StartGame()`, `PauseGame()`, `ResumeGame()`, `TogglePause()`, `RestartGame()`, `ReturnToHub()` | TV3 gắn trực tiếp vào các nút UI tương ứng. |
| `ObjectPoolManager.Instance` | `Spawn(prefab, pos, rot)`, `Return(instance)`, `ReturnAll()`, `Prewarm(prefab, count)`, `GetActiveCount(prefab)` | TV1 dùng cho Enemy, Projectile, VFX có triển khai `IPoolable`. |
| `XPSystem.Instance` | `CurrentXP`, `RequiredXP`, `CurrentLevel`, `AddXP(int)`, `ResetSystem()`, `OnXPChanged(int, int)`, `OnLevelUp(int)` | TV3 cập nhật thanh XP/Level; TV1 gọi `AddXP()` từ rương/vật phẩm. |
| `UpgradeSystem.Instance` | `CurrentChoices`, `IsChoosingUpgrade`, `SelectUpgrade(int)`, `ApplyUpgrade(UpgradeData)`, `OnUpgradeChoicesPresented(int, IReadOnlyList<UpgradeData>)`, `OnUpgradeApplied(UpgradeData)`, `OnUpgradeFlowClosed` | TV3 hiển thị 3 thẻ từ `UpgradeData` và gọi `SelectUpgrade(index)` khi người chơi chọn. |
| `GameTimer.Instance` | `ElapsedTime`, `RemainingTime`, `SurvivalDuration`, `FinalWaveThreshold`, `FormatTime(float)`, `ResetTimer()`, `OnTimerUpdated(float)`, `OnTimeProgressed(float, float)`, `OnFinalWaveReached`, `OnVictoryReached` | TV3 hiển thị đồng hồ `mm:ss` và hiệu ứng cảnh báo Final Wave. |

---

## 3. Thông Số MVP Cân Bằng Gameplay

| Nhóm hệ thống | Tham số (Inspector) | Giá trị MVP hiện tại | Ghi chú Alpha/Beta |
| :--- | :--- | :--- | :--- |
| **GameTimer** | `survivalDuration` / `finalWaveLeadSeconds` | `300s` (5 phút) / `30s` | Đổi thành `1200s` (20 phút) cho bản chính thức. |
| **XP & Essence** | `EnemyController.expReward` / `fallbackExpIfZero` / `eliteExpMultiplier` | `15` / `10` / `x2` | Điều chỉnh theo từng `EnemyDataSO` và ngưỡng `PlayerStatus.experienceToNextLevel` (`100`). |
| **EssenceOrb** | `magnetRadius` / `magnetSpeed` | `2.8` / `10` | Tinh chỉnh phạm vi hút ngọc theo tốc độ chạy của Player. |
| **Upgrades (SO)** | `Upgrade_Damage` / `Upgrade_MoveSpeed` / `Upgrade_MaxHealth` | `+2` / `+0.5` / `+20` | `PlayerStatus` đang dùng hệ 3 Trái Tim: cân nhắc chỉnh `Upgrade_MaxHealth.value` về `1` khi cân bằng bản chơi thật. |
| **EnemySpawner** | `difficultyMode` / `tier1..4Interval` | `MvpTiered` (`3 / 2 / 1.5 / 1s`) | Có thể chuyển sang `ContinuousLerp` khi chạy trận 20 phút. |
| **EnemySpawner** | `maxEnemiesAlive` / `minSafeDistanceFromPlayer` | `70` / `4.5` | Giới hạn giữ ổn định FPS và tránh spawn đè lên Player. |
| **ObjectPoolManager** | `initialPools` (`Essence` / `ShadowBeast` / `ForestGhoul` / `DarkWraith`) | `50 / 25 / 15 / 10` | Pool tự mở rộng khi vượt ngưỡng khởi tạo. |

---

## 4. Hướng Dẫn Tích Hợp Trong `GameScene.unity`

1. Trong Hierarchy của `GameScene.unity`, toàn bộ hệ thống TV2 nằm dưới gốc `GameSystems`:
   - `GameManager`
   - `ObjectPoolManager`
   - `XPSystem`
   - `XPRewardHandler`
   - `UpgradeSystem`
   - `GameTimer`
2. Khi cần dựng lại trên một Gameplay Scene mới, mở Scene đó và chạy tuần tự menu **Dark Minutes > TV2 Setup > Stage 1 → Stage 6**, sau đó nhấn `Ctrl + S` để lưu Scene.

---

## 5. Checklist Nghiệm Thu MVP (TV2)

- [x] `GameManager` quản lý `Playing`, `Paused`, `LevelUp`, `GameOver`, `Victory` và `Time.timeScale`.
- [x] Enemy chết cộng XP đúng một lần (qua `EnemyController.OnEnemyDied` → `EssenceOrb` → `XPSystem`).
- [x] Đủ XP tự động tăng Level và phát event.
- [x] Level Up tạm dừng gameplay (`GameState.LevelUp`, `Time.timeScale = 0`).
- [x] Hiển thị 3 thẻ `UpgradeData` ScriptableObject và hỗ trợ hàng đợi lên nhiều cấp liên tiếp.
- [x] Chọn Upgrade áp dụng chỉ số thực vào `PlayerStatus` / `WeaponController`.
- [x] `EnemySpawner` sinh quái từ `ObjectPoolManager`, có khoảng cách an toàn quanh Player và tăng độ khó theo thời gian.
- [x] `EnemySpawner` và `GameTimer` tự dừng khi `Paused`, `LevelUp`, `GameOver`, `Victory`.
- [x] `GameTimer` cập nhật đồng hồ cho `HUDController` và kích hoạt `Victory` khi hết giờ.
- [x] `PlayerStatus.OnPlayerDied` kích hoạt `GameOver` đúng một lần, không xung đột với `Victory`.
- [x] `RestartGame()` reset toàn bộ hệ thống (XP, Level, Timer, Spawner, Upgrade, Pool, `GameSessionData`) sạch sẽ qua nhiều trận liên tiếp.
- [x] Không phát sinh `NullReferenceException` trong toàn bộ vòng lặp MVP.
- [x] Đồng bộ đầy đủ với `HUDController`, `UpgradeUIController`, `GameOverUIController` của TV3.

---

## 6. Ghi Chú Phối Hợp Chuyển Sang Giai Đoạn Alpha (TV1 & TV3)

1. **Trước khi build nộp bài:** Tắt `enableDebugHotkeys` trên `EnemySpawner`, `HUDController`, `GameOverUIController` và ẩn/xóa các object test (`Test_HealthPickup`, `Test_ExpPickup`, `Test_TrainingDummy`) nếu không cần demo.
2. **Gửi TV1:**
   - Sửa lỗi ngược điều kiện ở `PlayerAudio.OnDestroy()`: `if (playerStatus != null) return;` → `if (playerStatus == null) return;`.
   - Có thể chuyển `WeaponController.SpawnSingleBullet()` từ `Instantiate` sang `ObjectPoolManager.Instance.Spawn(bulletPrefab, ...)` để tái sử dụng `PlayerBullet.prefab` (đã cài sẵn `IPoolable`).
   - Nếu sau này cần Soft Restart không reload Scene, bổ sung hàm `PlayerStatus.ResetPlayer()`.
3. **Gửi TV3:**
   - Gắn `PausePanel` lắng nghe `GameManager.Instance.OnGameStateChanged` khi nhận `GameState.Paused` / `GameState.Playing` (phím `Esc` đã được xử lý sẵn trong `GameManager`).
   - Thay ký tự emoji `⚠` trong cảnh báo Final Wave của `HUDController` để loại bỏ warning font `LiberationSans SDF`.
