# TỔNG HỢP TIẾN ĐỘ DỰ ÁN & KẾ HOẠCH TRIỂN KHAI CHI TIẾT KHUNG 3 – KHUNG 4
## DỰ ÁN: *THE CRADLE OF LIGHT* — VERTICAL SLICE (VÙNG GIÓ)
> **Mục đích tài liệu:** Bản tổng hợp trạng thái toàn bộ project (Context Handoff để mở phiên chat mới) + hướng dẫn từng bước dọn nốt Khung 2 và triển khai hoàn chỉnh **Khung 3 (`08/12–12/12`)** & **Khung 4 (`13/12–17/12`)** cho **Nguyễn Hiếu Thuận (Thuận — nhánh `ruby`)**.  
> **Ngày rà soát:** `04/12/2026` | **Commit đồng bộ mới nhất trên `dev` & `ruby`:** `8b4ce9f`  
> **Tài liệu chuẩn gốc:** `Assets/GDD/planing.md`, `Assets/GDD/schema_design.md`, `Assets/GDD/Team 3009 - GDD - 23127052_23127125.docx.md`

---

# PHẦN 1: BẢN TỔNG HỢP HIỆN TRẠNG PROJECT (CONTEXT HANDOFF CHO CHAT MỚI)

## 1.1 Thông số Môi trường & Quy ước Kỹ thuật Bắt buộc (Unity 6.6)
- **Engine:** Unity `6000.6.6f1` (Unity 6.6), URP 2D (`17.6.0`), New Input System (`1.20.0`), TextMeshPro (Essentials đã cài), 2D Tilemap + Aseprite Importer.
- **Lưu ý API Unity 6.6 bắt buộc tuân thủ (tránh cảnh báo/lỗi):**
  - Dùng `FindAnyObjectByType<T>()` thay cho `FindFirstObjectByType<T>()` (đã bị deprecated `CS0618` trên Unity 6.6).
  - Dùng `Rigidbody2D.linearVelocity` thay cho `velocity`.
  - Dùng `UnityEngine.InputSystem` (`Keyboard.current`, `Mouse.current`, `PlayerInput`) thay cho Legacy `Input.GetKeyDown`.
  - Đèn điểm 2D trong URP 2D là **`Light → Spot Light 2D`** (`Outer Angle = 360°`, `Light2D` thuộc `UnityEngine.Rendering.Universal`).
  - UI dùng **TextMeshPro (`Button - TextMeshPro`, `Text - TextMeshPro`)**, không dùng `Legacy`.
- **Quy ước Namespace:** Toàn bộ code mới dùng `CradleOfLight.*` (`CradleOfLight.Core`, `CradleOfLight.Core.SaveSystem`, `CradleOfLight.Core.Audio`, `CradleOfLight.Player`, `CradleOfLight.Environment.Interfaces`, `CradleOfLight.Environment.Puzzles`, `CradleOfLight.Environment.Interactables`, `CradleOfLight.Environment.Hazards`, `CradleOfLight.Enemies.Base`, `CradleOfLight.Enemies.AI`, `CradleOfLight.Enemies.Bosses`, `CradleOfLight.NPC`, `CradleOfLight.Upgrades`, `CradleOfLight.UI`).
- **Quy tắc chống xung đột Git (Zero-Conflict):**
  - **Thuận độc quyền:** `Scripts/Core/` *(trừ `Camera/`)*, `Scripts/Environment/`, `Scripts/Enemies/Base/`, `Scripts/Enemies/AI/`, `Scripts/NPC/`, `Scripts/Upgrades/`, `Scripts/UI/`, `Audio/`.
  - **Huy độc quyền:** `Scripts/Player/`, `Scripts/Projectiles/`, `Scripts/Core/Camera/`, `Scripts/Enemies/Bosses/`, `Art/`, `Animations/`, `Settings/`.
  - **Prefab 2 tầng:** `PrefabRoot` (Script logic + Collider) → con `Visuals` (`SpriteRenderer` / `Animator` / `Light2D`).
  - **Scene thử nghiệm riêng:** `Assets/Project/Scenes/Prototypes/Thuan.unity` và `Huy.unity`.

## 1.2 Tiến độ Tổng thể tính đến ngày 04/12/2026
- **Mốc 1 — Báo cáo tiến độ (`14/12/2026`, mục tiêu merge `milestone-1-report` ngày `12/12`):** Chơi trọn vẹn `LVL01_AwakeningHollow` (5 phòng Tutorial).
- **Mốc 2 — Vấn đáp chính thức (`25/12/2026`):** Hoàn thiện 100% Vertical Slice Vùng Gió (`LVL-01 → Hub → AREA-03 → LVL-02 → LVL-03 + Boss Lõi Gió + Đại Bác Dịch Chuyển`).

