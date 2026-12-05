# DARK MINUTES: LAST LIGHT – Project Rules & Alpha Handoff

## 1. Môi trường & Ràng buộc Kỹ thuật Bắt buộc
- **Engine:** Unity `6000.3.23f1` LTS (URP 2D), New Input System (`UnityEngine.InputSystem`), TextMeshPro.
- **Namespace & API:** Giữ **global namespace** đồng bộ toàn dự án. Dùng API Unity 6 (`FindFirstObjectByType`, `FindObjectsByType`, `Rigidbody2D.linearVelocity`). Không dùng Input Manager cũ (`UnityEngine.Input`).
- **Kiến trúc Zero-Allocation:** Không `Instantiate`/`Destroy` hay cấp phát rác bộ nhớ trong vòng lặp chiến đấu (`Update`/`FixedUpdate`). Toàn bộ thực thể động đi qua `ObjectPoolManager` + `CombatEventBus` (`readonly struct`).
- **An toàn chỉnh sửa Scene & Prefab:** Không sửa trực tiếp text trong `.unity` hoặc `.prefab` cho các thiết lập phức tạp; luôn tạo Editor Setup script trong `Assets/Scripts/Editor/` dưới menu `Dark Minutes/Alpha Setup/...` để áp dụng qua Unity Editor API và giữ tương thích ngược với các `[SerializeField]` hiện có.
- **Tích hợp Asset:** Không hardcode tên sprite hay clip vào logic lõi; đọc qua `ScriptableObject` hoặc cấu hình Inspector. Tham chiếu chi tiết tại `@GAME_SPEC.md`.

## 2. Quy trình Làm việc & Git Commit
- **Đọc trước khi sửa:** Trước mỗi chặng mới, luôn kiểm tra chỉ đọc (read-only) các script/asset liên quan và lập kế hoạch để người dùng duyệt trước khi viết code.
- **Kiểm tra trùng lặp:** Trước khi tạo script/class mới, quét `Assets/` đảm bảo chưa trùng tên.
- **Quy tắc Commit chốt chặng:** Chỉ commit cục bộ sau khi người dùng xác nhận đã test qua trên Unity Editor; **KHÔNG** tự ý chạy `git push`.
- **4 file hệ thống luôn bỏ qua khi stage commit:**
  - `Assets/TextMesh Pro/Resources/Fonts & Materials/LiberationSans SDF - Fallback.asset`
  - `Packages/manifest.json`
  - `Packages/packages-lock.json`
  - `ProjectSettings/Packages/com.unity.ai.assistant/Settings.json`

## 3. Tiến độ Alpha Hiện tại (Đã nghiệm thu & Commit)
- **Chặng A0 (Hoàn tất):** Tạo `GAME_SPEC.md`, đưa `PlayerBullet` và `FloatingDamageText` (Zero-GC TMP) vào `ObjectPoolManager`, cấu hình Collision Layer Matrix an toàn, ẩn test object và hạ tông tối nền `GameScene.unity`.
- **Chặng A1 (Hoàn tất):** Triển khai `StatModifier` System (`Base + Flat`, `PercentAdd`, `PercentMult`), `PlayerStatsContainer` (14 `StatType`), `CombatEventBus` (`OnShoot`, `OnHit`, `OnKill`, `OnReload`, `OnTakeDamage`, `OnHeal`), và chí mạng hiển thị số vàng kèm `!`.
- **Chặng A2 (Hoàn tất):** Nâng cấp `UpgradeData` + `UpgradeSystem v2` (`upgradeId`, `tags`, `maxRank`, `prerequisites`, `SynergyRuleSO`), tạo bộ 15 thẻ Alpha (9 thẻ 3 nhánh Fire/Lightning/Frost + 3 thẻ MVP v2 + 3 Synergy dùng icon 64x64 từ `Free - Raven Fantasy Icons`), và sửa `HUDController` sinh icon trái tim động theo `MaxHP`.
- **Nâng cấp Map (Hoàn tất):** Chuyển từ Arena cố định sang **Infinite 3x3 Chunk Repositioning** Zero-Allocation (`Ground.prefab` 24x24 đối xứng), giữ duy nhất cây thông pixel nhỏ (`Grassland_entities (16 x 16)_1`) phân bố Jittered Grid 4x3 (~3.7 cây/màn hình), `BoxCollider2D` ôm sát thân gỗ (`size 0.12x0.13`, `offset Y -0.155`), tắt Arena clamp trên `PlayerController`/`EnemySpawner`/`CameraFollow`, cân bằng `PlayerStatus.speed = 3.8f`.
- **Chặng A3 (Hoàn tất):** Triển khai `WaveDataSO` (5 giai đoạn + Off-screen ring spawn theo `Camera.main`), `GameState.BossPhase` + `BossPhaseManager` (dừng đếm `GameTimer` trong `BossPhase`, bảo toàn `resumeCombatState` khi Pause/LevelUp), Golem Blue Elite & Golem Orange Final Boss (cắt lưới `90x64` PPU=100 với `GolemSpriteAnimator`/`GolemBossBehavior` Ground Slam + Phase 2 Charge Lunge), vòng khóa đấu trường tròn `BossArenaController` (`LineRenderer`), `BossHealthBarUI`, phím debug `F7`/`T`, `AlphaA3Setup.cs` và `AlphaA3SmokeTester.cs`.

## 4. Điểm dừng Tiếp theo
- **Đang chờ bắt đầu Chặng A4:** `StatusEffectController` (`Burn`, `Freeze`+`Shatter`, `Curse`) + Sét lan (`LineRenderer` + `OverlapCircleNonAlloc`).
- Các chặng tiếp theo (A5 Weapon Reload State Machine + URP 2D Lighting + SoundManager, A6 SaveManager + Runes + Darkness) xem đầy đủ tại `@GAME_SPEC.md`.