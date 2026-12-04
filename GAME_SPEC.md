# DARK MINUTES: LAST LIGHT – Game Design & Technical Architecture Spec (Alpha)

## 1. Project Context & Technical Constraints
- **Thể loại:** Active Top-Down Survival / Bullet Heaven / Roguelite (lấy cảm hứng từ *20 Minutes Till Dawn*).
- **Engine & Stack:** Unity `6000.3.23f1` LTS, Universal Render Pipeline 2D (URP 2D), New Input System (`UnityEngine.InputSystem`), TextMeshPro.
- **Quy ước Code:** Global namespace (đồng bộ codebase MVP hiện có), tương thích API Unity 6 (`FindFirstObjectByType`, `FindObjectsByType`, `Rigidbody2D.linearVelocity`), tuyệt đối không dùng Input Manager cũ (`UnityEngine.Input`).
- **Quy tắc Tích hợp Asset Miễn Phí:** Không hardcode tên sprite, kích thước pixel hay animation clip trong logic gameplay lõi. Mọi thực thể, vũ khí, nâng cấp, wave đều cấu hình qua `ScriptableObject` / data config để tự thích ứng với asset hiện có hoặc thay thế sau này.
- **Nền tảng MVP đã có (phải kế thừa, không viết trùng):**
  - `Assets/Scripts/Core/`: `GameState.cs`, `GameManager.cs`, `ObjectPoolManager.cs`, `PooledObject.cs`.
  - `Assets/Scripts/Core/Systems/`: `XPSystem.cs`, `EssenceOrb.cs`, `XPRewardHandler.cs`, `UpgradeSystem.cs`, `GameTimer.cs`.
  - `Assets/Scripts/Core/Data/`: `UpgradeType.cs`, `UpgradeData.cs`.
  - `Assets/Scripts/Gameplay/`: `PlayerStatus.cs`, `PlayerController.cs`, `WeaponController.cs`, `Projectile.cs`, `EnemyController.cs`, `EnemySpawner.cs`, `MapController.cs`, `ChunkDecorator.cs`, `HUDController.cs`, `UpgradeUIController.cs`, `GameOverUIController.cs`, `PauseUIController.cs`.

---

## 2. Core Gameplay Loop & Match State Machine
- **Vòng lặp chính:** `Init / Loadout` (nạp Runes, nhân vật, vũ khí, độ khó Darkness) → `Playing` (di chuyển, ngắm/bắn/nạp đạn, sinh quái theo Wave, nhặt Essence) → `LevelUp` (tạm dừng, chọn 1 trong N nâng cấp, mở khóa Synergy) → `BossPhase` (chạm mốc thời gian, sinh Boss, khóa biên đấu trường) → `Victory` / `GameOver` (tổng kết & lưu tiến trình) → `Restart` / `Hub`.
- **Trạng thái quản lý tập trung tại `GameManager`:** `MainMenu`, `Playing`, `Paused`, `LevelUp`, `BossPhase` *(Alpha A3)*, `GameOver`, `Victory`.

---

## 3. Active Combat & Weapon State Machine (Alpha A5)
- **Tách biệt Di chuyển & Ngắm:** Di chuyển bằng `WASD`/Gamepad; vũ khí xoay độc lập theo con trỏ chuột hoặc tự khóa mục tiêu gần nhất khi bật `AutoAim` (`OverlapCircleNonAlloc`).
- **Weapon State Machine:**
  - `Ready`: `currentAmmo > 0` và `fireCooldown <= 0`.
  - `Firing`: Tiêu hao đạn, phát `CombatEventBus.OnShoot`, áp dụng `firingMoveSpeedMultiplier` giảm tốc chạy trong lúc bắn.
  - `Reloading`: Kích hoạt khi cạn băng đạn hoặc bấm nạp thủ công (`currentAmmo < magSize`); chạy thanh tiến trình `reloadDuration`, hoàn tất đầy đạn và phát `CombatEventBus.OnReload`.
- **Projectile Model:** Cấu hình qua data gồm tốc độ, tầm bắn, `pierceCount`, `bounceCount`, `spreadAngle`, và tích hợp `IPoolable` qua `ObjectPoolManager`.

---

## 4. Dynamic Stats, Upgrade Pool & Synergies (Alpha A1–A2)
- **Stat + StatModifier System:**
  - Các chỉ số lõi: `MaxHP`, `MoveSpeed`, `Damage`, `FireRate`, `ReloadSpeed`, `CritChance`, `CritDamage`, `PickupRadius`, `ProjectileCount`, `ProjectileSpeed`, `Pierce`.
  - Công thức chuẩn: `FinalValue = (BaseValue + Sum(Flat)) * (1 + Sum(PercentAdd)) * Product(1 + PercentMult)`.
- **UpgradeData v2 & Pool Filter:**
  - Thuộc tính: `upgradeId`, `tags` (`Fire`, `Lightning`, `Frost`, `Crit`, `Reload`, `Survival`, `Summon`), `maxRank`, `prerequisites` (ID/tag bắt buộc), `isSynergy`, danh sách `StatModifierData`.
  - Roll Pool tự loại thẻ đạt `maxRank` hoặc chưa đủ điều kiện, và tự bơm thẻ `Synergy` khi `HashSet<string> ownedIds` / `ownedTags` thỏa mãn `SynergyRuleSO`.

---

## 5. Event-Driven Combat & Status Effects (Alpha A1 & A4)
- **CombatEventBus (Zero-allocation structs):**
  - `OnShoot(WeaponContext)`, `OnHit(HitContext)`, `OnKill(KillContext)`, `OnReload(WeaponContext)`, `OnTakeDamage(DamageContext)`, `OnHeal(HealContext)`.