| Thành viên | Trạng thái trên nhánh `dev` (`8b4ce9f`) | Đánh giá so với lịch `planing.md` |
| :--- | :--- | :--- |
| **Thuận (`Ruby`)** | ✅ **100% Khung 1** + ✅ **~95% Khung 2** (đủ 35 file C#, 17 Prefab, `Ambiment.mp3`, `Thuan.unity` đã test) | **Nhanh hơn lịch ~3 ngày** *(chỉ còn dọn 2 việc nhỏ Khung 2: gán Layer vào 14 Prefab + thêm 4–5 SFX cơ bản)* |
| **Huy (`Pipi1225`)** | ✅ **100% Phase 1A** (PR #8 ngày 02/12: Layers, Sorting Layers, Gravity `-25`, `SG_WhiteOutline` + `Mat_WhiteOutline`, `PlayerInput`, refactor `PlayerController` + `PlayerMovement`) | **Chậm ~2–3 ngày trên `dev`** *(chưa đẩy Phase 1B & Khung 2: `PlayerStats/Abilities/Combat/Interaction/LightAura`, `LightProjectile/FloatingOrb/EnemyProjectile/LightShard`, `Camera`, `TutorialDarkCore`, Art/Tilemap LVL-01)* |

> **CẢNH BÁO KỸ THUẬT CẦN NHẮN HUY NGAY:**  
> Trong commit `34745c5`, Huy đã sửa đúng `Gravity Y = -25` trong `ProjectSettings/Physics2DSettings.asset`, **nhưng lại cấu hình nhầm Layer Collision Matrix ở `Physics (3D)` (`ProjectSettings/DynamicsManager.asset`)**. Hiện tại bảng `m_LayerCollisionMatrix` trong `ProjectSettings/Physics2DSettings.asset` vẫn đang là `ffff...` (tất cả layer 2D đang va chạm nhau hết). Cần nhắn Huy tick lại ma trận va chạm ở **`Project Settings → Physics 2D`** (đặc biệt: `LightProjectile` bỏ qua `Player`; `Enemy` bỏ qua `Enemy`; `WindZone` chỉ tương tác `Player` & `LightProjectile`).

## 1.3 Kiểm kê Mã nguồn & Prefab Hiện có (Đã kiểm chứng trực tiếp)

### A. Toàn bộ 37 file C# hiện có trong `Assets/Project/Scripts/`
1. **Interfaces (`Environment/Interfaces/`) — 3 file (Thuận):** `IInteractable.cs`, `IDamageable.cs`, `IActivatable.cs` *(đã đóng băng hợp đồng)*.
2. **Enums — 8 file (Thuận):** `GameState.cs`, `MirrorType.cs`, `BloomState.cs`, `WindZoneType.cs`, `CannonState.cs`, `BossPhase.cs`, `NPCState.cs`, `UpgradeType.cs`.
3. **Core (`Scripts/Core/`) — 7 file (Thuận):**
   - `GameManager.cs` (Singleton `DontDestroyOnLoad`, `ChangeState`, `SetBulletTime(0.1f)`, `ResumeFromPause`, `LoadSceneAsync`, `TriggerGameOver`, `TriggerVictory`, events `OnStateChanged`, `OnBulletTimeChanged`).
   - `RoomController.cs` (Gợi ý 3 cấp `30s/60s/90s`, `RegisterMissedShot`, `EventNPC.MarkAsMissed()` khi rời phòng, `ClearRoom()` sáng phòng + thưởng 5 LS).
   - `SaveSystem/GameSaveData.cs`, `WorldState.cs`, `SaveManager.cs` (DTO `List<T>` tách biệt `WorldState` `HashSet<string>`, `SaveGame`, `LoadGame`, `TriggerAutosave`, event `OnAutosaveTriggered`).
   - `Audio/SoundData.cs`, `Audio/AudioManager.cs` (Singleton, `defaultBGM`, `PlayBGM` fade 2.0s, `PlaySFX` 2D spatial panning, `SetLowPassFilter` 0.2s tự nghe `GameManager`, lưu Volume `PlayerPrefs`).
4. **Environment (`Scripts/Environment/`) — 10 file (Thuận):**
   - `Puzzles/`: `EnergyPylon.cs` (có `SetHintHighlight`), `SealGate.cs`, `LightPressurePad.cs`, `ReflectionMirror.cs` *(đủ cả 3 chế độ kể cả `AutoRotating_Clockwise`)*, `RemotePedestal.cs`, `RadiantBloom.cs` (`8s` sáng / `60s` hồi), `WindZone.cs` (chu kỳ `3s/2s` + `reverseInsteadOfPause` + fix `isPlayerInside`).
   - `Interactables/`: `CheckpointAltar.cs`, `ShadowCage.cs`.
   - `Hazards/`: `DarkSpikes.cs` *(đã fix chống double-hit)*, `DarkAbyss.cs`.
5. **Enemies & NPC (`Scripts/Enemies/`, `Scripts/NPC/`) — 5 file (Thuận):**
   - `Enemies/Base/`: `EnemyBase.cs` (`abstract`), `BossBase.cs` (`abstract` — **đã có sẵn trên `dev` để Huy kế thừa làm `TutorialDarkCore` & `WindCoreBoss`**).
   - `Enemies/AI/`: `ShadowSpitter.cs`.
   - `NPC/Base/NPCBase.cs` (`abstract`), `NPC/EventNPC.cs`.
6. **UI (`Scripts/UI/`) — 3 file (Thuận):** `HUDController.cs`, `DialogueUI.cs`, `PauseMenuUI.cs`.
7. **Player (`Scripts/Player/`) — 2 file (Huy):** `PlayerController.cs` (SRP, đủ 10 Input events + `SetControlEnabled`), `PlayerMovement.cs` (`4.5 u/s`, `jumpForce = 12`, `gravity = 25`, Coyote `0.1s`, `DropThroughPlatform` `0.3s`, `SetWindSpeedMultiplier`).

### B. Toàn bộ 17 Prefab hiện có trong `Assets/Project/Prefabs/`
- `Core/`: `GameManager.prefab` *(đã gắn con `AudioManager`)*
- `UI/`: `HUDCanvas.prefab`, `DialogueCanvas.prefab`, `PauseMenuCanvas.prefab`
- `Environment/`: `EnergyPylon.prefab`, `SealGate.prefab`, `LightPressurePad.prefab`, `ReflectionMirror.prefab`, `RemotePedestal.prefab`, `RadiantBloom.prefab`, `WindZone.prefab`, `CheckpointAltar.prefab`
- `Hazards/`: `DarkSpikes.prefab`, `DarkAbyss.prefab`, `ShadowCage.prefab`
- `Characters/`: `EventNPC.prefab`
- `Enemies/`: `ShadowSpitter.prefab`

### C. Bảng Hợp đồng `static event` (Để Huy nối khi làm Player / Projectiles / Camera)
Toàn bộ code Khung 1–2 của Thuận đều decoupled qua các event sau — khi Huy làm xong `PlayerStats`, `PlayerMovement`, `PlayerCombat`, `CameraFollow2D`, chỉ cần đăng ký vào các event này:
- `DarkSpikes.OnPlayerHitSpikes(GameObject player, int dmg, Vector2 sourcePos, bool respawnSafe)` → `PlayerStats.TakeDamage`
- `DarkAbyss.OnPlayerFellIntoAbyss(GameObject player)` → `PlayerStats.FallIntoAbyss`
- `CheckpointAltar.OnCheckpointReached(GameObject player, Vector3 respawnPos)` → `PlayerStats.RestoreFullStats`
- `WindZone.OnPlayerWindZoneStateChanged(GameObject player, WindZone zone, bool isInside)` → `PlayerMovement.SetWindSpeedMultiplier`
- `WindZone.OnProjectileWindDeflect(GameObject projectile, Vector2 windDelta)` → `LightProjectile.ApplyWindForce`
- `RoomController.OnHintTier2Changed(RoomController room, bool active)` → `PlayerCombat` (đổi laser xanh ngọc)
- `RoomController.OnRoomClearedShardReward(int amount)` → `PlayerStats.AddLightShards`
- `PauseMenuUI.OnScreenShakeSettingChanged(bool enabled)` → `CameraFollow2D.enableScreenShake`

### D. Layers & Sorting Layers hiện có (`ProjectSettings/TagManager.asset`)
- **Layers:** `6: Ground`, `7: Player`, `8: OneWayPlatform`, `9: Enemy`, `10: LightProjectile`, `11: EnemyProjectile`, `12: MirrorSurface`, `13: MirrorFrame`, `14: Interactable`, `15: Hazard`, `16: WindZone`.
- **Sorting Layers:** `Default`, `Background_Parallax`, `Environment_Tilemap`, `Props_Interactive`, `Characters`, `Projectiles_Laser`, `VFX_Foreground`.

---

# PHẦN 2: DỌN NỐT 2 VIỆC NHỎ CỦA KHUNG 2 (ƯỚC TÍNH 30 PHÚT)

## Bước 2.1 — Gán đúng Layer & Sorting Layer cho 14 Prefab (hiện đang ở Layer `0: Default`)
Mở từng Prefab trong `Assets/Project/Prefabs/` (Prefab Mode) và thiết lập chính xác theo bảng sau *(giữ nguyên 3 UI Canvas ở Layer `5: UI` và `GameManager` ở `0: Default`)*:

| Prefab | Root Layer | Child Object đặc biệt & Layer | Sorting Layer cho `Visuals` (`SpriteRenderer`) |
| :--- | :--- | :--- | :--- |
| `ReflectionMirror.prefab` | `Default` | `MirrorSurface` → **`MirrorSurface` (12)**<br>`MirrorFrame` → **`MirrorFrame` (13)** | `Props_Interactive` |
| `RemotePedestal.prefab` | **`Interactable` (14)** | `Visuals` → `Interactable` | `Props_Interactive` |
| `CheckpointAltar.prefab` | **`Interactable` (14)** | `Visuals`, `FlameVisual` → `Interactable` | `Props_Interactive` |
| `ShadowCage.prefab` | **`Interactable` (14)** | `Visuals` → `Interactable` *(Order in Layer = 2)* | `Props_Interactive` |
| `EventNPC.prefab` | **`Interactable` (14)** | `Visuals` → `Interactable` | `Characters` |
| `EnergyPylon.prefab` | **`Default`** *(hoặc `Interactable` tùy LayerMask đạn của Huy — **nên thống nhất với Huy**: để `Interactable` hoặc `Default`, miễn `LightProjectile` quét trúng)* | `Visuals` → cùng Layer Root | `Props_Interactive` |
| `RadiantBloom.prefab` | **`Interactable` (14)** *(trúng đạn qua `IDamageable`, KHÔNG implement `IInteractable` nên `PlayerInteraction` sẽ tự bỏ qua)* | `Visuals` → `Interactable` | `Props_Interactive` |
| `SealGate.prefab` | **`Default`** (Root giữ Trigger đi qua) | **`DoorVisual`** (giữ `BarrierCollider`) → **`Ground` (6)** *(để chặn Player & đạn như tường đá)* | `Props_Interactive` |
| `LightPressurePad.prefab` | **`Default`** (Trigger chạm Player) | `Visuals` → `Default` | `Props_Interactive` |
| `WindZone.prefab` | **`WindZone` (16)** | `Visuals` → `WindZone` | `VFX_Foreground` *(Alpha thấp)* |
| `DarkSpikes.prefab` | **`Hazard` (15)** | `Visuals` → `Hazard` | `Props_Interactive` |
| `DarkAbyss.prefab` | **`Hazard` (15)** | `Visuals` → `Hazard` | `Environment_Tilemap` |
| `ShadowSpitter.prefab` | **`Enemy` (9)** | `Visuals` → `Enemy` | `Characters` |

> **Lưu ý về `Mat_WhiteOutline.mat` của Huy:** Bạn chưa cần đổi material hàng loạt ngay hôm nay, nhưng nên thử gán `Assets/Project/Art/Materials/Mat_WhiteOutline.mat` lên `RemotePedestal` để kiểm tra shader hoạt động tốt với `SpriteRenderer` chưa.

## Bước 2.2 — Chuẩn hóa `Audio/` & Bổ sung SFX cơ bản LVL-01 (`M09.06`)
1. Đổi tên `Assets/Project/ScriptableObjects/Audio/NewSoundData.asset` → **`BGM_LVL01_Ruined.asset`** (`soundID = "BGM_LVL01_Ruined"`, `clip = Ambiment.mp3`, `isLooping = true`, `volume = 0.7f`).
2. Tải 5 clip SFX ngắn miễn phí bản quyền (CC0 từ **Pixabay Sound Effects** / **OpenGameArt** / **Kenney Audio**) thả vào `Assets/Project/Audio/`:
   - `SFX_CrystalPing` (tiếng pha lê vang khi đạn nảy gương / xoay gương)
   - `SFX_PedestalTurn` (tiếng đá cọ xát khi vặn cần `RemotePedestal`)
   - `SFX_BloomFlare` (tiếng bừng sáng kỳ ảo của `RadiantBloom`)
   - `SFX_GateOpen` (tiếng cửa đá nặng trượt mở `SealGate`)
   - `SFX_CageBreak` (tiếng đá vỡ vụn khi phá `ShadowCage`)
3. Tạo 5 file `SoundData` tương ứng trong `Assets/Project/ScriptableObjects/Audio/` (`Create → CradleOfLight → Audio → SoundData`, bỏ tích `Is Looping`).
4. **Gắn hook phát SFX nhanh vào 4 script** (chỉ thêm `[SerializeField] private SoundData ...;` và gọi `AudioManager.Instance?.PlaySFX(..., transform.position);`):
   - `ReflectionMirror.cs`: gọi trong `OnProjectileHit()` và `RotateStep()`.
   - `RemotePedestal.cs`: gọi trong `Interact()`.
   - `RadiantBloom.cs`: gọi đầu `RadiantFlareRoutine()`.
   - `SealGate.cs`: gọi trong `OpenGate(instant: false)`.
   - `ShadowCage.cs`: gọi trong `BreakCage()`.
5. Commit chốt dọn Khung 2:
   ```powershell
   git add Assets/Project/Prefabs Assets/Project/Audio Assets/Project/ScriptableObjects/Audio Assets/Project/Scripts
   git commit -m "chore: assign project layers to Phase 1-2 prefabs and add LVL-01 basic SFX"
   git push origin ruby
   ```

---

# PHẦN 3: HƯỚNG DẪN CHI TIẾT KHUNG 3 (08/12 – 12/12/2026) — GREY-BOX `LVL01` & CHỐT MỐC 1

> **Mục tiêu Khung 3:** Thuận dựng trọn vẹn **Grey-box + Logic 5 phòng `LVL01_AwakeningHollow.unity`** (`M10.01`), bàn giao quyền giữ Scene cho Huy làm Art Pass + Lighting (`09–10/12`), rồi cả hai Playtest & merge bản ổn định **`milestone-1-report`** lên `main` vào tối `12/12` (sẵn sàng Báo cáo tiến độ `14/12`).

## 3.1 Thông số Hình học & Vật lý chuẩn (Bắt buộc tuân thủ khi dựng Grey-box)
Dựa theo `GDD 6.3` và `PlayerMovement.cs` Huy vừa commit:
- **1 Tile = 1 World Unit.**
- **Kích thước Player:** `0.8 × 0.8 units` (`CircleCollider2D`, đường kính `0.8u`).
- **Tốc độ chạy ngang:** `4.5 units/s` (`Ground Dash`: `13.0 u/s × 0.2s ≈ 2.6 units`).
- **Nhảy cơ bản (`jumpForce = 12`, `gravity = 25`):**
  - Độ cao tối đa: $h_{\max} = \frac{12^2}{2 \times 25} = 2.88\text{ units}$ → **Bậc thềm nhảy lên tối đa `2.0–2.4 units`**.
  - Thời gian trên không: $t_{\text{air}} = \frac{2 \times 12}{25} = 0.96\text{ s}$ → Tầm nhảy ngang tối đa $\approx 4.32\text{ units}$ → **Hố nhảy cơ bản rộng `2.8–3.2 units`** (vừa tay cho người mới, không quá khó).
- **Chiều rộng/cao tối thiểu của mọi hành lang/cửa đi:** **`>= 2.0 units`** (khuyên dùng `2.5–3.0 units` để chống snagging).

## 3.2 Tạo Scene & Cấu trúc Hierarchy chuẩn cho `LVL01_AwakeningHollow.unity`
1. Tạo Scene mới: `File → New Scene → Basic 2D (URP)` → Lưu tại **`Assets/Project/Scenes/LVL01_AwakeningHollow.unity`**.
2. Dựng Hierarchy sạch, chia rõ khối để Huy làm Art Pass dễ dàng mà không chạm vào Logic:
   ```text
   LVL01_AwakeningHollow
   ├── --- CORE & UI ---
   │   ├── Main Camera
   │   ├── GlobalLight_Base          [Global Light 2D, Intensity = 0.45 cho Phòng 1-3]
   │   ├── GameManager               [Prefab]
   │   ├── HUDCanvas                 [Prefab]
   │   ├── DialogueCanvas            [Prefab]
   │   ├── PauseMenuCanvas           [Prefab]
   │   └── EventSystem
   ├── --- PLAYER SPAWN ---
   │   ├── PlayerSpawnPoint          [Empty tại (0, 1, 0)]
   │   └── TempPlayer                [Tạm dùng PlayerController + PlayerMovement của Huy để test nhảy/rơi sàn]
   ├── --- GREYBOX GEOMETRY ---      (Layer: Ground = 6 | Sàn mềm: OneWayPlatform = 8 + PlatformEffector2D)
   │   ├── Room1_Geometry
   │   ├── Room2_Geometry
   │   ├── Room3_Geometry
   │   ├── Room4_Geometry
   │   └── Room5_Geometry
   └── --- ROOMS & PUZZLES ---
       ├── Room_01_Movement          [RoomController]
       ├── Room_02_JumpDrop          [RoomController]
       ├── Room_03_WindDash          [RoomController]
       ├── Room_04_MirrorBloom       [RoomController]
       └── Room_05_DarkCoreBoss      [RoomController]
   ```

## 3.3 Bản thiết kế chi tiết 5 Phòng Tutorial (Chiều từ trái sang phải, `X = 0 → X = 125`)

### Phòng 1 (`X: 0 → 20`) — Di chuyển ngang (`A / D`) & Bệ Đá Ánh Sáng
- **Hình học:** Hang phẳng dài `20u`, trần cao `8u`, tường chắn bên trái (`X = 0`).
- **Đối tượng lắp đặt:**
  - `PlayerSpawnPoint` tại `(2, 1)`.
  - `LightPressurePad.prefab` tại `(10, 0.2)` — nối `Target Behaviours` tới `SealGate_Room1`.
  - `SealGate.prefab` (`Gate ID = "GATE_LVL01_R1"`) đặt tại `(18, 0)` chặn lối sang Phòng 2.
  - `RoomController` (`roomID = "LVL01_Room1"`): nối sự kiện hoàn thành hoặc gọi `ClearRoom()` khi mở cửa.
- **Mục tiêu test:** Dùng `A/D` di chuyển chạm `LightPressurePad` → `SealGate_Room1` trượt lên mở vĩnh viễn → đi qua kích hoạt Autosave.

### Phòng 2 (`X: 20 → 46`) — Nhảy vượt hố (`Space`) & Rơi sàn một chiều (`S + Space`)
- **Hình học:**
  - Sàn trái `(20 → 28)`, **Hố sâu rộng `3.0 units` (`28 → 31`)**, sàn giữa `(31 → 37)`.
  - Phía dưới hố đặt **`DarkAbyss.prefab`** tại `(29.5, -2.5)` (rộng `5u`, Layer `Hazard`).
  - Cuối phòng `(37 → 44)`: tạo sàn trên ở `Y = 2.5` (nhảy lên được vì `< 2.88u`) làm bằng **`OneWayPlatform`** (**Layer `OneWayPlatform` (8)** + `BoxCollider2D` tích **`Used By Effector = true`** + component **`PlatformEffector2D`** tích **`Use One Way = true`**) che lên một hốc dưới sàn ở `Y = 0` dẫn sang Phòng 3 (bắt buộc bấm `S + Space` để rơi lọt tầng!).
- **Đối tượng lắp đặt:**
  - `CheckpointAltar.prefab` (`CP_LVL01_R2`) đặt tại `(22, 0.5)` ngay trước hố.
  - `RoomController` (`roomID = "LVL01_Room2"`).
- **Mục tiêu test:** Test nhảy qua hố `3.0u` bằng `PlayerMovement` của Huy; test rơi xuống `DarkAbyss` in log tái tạo an toàn; test bấm `S + Space` xuyên `OneWayPlatform` xuống tầng dưới mượt mà!

### Phòng 3 (`X: 46 → 74`) — Lướt mặt đất (`Ctrl` Ground Dash) vượt gió chu kỳ `3s / 2s`
- **Hình học (chuẩn GDD 5.2):**
  - Đường hầm dài `28u`, trần cao `5u`.
  - Tạo **3 hốc đá trú ẩn lõm xuống sàn (hoặc vách chắn gió thấp)** đặt cách nhau đúng **`2.5 units`** (bước lướt `Ground Dash ≈ 2.6u`, đi bộ ngược gió `4.5 × 0.5 = 2.25 u/s` không đủ kịp 2s lặng nếu không Dash!).
- **Đối tượng lắp đặt:**
  - `CheckpointAltar.prefab` (`CP_LVL01_R3`) ở đầu phòng `(48, 0.5)`.
  - **`WindZone.prefab`** kéo phủ dọc hành lang `(50 → 70)`: `Zone Type = Gust_Horizontal`, `Wind Vector = (-1, 0)`, `Is Periodic = true`, `Blow Time = 3.0`, `Pause Time = 2.0`. *(Tạo vùng an toàn bằng cách không phủ Collider gió xuống đáy các hốc trú ẩn).*
  - `SealGate.prefab` (`GATE_LVL01_R3`) hoặc lối thông sang Phòng 4 tại `(73, 0)`.
  - `RoomController` (`roomID = "LVL01_Room3"`).

### Phòng 4 (`X: 74 → 102`) — Hoa Soi Sáng, Bệ Xoay Gương, `ShadowSpitter` & Giải cứu `EventNPC`
- **Hình học (chuẩn GDD 5.2):**
  - Căn phòng rộng (`28u × 12u`) và **tối** (đặt 1 đèn hoặc điều chỉnh `RoomAmbientLight` riêng cho Phòng 4 ở `Intensity = 0.2`).
  - Bên phải ở trên cao `(95, 6)` có 1 bục đá cao có vách che phía trước (Player đứng dưới sàn không bắn thẳng được).
  - Trên trần/vách cao phía bên trái `(84, 6)` (cùng cao độ `Y = 6` với bục quái!) đặt gương xoay.
- **Bố trí góc quang học chuẩn xác (để bắn phát ăn ngay!):**
  ```text
         [ReflectionMirror (84, 6)] -------- (tia nảy 90° sang phải) --------> [ShadowSpitter (95, 6)]
                     ^                                                                  & [EnergyPylon (98, 6)]
                     | (Player đứng dưới (84, 1) bắn thẳng lên)
                     |
  [RadiantBloom (80, 2)]   [RemotePedestal (83, 0.5)]   [ShadowCage + EventNPC (90, 0.5)]   [SealGate (101, 0)]
  ```
  - **Căn góc `ReflectionMirror`:** Đặt `Type = Steerable_Pedestal`, góc khởi đầu **`Current Angle = 0°`** (hướng pháp tuyến lên trên, chưa bắn trúng). Khi người chơi bấm `[F]` tại `RemotePedestal` xoay **3 lần** hoặc đặt góc khởi đầu **`90°`** để chỉ cần bấm `[F]` **1 lần** xoay `+45°` thành **`135°`** (vector pháp tuyến hướng xuống-phải `(+0.707, -0.707)` → tia bắn từ dưới lên `(0, +1)` sẽ phản xạ vuông góc `90°` sang phải `(+1, 0)` trúng thẳng `ShadowSpitter` và `EnergyPylon` ở `(95..98, 6)`!). *(Kiểm tra mũi tên Gizmo màu xanh ngọc trên Scene View để xác nhận hướng pháp tuyến!)*
- **Đối tượng lắp đặt:**
  - `CheckpointAltar.prefab` (`CP_LVL01_R4`) tại `(76, 0.5)` — `Hint Text = "Thắp sáng đóa hoa lam, vặn bệ đá xoay mặt gương rồi gửi ánh sáng lên cao."`
  - `RadiantBloom.prefab` tại `(80, 2.0)` — nối `Ambient Room Light` vào đèn Phòng 4.
  - `RemotePedestal.prefab` tại `(83, 0.5)` — nối `Linked Mirror` tới `ReflectionMirror` ở `(84, 6)`.
  - `ShadowSpitter.prefab` tại `(95, 6.0)`.
  - `EnergyPylon.prefab` tại `(98, 6.0)` — nối `Target Behaviours` tới `SealGate_Room4` ở `(101, 0)` (hoặc nối sau khi `ShadowSpitter` bị diệt).
  - `ShadowCage.prefab` + `EventNPC.prefab` (`NPC_Tut_Room4`) đặt tại `(90, 0.5)` — kéo `EventNPC` vào `ShadowCage.Jailed NPC`.
  - `RoomController` (`roomID = "LVL01_Room4"`): kéo `EnergyPylon`, `CheckpointAltar` (`CP_LVL01_R4`), `EventNPC` (`NPC_Tut_Room4`) vào Inspector!

### Phòng 5 (`X: 102 → 126`) — Đấu trường `TutorialDarkCore` (Climax Tutorial)
- **Hình học:** Đấu trường bằng phẳng rộng `24u`, cao `12u`.
- **Đối tượng lắp đặt:**
  - `CheckpointAltar.prefab` (`CP_LVL01_R5`) tại `(104, 0.5)`.
  - 2 bệ gai **`DarkSpikes.prefab`** đặt cách đều 2 bên sân `(110, 0.2)` và `(118, 0.2)`.
  - 1 Empty placeholder tên **`[SLOT_HUY]_TutorialDarkCore`** tại `(114, 4.5)` để Huy chỉ việc kéo Prefab `TutorialDarkCore` của Huy vào và nối `On Defeat Target Behaviours` tới `SealGate_AncientExit`!
  - `SealGate.prefab` (`Gate ID = "GATE_LVL01_ANCIENT_EXIT"`) tại `(124, 0)` — Cánh Cổng Cổ Đại mở sang `AREA02_TheCradle_Hub`.
  - `RoomController` (`roomID = "LVL01_Room5"`).

## 3.4 Quy trình Bàn giao Scene & Chốt Mốc 1 (Phase 3A → 3B)
1. **Tối 08/12 (hoặc ngay khi xong Grey-box):** Thuận kiểm thử đi xuyên suốt 5 phòng bằng `PlayerMovement` + `[ContextMenu]`, đảm bảo không kẹt tường, hố nhảy vừa tầm, `RoomController` nhận đúng 5 phòng. Commit `LVL01_AwakeningHollow.unity` lên `dev` và **nhắn Huy nhận quyền giữ Scene `LVL01`** để Huy làm Art Pass + gắn `TutorialDarkCore` + `Player.prefab`.
2. **Ngày 09–10/12 (làm song song — Thuận KHÔNG mở/lưu `LVL01`):** Thuận chuyển sang `Thuan.unity` làm trước **Khung 4** bên dưới!
3. **Ngày 11–12/12 (Phase 3B — Playtest chung Mốc 1):** Cả hai pull `dev`, test trọn vẹn 5 phòng LVL-01 đạt chuẩn nghiệm thu Mốc 1 (`5–7 phút`, `QA-PHY-01`, `QA-ENV-01`, `QA-QST-01`, Save/Load Checkpoint, 0 crash/soft-lock) → build thử nghiệm và merge nhánh **`milestone-1-report`** vào `main`.

---

# PHẦN 4: HƯỚNG DẪN CHI TIẾT & KIẾN TRÚC TRIỂN KHAI KHUNG 4 (13/12 – 17/12/2026)

> **Mục tiêu Khung 4 (phần việc của Thuận):** Hoàn thiện **4 cụm tính năng lớn** (12 script C# + 12 ScriptableObject assets + Prefabs) và **Grey-box màn `LVL02_WhisperingCaverns.unity`**. Có thể bắt đầu làm trước ngay trong ngày 09–10/12 lúc Huy đang làm Art Pass `LVL-01`!

## Bản đồ tổng thể 12 file C# mới của Khung 4 (đúng đường dẫn `schema_design.md`)
```text
Assets/Project/Scripts/
├── Core/
│   └── CannonNetworkManager.cs                [Cụm 4.1 - M02.05]
├── Environment/Interactables/
│   ├── CannonStationSO.cs                     [Cụm 4.1 - M05.06]
│   ├── TravelCannon.cs                        [Cụm 4.1 - M05.06]
│   └── LoreStele.cs                           [Cụm 4.4 - M05.05]
├── Enemies/AI/
│   ├── ShadowCrawler.cs                       [Cụm 4.3 - M06.03]
│   ├── ShadowSlime.cs                         [Cụm 4.3 - M06.03]
│   └── ShadowWeaver.cs                        [Cụm 4.3 - M06.03]
├── NPC/
│   ├── BoranNPC.cs                            [Cụm 4.2 - M07.02]
│   └── SacredTreeNPC.cs                       [Cụm 4.2 - M07.02]
├── Upgrades/
│   ├── UpgradeItemSO.cs                       [Cụm 4.2 - M07.03]
│   ├── UpgradeManager.cs                      [Cụm 4.2 - M07.03]
│   ├── MemoryFragmentSO.cs                    [Cụm 4.4 - M07.04]
│   └── CodexManager.cs                        [Cụm 4.4 - M07.04]
└── UI/
    ├── CannonSelectUI.cs                      [Cụm 4.1 - M08.03]
    └── ForgeShopUI.cs                         [Cụm 4.2 - M08.03]
```
*(Tổng cộng 15 file C# gọn nhẹ, tách rõ từng trách nhiệm và độc lập hoàn toàn với các file của Huy!)*

---

## Cụm 4.1 — Hệ thống Đại Bác Dịch Chuyển (`M02.05`, `M05.06`, `M08.03` — Test Case `QA-CAN-01`)

### Luồng nghiệp vụ bắt buộc (đúng `schema_design.md` & `QA-CAN-01`):
1. Có 2 `CannonStationSO` asset trong `Assets/Project/ScriptableObjects/Cannons/`:
   - `Cannon_Hub_Base.asset`: `cannonID = "CANNON_Hub_Base"`, `displayName = "Cổ Thụ Ánh Sáng (Base)"`, `sceneName = "AREA02_TheCradle_Hub"`, `isHubBaseCannon = true`.
   - `Cannon_LVL03_BossPrep.asset`: `cannonID = "CANNON_LVL03_BossPrep"`, `displayName = "Đỉnh Gió Gầm - Tiền Phòng Boss"`, `sceneName = "LVL03_EyeOfTheTempest"`, `isHubBaseCannon = false`.
2. **Luật Base:** Ban đầu cả 2 đều `CannonState.Locked`. Khi bấm `[F]` vào khẩu Base lúc `Locked` → gọi `DialogueUI.Instance.ShowNotification("Tạm chưa mở khóa")`.
3. Khi người chơi giải đố ở `LVL-03` kích hoạt `TravelCannon.Activate()` (`IActivatable`) → gọi `CannonNetworkManager.UnlockCannon("CANNON_LVL03_BossPrep")` → **tự động mở khóa luôn khẩu có `isHubBaseCannon == true`** vào `WorldState.RegisterCannonUnlocked(...)` + `SaveManager.TriggerAutosave()`.
4. Khi khẩu đang ở `Unlocked_Active`: `InteractionPrompt = "[F] Use Cannon"`. Bấm `[F]` → mở **`CannonSelectUI`** hiển thị danh sách các khẩu khác đã mở (từ `GetAvailableDestinations(excludeID)`) + nút **`Exit`**.
5. Khi chọn 1 điểm đến → `CannonNetworkManager.StartCannonTravel(origin, dest)`:
   - Chuyển `GameManager` sang `GameState.Cutscene` (tự ẩn HUD + gọi `PlayerController.SetControlEnabled(false)`).
   - Lưu `pendingArrivalCannonID = dest.cannonID`.
   - Chạy `origin.PlayLaunchSequence(dest)`: xoay `barrelPivot` lên `launchAngle = 75°` → hút Player vào `muzzlePoint` → rung tụ lực `chargeDuration = 1.0s` → phóng Player vút khỏi khung hình (`launchFlySpeed = 35 u/s`).
   - Nếu khác Scene → `GameManager.Instance.LoadScene(dest.sceneName, onLoaded)` → sau khi load xong tìm `TravelCannon` có `stationData.cannonID == pendingArrivalCannonID` và gọi `PlayLandingSequence(player)` (đặt Player trên trời phía trên `landingPoint` + bay đáp xuống → mở lại `SetControlEnabled(true)` và `GameState.Gameplay`). Nếu cùng Scene (lúc test trong `Thuan.unity`) → dịch chuyển thẳng sang khẩu đích và chạy `PlayLandingSequence(player)`!

### Thứ tự thực hiện Cụm 4.1:
1. Code **`CannonStationSO.cs`** (`ScriptableObject`, `[CreateAssetMenu(menuName = "CradleOfLight/Cannons/CannonStationSO")]`).
2. Code **`CannonNetworkManager.cs`** (Singleton, gắn làm con của `GameManager.prefab` giống `AudioManager`).
3. Code **`TravelCannon.cs`** (implement `IInteractable`, `IActivatable`, gắn Layer `Interactable`, có `[ContextMenu]` để test mở khóa và bắn ngay trên `Thuan.unity`).
4. Code **`CannonSelectUI.cs`** + dựng **`Prefabs/UI/CannonSelectCanvas.prefab`** (`Panel`, `OptionContainer` có `VerticalLayoutGroup`, `DestinationButtonPrefab`, `ExitButton`).
5. Tạo 2 asset `Cannon_Hub_Base` và `Cannon_LVL03_BossPrep`, kéo vào `CannonNetworkManager.allStations`.
6. **Test `QA-CAN-01` trên `Thuan.unity`:** Đặt 2 khẩu Đại Bác trong `Thuan.unity` (1 gắn `Cannon_Hub_Base`, 1 gắn `Cannon_LVL03_BossPrep` tạm để `sceneName = "Thuan"` để test bay trong cùng scene):
   - Bấm `Interact` trên khẩu Base → hiện `"Tạm chưa mở khóa"`.
   - Bấm `Test: Activate (Unlock)` trên khẩu LVL03 → cả 2 khẩu đổi sang `Unlocked_Active`.
   - Bấm `Interact` trên khẩu Base → mở `CannonSelectUI` thấy đúng 1 điểm đến là LVL03 + nút `Exit` → bấm chọn → thấy Player bị hút vào nòng, tụ lực, bay lên trời rồi đáp xuống `landingPoint` của khẩu kia!

---

## Cụm 4.2 — Boran, Cổ Thụ, Kinh tế Lò rèn & 8 Gói Nâng cấp (`M07.02`, `M07.03`, `M08.03`)

### Bảng 8 asset `UpgradeItemSO` BẮT BUỘC tạo trong `Assets/Project/ScriptableObjects/Upgrades/` (đúng 100% GDD 4.8):

| # | Tên file Asset | `upgradeID` | `upgradeName` | `costInShards` | `UpgradeType` | `valueModifier` | Yêu cầu trước (`prerequisiteID`) |
| :-: | :--- | :--- | :--- | :---: | :--- | :---: | :--- |
| 1 | `Upgrade_ManaTank_I` | `UPG_ManaTank_1` | Bình Mana Cấp I | `45` | `MaxManaTank` | `125` | *(trống)* |
| 2 | `Upgrade_ManaTank_II` | `UPG_ManaTank_2` | Bình Mana Cấp II | `120` | `MaxManaTank` | `150` | `UPG_ManaTank_1` |
| 3 | `Upgrade_ManaTank_III` | `UPG_ManaTank_3` | Bình Mana Cấp III | `200` | `MaxManaTank` | `200` | `UPG_ManaTank_2` |
| 4 | `Upgrade_FastRecovery` | `UPG_FastRecovery` | Gia tốc Hồi tự nhiên | `70` | `FastRecovery` | `3.0` | *(trống)* |
| 5 | `Upgrade_QuickCharge` | `UPG_QuickCharge` | Tối ưu Thời gian Chờ | `85` | `QuickChargeDelay` | `2.0` | *(trống)* |
| 6 | `Upgrade_LightAura` | `UPG_LightAura` | Quầng sáng Rực rỡ | `25` | `LightAuraRadius` | `1.5` | *(trống)* |
| 7 | `Upgrade_EmpoweredLight` | `UPG_EmpoweredLight` | Uy Lực Xuyên Thấu | `160` | `EmpoweredPierce` | `2.0` | *(trống)* |
| 8 | `Upgrade_RadiantBurst` | `UPG_RadiantBurst` | Dư Âm Bùng Nổ | `135` | `RadiantBurstAOE` | `1.5` | *(trống)* |

### Chi tiết từng script Cụm 4.2:
1. **`UpgradeItemSO.cs`:** Chứa `upgradeID`, `upgradeName`, `description`, `icon`, `costInShards`, `UpgradeType type`, `float valueModifier`, `string prerequisiteUpgradeID`.
2. **`UpgradeManager.cs`** (Singleton, gắn làm con `GameManager.prefab`):
   - `List<UpgradeItemSO> catalog` (kéo đủ 8 asset vào).
   - `HashSet<string> purchasedIDs` (đồng bộ hai chiều với `SaveManager.CurrentData.purchasedUpgradeIDs`).
   - `CanPurchase(UpgradeItemSO item)` kiểm tra: chưa mua, đã mua `prerequisiteUpgradeID` (nếu có), và `SaveManager.CurrentData.lightShardsCount >= item.costInShards`.
   - `TryPurchaseUpgrade(UpgradeItemSO item)`: trừ LS, lưu `purchasedIDs` + `GameSaveData`, bắn event `public static event Action<UpgradeItemSO> OnUpgradeApplied;` (để `PlayerStats`/`PlayerCombat`/`PlayerLightAura` của Huy áp chỉ số ngay), cập nhật `HUDController.UpdateShards`, gọi `SaveManager.TriggerAutosave()`.
3. **`ForgeShopUI.cs`** + Prefab **`Prefabs/UI/ForgeShopCanvas.prefab`**:
   - `OpenShop(UpgradeManager mgr, bool isBoranRescued)`:
     - Nếu `isBoranRescued == false`: ẩn danh sách mua hoặc khóa toàn bộ nút, hiện **`lockedTooltip`**: *"Lò rèn hiện đang nguội lạnh. Hãy tìm và giải cứu Thợ đá Boran tại Hẻm Núi Thì Thầm (LVL-02)!"*.
     - Nếu `isBoranRescued == true`: sinh 8 hàng từ `catalog`, làm mờ nút & tô đỏ giá nếu thiếu LS, hiện nhãn `"Đã sở hữu"` nếu đã mua.
4. **`BoranNPC.cs`** (kế thừa `NPCBase`):
   - `npcID = "NPC_Boran"`, **`isCoreFunctionalNPC = true`** *(bất tử, không bao giờ chuyển `Missed` — thỏa `QA-QST-01`)*.
   - `override OnRescued()`: gọi `base.OnRescued()`, thông báo Boran đã trở về Trạm Nghỉ Đầu Gió (`AREA-03`), nếu đang ở cảnh LVL-02 thì ẩn bản thể tại lồng sau VFX bay đi.
   - Tại `AREA-03` (trạng thái `Rescued` hoặc đặt Object Lò rèn `ForgeAnvil` gọi sang `BoranNPC`): `Interact()` mở `ForgeShopUI.Instance.OpenShop(UpgradeManager.Instance, IsRescued)`.
5. **`SacredTreeNPC.cs`** (kế thừa `NPCBase`, đặt tại `AREA02_TheCradle_Hub`):
   - `npcID = "NPC_SacredTree"`, `isCoreFunctionalNPC = true`, `state = NPCState.Rescued`.
   - `EvaluateProsperity()`: đếm `purifiedAreas.Count` và `rescuedNPCIDs.Count` để trả về kết cục (*Desolate / Restored / Radiant Dawn*) và hiển thị lời thoại tương ứng qua `DialogueUI`.

---

## Cụm 4.3 — 3 Loại Quái Bóng Tối Mới (`M06.03` — kế thừa `EnemyBase`)
Đều sử dụng `Rigidbody2D.linearVelocity`, `Time.deltaTime` (để tự chậm 90% trong Bullet Time), ngưng hành động khi `isStunned == true`, và gắn Layer `Enemy (9)`:

1. **`ShadowCrawler.cs`** (`Prefabs/Enemies/ShadowCrawler.prefab`):
   - `maxHealth = 2`, `hasShadowShield = true` (đạn 1 phá khiên + Stun `1.5s`, đạn 2 chết; *Empowered Light* 1 phát chết).
   - `patrolSpeed = 2.0f`, `chargeSpeed = 5.5f`, `detectRange = 4.0f`, `groundCheckPoint`, `wallCheckPoint`.
   - `PatrolUpdate()`: đi qua lại trên bục đất, tự quay đầu khi gặp mép vực (`Raycast` xuống không thấy `Ground`) hoặc gặp tường.
   - `ChargePlayer()`: bắn `Raycast2D` ngang `4.0u` thấy Player không bị che bởi `Ground` → lao húc (chạm Player gọi event gây 1 HP tương tự `DarkSpikes`).
2. **`ShadowSlime.cs`** (`Prefabs/Enemies/ShadowSlime.prefab`):
   - `maxHealth = 2`, `hasShadowShield = true`.
   - `moveSpeed = 1.2f`, `attackRange = 6.0f`, `shootInterval = 3.0f`, `telegraphDuration = 0.5f`, `projectileSpeed = 6.0f`.
   - Khi Player trong `6.0u`: dừng di chuyển → `TelegraphSquash()` (nén thân `localScale` về `(1.25f, 0.7f, 1f)` trong `0.5s` báo hiệu rõ ngay cả khi Mute Audio — `QA-UX-02`!) → `ShootThorn()` phóng `EnemyProjectile` tốc độ `6.0 u/s` về phía Player (bị ngắt ngay nếu trúng đạn gây `isStunned`).
3. **`ShadowWeaver.cs`** (`Prefabs/Enemies/ShadowWeaver.prefab`):
   - `maxHealth = 1`, **`hasShadowShield = false`** (1 đạn tiêu diệt ngay).
   - `dropSpeed = 15.0f`, `hoverShootInterval = 2.5f`, `ceilingSensor` (`BoxCollider2D` trigger dài dọc xuống dưới theo trục Y).
   - `DetectPlayerBelow()`: ngủ trên trần (`Gravity Scale = 0`). Khi Player đi vào `ceilingSensor` → `DropAttack()` lao thẳng xuống ngang cao độ Y của Player với tốc độ `15.0 u/s` (có vẽ dây tơ bằng `LineRenderer` nối lên điểm neo trần).
   - Nếu Player lùi ra xa → `HoverAndShootWeb()` lơ lửng bắn đạn tơ bóng tối về phía Player.

---

## Cụm 4.4 — Bia Ký Ức, Thư viện Codex & Khí động học `WindZone` (`M05.04`, `M05.05`, `M07.04`)
1. **`MemoryFragmentSO.cs`** (`ScriptableObject`): `int fragmentID`, `string title`, `[TextArea] string loreContent`.
   - Tạo sẵn 2 asset trong `Assets/Project/ScriptableObjects/Lore/`:
     - `Fragment_01.asset` (`fragmentID = 1` — đặt ở nhánh giải cứu Boran `LVL-02`).
     - `Fragment_02.asset` (`fragmentID = 2` — đặt ở nhánh phụ `LVL-03`).
2. **`CodexManager.cs`** (Singleton, gắn làm con `GameManager.prefab`):
   - `List<MemoryFragmentSO> allFragments`, `HashSet<int> unlockedIDs` (đồng bộ với `SaveManager.CurrentData.collectedMemoryFragmentIDs`).
   - `UnlockFragment(int id)`: mở khóa, gọi `SaveManager.TriggerAutosave()`, hiện thông báo qua `DialogueUI.Instance.ShowNotification("Đã mở khóa Mảnh Ký Ức #" + id)`.
   - `GetUnlockedList()`: trả danh sách mảnh đã mở cho `MainMenuUI` ở Khung 5.
3. **`LoreStele.cs`** (`Prefabs/Hazards/LoreStele.prefab` — implement `IInteractable`, Layer `Interactable`):
   - `int fragmentID = 1`, `InteractionPrompt = "[F] Đọc Bia Ký Ức"`, `HoldDuration = 0f`.
   - `Interact()`: tra `MemoryFragmentSO` từ `CodexManager`, mở `DialogueUI.ShowDialogue(frag.title, frag.loreContent)`, gọi `CodexManager.UnlockFragment(fragmentID)` và làm mờ ánh sáng bia đá sau khi đọc.
4. **Kiểm tra nâng cấp `WindZone.cs` cho LVL-02:**
   - Code `WindZone.cs` hiện đã có sẵn `GetHorizontalSpeedMultiplier(moveDirX, hasZephyrResistance)` (`+30% / -50%`) và `OnProjectileWindDeflect`. Ở Khung 4 chỉ cần nối sự kiện với `PlayerMovement` (của Huy) + `LightProjectile` (của Huy) khi Huy merge Phase 1B, và cấu hình thông số gió nhẹ LVL-02 (`windForce = 1.5–2.0f`) cho đạn uốn cong hình parabol vừa phải.

---

## Cụm 4.5 — Dựng Grey-box `LVL02_WhisperingCaverns.unity` (`M10.03`)
- **Scene:** `Assets/Project/Scenes/LVL02_WhisperingCaverns.unity` (Thuận giữ quyền Scene, bàn giao Huy Art Pass tối `17/12`).
- **Bố cục 4 khu vực tinh gọn (vừa đạt 10–12 phút gameplay, vừa an toàn tiến độ):**
  1. **Khu 1 — Nhập môn Gió ngang:** `CheckpointAltar`, hành lang gió thổi ngang liên tục (`WindZone`: `isPeriodic = false`, `windForce = 1.8`), 1 câu đố `RemotePedestal` + `ReflectionMirror` + `EnergyPylon` mở `SealGate_LVL02_1` (buộc ngắm bù gió).
  2. **Khu 2 — Hẻm đá & Kỹ năng Launch:** Các khoảng vực rộng `5–6 units` (vượt tầm nhảy thường `4.3u`, buộc dùng **`Launch` chuột phải** vừa mở tại `AREA-03`), rải `DarkSpikes`, `ShadowCrawler` tuần tra và `ShadowSlime` bắn gai từ xa.
  3. **Khu 3 — Nhánh phụ Giải cứu Boran (`SQ-01` — rẽ lên cao từ Khu 2):**
     - `CheckpointAltar` đầu nhánh.
     - Lồng giam **`ShadowCage`** chứa **`BoranNPC`** (`NPC_Boran`) treo bên kia vực gió thổi ngang + `ReflectionMirror` xoay + `RemotePedestal` để bắn dội đạn bù gió phá lồng (hoặc Launch tới giữ `[F]` 2s).
     - Cuối nhánh đặt **`LoreStele`** (`fragmentID = 1`, Mảnh Ký Ức #01).
     - `SealGate` mở 2 chiều để quay lại tuyến chính bất cứ lúc nào (`QA-QST-01`: nếu bỏ qua sang LVL-03 quay lại vẫn cứu được!).
  4. **Khu 4 — Cổng tiến vào Tâm Bão (`LVL-03`):** Câu đố `RadiantBloom` + `ReflectionMirror` + `EnergyPylon` mở `SealGate_LVL02_Exit` dẫn sang `LVL03_EyeOfTheTempest.unity`.

---

# PHẦN 5: PROMPT MẪU ĐỂ BẮT ĐẦU CUỘC TRÒ CHUYỆN MỚI (TIẾT KIỆM CONTEXT)

Khi mở chat mới cho gọn context, bạn chỉ cần copy-paste 1 đoạn ngắn sau:

> Hãy đọc `@[Assets/GDD/planing_phase_34.md]` để nắm toàn bộ hiện trạng dự án *The Cradle of Light* (nhánh `ruby` của Thuận) tính đến ngày 04/12/2026. Hôm nay tôi muốn bắt đầu thực hiện **[ghi bước bạn muốn làm, ví dụ: "Phần 2 (dọn nốt Khung 2) và Phần 3 (dựng Grey-box LVL01)" / hoặc "Cụm 4.1 Hệ thống Đại Bác Dịch Chuyển"]**. Hãy hướng dẫn chi tiết và cung cấp code chuẩn Unity 6.6 khớp hoàn toàn với kiến trúc hiện có!