- **Debuff Components trên `EnemyController` (`StatusEffectController`):**
  - `Burn`: Sát thương định kỳ theo tick.
  - `Freeze`: Đặt hệ số tốc độ di chuyển về `0`, khóa animation; khi nhận đủ ngưỡng sát thương sẽ nổ `Shatter` gây sát thương theo % máu tối đa.
  - `Curse`: Đánh dấu đếm ngược (`0.75s–1.0s`), hết giờ kích nổ sát thương lớn một lần.
- **Hiệu ứng chuỗi:** Sét lan (`Lightning Chain`), nổ xác (`OnKill`), kỹ năng nạp đạn (`OnReload`) đều lắng nghe `CombatEventBus` và dùng `Physics2D.OverlapCircleNonAlloc`.

---

## 6. High-Entity Performance, Spawning & Meta-Progression (Alpha A0, A3, A6)
- **Object Pooling:** Toàn bộ `Enemy`, `PlayerBullet`, `EssenceOrb`, `FloatingDamageText` phải đi qua `ObjectPoolManager` (không `Instantiate`/`Destroy` trong vòng lặp chiến đấu).
- **Physics & Zero-Allocation:** Phân chia Layer & Collision Matrix rõ ràng (`Player`, `PlayerProjectile`, `Enemy`, `Pickup`, `Obstacle`); ưu tiên `OverlapCircleNonAlloc` và tách quái nhẹ thay vì va chạm cứng nặng nề.
- **Wave Spawner & Arena:** Cấu hình bằng `WaveDataSO` theo trục thời gian, sinh quái ở vành đai ngoài khung nhìn Camera (Off-screen ring spawning); khóa biên đấu trường hình tròn khi vào `BossPhase`.
- **Meta-Progression (`SaveManager` JSON) & Độ khó `Darkness` (0–15):** Lưu mở khóa nhân vật/vũ khí, tiền tệ, bảng ngọc `Runes` (áp dụng `StatModifier` nền đầu trận) và cấp `Darkness` (Global Modifiers cho máu/tốc độ quái, tỷ lệ XP).

---

## 7. Asset Mapping (Tài nguyên thực tế trong Repo + Universal 2D Built-in)
| Hạng mục | Nguồn Asset sử dụng |
| :--- | :--- |
| Player & Vũ khí | `Assets/Art/Sprites/The Male adventurer - Free/`, `Assets/The Female Adventurer - Free/`, `Assets/ScriptableObjects/Weapons/` |
| Quái thường | `Assets/Prefab/Enemy_*.prefab` + mở rộng từ `Assets/32rogues-0.5.0/` & `Assets/ScriptableObjects/Enemies/` |
| Boss & Elite | `Assets/Golems_Free_Version/` (Golem Orange = Final Boss, Golem Blue = Elite/Mini-Boss; đủ 5 sheet: idle/walk/attack/hurt/die) |
| Đạn & Nguyên tố | `Assets/Effect and Bullet 16x16/` (`Fire`, `Water`, `Purple`, `Green`) |
| Icon Upgrade / Synergy / Runes | `Assets/Free - Raven Fantasy Icons/Separated Files/32x32/` (hoặc `64x64/`) |
| Môi trường & Cây cối | `Assets/Seasonal Tilesets/`, `Assets/separate/separate/`, `Assets/The Higalina Vault/Trees/` |
| Tia sét / Vòng khóa Boss | Universal 2D built-in: `LineRenderer` + `Sprites-Default` + URP `Bloom` |
| VFX Debuff (`Burn`/`Freeze`/`Curse`) | Universal 2D built-in: `SpriteRenderer.color` tint + `Particle System` (`Default-Particle`) |
| Thanh nạp đạn / Boss HP / Damage Text | Universal 2D built-in: UI `Image` (`Filled`), World-Space `TextMeshPro` (Pooled) |
| Ánh sáng *Last Light* | URP 2D: `Global Light 2D` + `Point Light 2D` (Player) + `DefaultVolumeProfile.asset` (`Bloom`, `Vignette`) |
| Âm thanh (hiện 0 file audio) | `SoundManager` nhận `AudioClip` qua SO + fallback âm thanh thủ tục bằng `AudioClip.Create` |

---

## 8. Lộ trình Triển khai Alpha
- **A0:** `GAME_SPEC.md`, đưa `PlayerBullet` vào `ObjectPoolManager`, `FloatingDamageText` (Pool), Collision Layer Matrix, dọn sạch & hạ tông tối nền `GameScene.unity`.
- **A1:** `StatModifier` System + `PlayerStatsContainer` + `CombatEventBus`.
- **A2:** `UpgradeSystem v2` (`id`, `tags`, `maxRank`, `prerequisites`) + `SynergyRuleSO` + bộ 12–15 thẻ Alpha.
- **A3:** `WaveDataSO` (Off-screen ring spawn) + `BossPhase` (Golem Boss) + Arena Boundary Lock + Boss HP UI.
- **A4:** `StatusEffectController` (`Burn`, `Freeze`+`Shatter`, `Curse`) + Sét lan (`LineRenderer` + `OverlapCircleNonAlloc`).
- **A5:** `WeaponController` State Machine (`Ready`/`Firing`/`Reloading`, `AutoAim`, `bounceCount`) + Reload Bar + URP 2D Lighting/Bloom + `SoundManager`.
- **A6:** `SaveManager` (JSON) + Bảng Ngọc `Runes` + Độ khó `Darkness` (0–15) tích hợp tại `Hub.unity`.
