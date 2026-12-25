# KẾ HOẠCH TRIỂN KHAI HOÀN THIỆN & HƯỚNG DẪN CHI TIẾT CHO THUẬN (FINAL SPRINT)
## DỰ ÁN: *THE CRADLE OF LIGHT* — VERTICAL SLICE (VÙNG GIÓ)

> **Người phụ trách:** Nguyễn Hiếu Thuận (`23127125` — nhánh `ruby`)  
> **Ngày lập kế hoạch:** `17/12/2026` | **Cập nhật tiến độ cuối ngày:** `18/12/2026 15:40` *(Hoàn thành 100% GĐ 1 — đủ 4 phòng `LVL02`, đồng bộ Hub Portal & vá `WindZone`/`ShadowCage`/`SealGate`/`DarkSpikes`)*  
> **Mốc chốt cuối:** **Vấn đáp chính thức `25/12/2026`** *(còn 7 ngày làm việc)*  
> **Phạm vi tài liệu:** Toàn bộ phần việc còn lại của Thuận (từ `17/12` → `25/12`), bao gồm **mã nguồn C# chuẩn Unity 6.6 copy-paste chạy ngay**, đường dẫn tạo file, cấu trúc Prefab, thông số Inspector, bố cục Grey-box Scene, Audio, dọn cờ Demo và quy trình nghiệm thu QA + Build `.exe`.  
> **Lưu ý về phân công & phạm vi:**
> - **Main Menu (`MainMenuUI.cs` + `MainMenu.unity`)** theo `planing.md` (`M08.04`, `M10.05`) và `phan_cong_cong_viec.md` là **do Thuận phụ trách** → đã tích hợp đầy đủ ở **Giai đoạn 3**.
> - **Bản đồ tổng (`MapUI.cs`)** được đặt ở **Phụ lục cuối tài liệu** để làm sau cùng khi đã xong toàn bộ tuyến chính.

---

# MỤC LỤC
1. [TỔNG QUAN LỘ TRÌNH 8 NGÀY (17/12 – 25/12/2026)](#1-tổng-quan-lộ-trình-8-ngày-1712--25122026)
2. [GIAI ĐOẠN 0 — VÁ LỖI NGẦM `WindZone` & TẠO PREFAB CỘT GIÓ NÂNG (30 PHÚT)](#2-giai-đoạn-0--vá-lỗi-ngầm-windzone--tạo-prefab-cột-gió-nâng-30-phút)
3. [GIAI ĐOẠN 1 — 3 QUÁI MỚI, CỤM LORE/CODEX & GREY-BOX `LVL-02` (17/12 – 18/12)](#3-giai-đoạn-1--3-quái-mới-cụm-lorecodex--grey-box-lvl-02-1712--1812)
4. [GIAI ĐOẠN 2 — GREY-BOX `LVL-03`, NÂNG CẤP `SaveManager` 3 SLOTS & BUILD SETTINGS (19/12 – 20/12)](#4-giai-đoạn-2--grey-box-lvl-03-nâng-cấp-savemanager-3-slots--build-settings-1912--2012)
5. [GIAI ĐOẠN 3 — `MainMenuUI`, SCENE `MainMenu.unity` & HOÀN THIỆN AUDIO (21/12 – 22/12)](#5-giai-đoạn-3--mainmenuui-scene-mainmenuunity--hoàn-thiện-audio-2112--2212)
6. [GIAI ĐOẠN 4 — DỌN CỜ DEMO 16/12, NGHIỆM THU 7 TEST CASE QA & BUILD `.exe` (23/12 – 24/12)](#6-giai-đoạn-4--dọn-cờ-demo-1612-nghiệm-thu-7-test-case-qa--build-exe-2312--2412)
7. [PHỤ LỤC (LÀM SAU CÙNG) — BẢN ĐỒ TỔNG METROIDVANIA (`MapUI`)](#7-phụ-lục-làm-sau-cùng--bản-đồ-tổng-metroidvania-mapui)
8. [CONVERSATION HANDOFF — `conversation_in_17122026`](#8-conversation-handoff--conversation_in_17122026)
9. [CONVERSATION HANDOFF — `conversation_in_18122026`](#9-conversation-handoff--conversation_in_18122026)

---

# 1. TỔNG QUAN LỘ TRÌNH 8 NGÀY (17/12 – 25/12/2026)

| Giai đoạn | Thời gian | Trạng thái | Đầu ra bắt buộc (Deliverables) | Mốc đồng bộ với Huy |
| :--- | :---: | :---: | :--- | :--- |
| **GĐ 0** | `17/12` | ✅ **XONG** (`176addf`) | Fix `WindZone` lệch đạn (`Rigidbody2D` Kinematic + `projectileDeflectForce`) & tạo Prefab Variant `WindZone_Updraft.prefab`. | Không đụng file Huy. |
| **GĐ 1** | `17/12 – 18/12` | ✅ **XONG 100%** | ✅ `ShadowCrawler`, `ShadowSlime`, `ShadowWeaver` (có thu dây 5s) + Prefabs (`110b667`)<br>✅ Cụm Lore/Codex (`MemoryFragmentSO`, `CodexManager`, `LoreStele`, `Fragment_01/02`) (`110b667`)<br>✅ Trọn vẹn 4 phòng `LVL02_WhisperingCaverns.unity` + Build Settings + đồng bộ `Portal_To_LVL02` `(0, 1, 0)` trên Hub<br>✅ Nâng cấp cơ chế môi trường (`WindZone` `IActivatable`, `ShadowCage.onBreakTargets`, `SealGate.keepColliderWhenOpen`, `DarkSpikes` trừ máu liên tục sau i-frames) & thêm Debug ContextMenu trên `UpgradeManager`. | **Sẵn sàng commit & bàn giao Scene `LVL02` cho Huy làm Art Pass tối `18/12`.** |
| **GĐ 2** | `19/12 – 20/12` | ⬜ Chưa làm | Dựng `LVL03_EyeOfTheTempest.unity` bằng Tilemap chuẩn (cột gió `WindZone_Updraft`, gió đổi chiều 4s, gương tự động xoay mở Đại Bác, `[SLOT_HUY]_WindCoreBoss`, lối vòng về Hub); Nâng cấp `SaveManager.cs` 3 Slots + mã hóa JSON; Cập nhật `EditorBuildSettings`. | **Bàn giao Scene `LVL03` cho Huy làm Art Pass + thả `WindCoreBoss` tối `20/12`.** |
| **GĐ 3** | `21/12 – 22/12` | ⬜ Chưa làm | Code `MainMenuUI.cs` + dựng `MainMenu.unity` (Continue, New Game 3 Slots, Settings, Codex, Credits, Quit); Hoàn thiện BGM/SFX còn thiếu (`M09.06`). | Không đụng Scene Huy đang làm Art Pass. |
| **GĐ 4** | `23/12 – 24/12` | ⬜ Chưa làm | Tắt `demoUnlockForge = false`, gỡ `Cannon_Hub_Test`, dọn debug; Chạy ký đủ **7 test case QA**; Build `.exe` Windows 60FPS; Merge `main` gắn tag `v1.0-defense`. | **Cùng Huy playtest toàn tuyến & chốt kịch bản Demo `25/12`.** |
| **Phụ lục** | *Nếu dư giờ `23–24/12`* | ⬜ Làm sau | `MapUI.cs` + `MapRoomNode.cs` + `MapCanvas.prefab` (Bản đồ toàn map bấm `Tab`/`M`). | Độc lập hoàn toàn. |

### Quy tắc kỹ thuật bắt buộc (Unity `6000.6.6f1`)
- Luôn dùng `FindAnyObjectByType<T>()` (không dùng `FindFirstObjectByType<T>()` bị cảnh báo `CS0618`).
- Luôn dùng `Rigidbody2D.linearVelocity` (không dùng `.velocity`).
- Input dùng `UnityEngine.InputSystem` (`Keyboard.current`, `Mouse.current`).
- UI dùng **TextMeshPro (`TMPro`)**.
- Chỉ sửa thư mục của Thuận (`Scripts/Core/` trừ `Camera/`, `Scripts/Environment/`, `Scripts/Enemies/Base/`, `Scripts/Enemies/AI/`, `Scripts/NPC/`, `Scripts/Upgrades/`, `Scripts/UI/`, `Audio/`). **Không sửa trực tiếp** `Scripts/Player/`, `Scripts/Projectiles/`, `Scripts/Enemies/Bosses/`, `Art/`.

---

# 2. GIAI ĐOẠN 0 — VÁ LỖI NGẦM `WindZone` & TẠO PREFAB CỘT GIÓ NÂNG ✅ HOÀN THÀNH (`a07c71c`)

## 2.1 Tại sao phải vá `WindZone` trước khi dựng `LVL-02` & `LVL-03`?
1. **Lỗi ngầm không lệch đạn:** Cả `WindZone.prefab` và `LightProjectile.prefab` hiện đều không có `Rigidbody2D`, nên Unity Physics 2D **không bao giờ gọi `OnTriggerStay2D`** giữa gió và đạn.
2. **Độ cong đạn quá gắt:** Nếu dùng chung `windForce = 8.0f` cho cả lực nâng lẫn lệch đạn thì đạn sẽ bị bẻ góc đột ngột. Cần tách biến `projectileDeflectForce` riêng (`1.8f–2.5f`).
3. **Đảo chiều mượt hơn:** Khi `reverseInsteadOfPause = true` (dùng cho `LVL-03`), gọi `windParticles.Clear()` trước khi xoay 180° để vệt gió không bị lật ngược đột ngột giữa không trung.

## 2.2 Sửa nhanh file `Assets/Project/Scripts/Environment/Puzzles/WindZone.cs`
Mở `Assets/Project/Scripts/Environment/Puzzles/WindZone.cs` và cập nhật **3 chỗ nhỏ**:

1. **Thêm biến `projectileDeflectForce` ngay dưới dòng `windForce` (khoảng dòng 18):**
```csharp
        [SerializeField] private float windForce = 8.0f;
        [Tooltip("Lực uốn cong đạn ánh sáng (nên để 1.5 - 2.5 ở LVL-02 để tạo đường cong parabol dễ ngắm bù).")]
        [SerializeField] private float projectileDeflectForce = 2.0f;
```

2. **Trong `Update()` nhánh `reverseInsteadOfPause` (khoảng dòng 97–106), thêm xóa particle cũ trước khi đảo chiều:**
```csharp
            if (reverseInsteadOfPause)
            {
                if (cycleTimer >= blowTime)
                {
                    cycleTimer = 0f;
                    currentWindDir = -currentWindDir;
                    if (windParticles != null) windParticles.Clear();
                    UpdateVisuals();
                    if (isPlayerInside && cachedHud != null) cachedHud.SetWindIndicator(isBlowing, currentWindDir);
                }
                return;
            }
```

3. **Trong `OnTriggerStay2D()` nhánh `LightProjectile` (khoảng dòng 162–166), đổi `windForce` thành `projectileDeflectForce`:**
```csharp
            else if (isBlowing && other.gameObject.layer == LayerMask.NameToLayer("LightProjectile"))
            {
                Vector2 windDelta = currentWindDir * (projectileDeflectForce * Time.fixedDeltaTime);
                OnProjectileWindDeflect?.Invoke(other.gameObject, windDelta);
            }
```

## 2.3 Chỉnh `WindZone.prefab` & Tạo Prefab Variant `WindZone_Updraft.prefab`
1. **Mở `Assets/Project/Prefabs/Environment/WindZone.prefab` (Prefab Mode):**
   - Chọn object gốc `WindZone` → **Add Component → `Rigidbody2D`**:
     - `Body Type`: **`Kinematic`**
     - `Simulated`: **`true`** *(tick)*
     - `Use Full Kinematic Contacts`: **`false`**
   - Trên component `WindZone`: đặt `Projectile Deflect Force = 2.0`.
   - Lưu Prefab (`Ctrl + S`).
2. **Tạo Prefab Variant cho Cột Gió Nâng (`LVL-03`):**
   - Chuột phải vào `Assets/Project/Prefabs/Environment/WindZone.prefab` → **Create → Prefab Variant** → đặt tên **`WindZone_Updraft.prefab`**.
   - Mở `WindZone_Updraft.prefab` và chỉnh các thông số Inspector sau:
     - `BoxCollider2D`: `Size = (2.5, 8.0)`, `Is Trigger = true`.
     - `WindZone`:
       - `Zone Type`: **`Updraft_Vertical`**
       - `Wind Vector`: **`(0, 1)`**
       - `Wind Force`: **`12.0`** *(thắng tốt Gravity `-25` để nâng Player mượt lên cao)*
       - `Projectile Deflect Force`: **`1.5`**
       - `Is Periodic`: **`false`**
       - `Reverse Instead Of Pause`: **`false`**
     - Object con `WindParticles` → `ParticleSystem → Main → Start Color`: đổi sang màu **xanh ngọc sáng (`#72EFDD` – `#C7F9CC`)** để người chơi phân biệt tức thì với gió ngang trắng-xám!
   - Lưu Prefab (`Ctrl + S`).

---

# 3. GIAI ĐOẠN 1 — 3 QUÁI MỚI, CỤM LORE/CODEX & DỰNG `LVL-02` (17/12 – 18/12) ✅ HOÀN THÀNH 100%

## 3.1 Code + Prefab 3 loại Quái mới (`M06.03`) ✅ HOÀN THÀNH (`35d27cf`)

> **Quy tắc chung cho cả 3 Prefab Quái:**
> - **Root Layer:** `Enemy` (Layer `9`)
> - **Child `Visuals`:** chứa `SpriteRenderer` (`Sorting Layer = Characters`, `Order in Layer = 0`) + `Animator` *(Huy sẽ gắn sau)* + child `ShieldVisual` (`SpriteRenderer` vòng sáng tím/đen khi `hasShadowShield == true`).
> - **Kế thừa `EnemyBase`:** tự động có sẵn phá khiên + Stun `1.5s`, nhận 2 Hit từ *Empowered Light* chết ngay, rơi `1–3 LightShardPickup`.

---

### A. Quái #1: `ShadowCrawler` (Tuần tra mặt đất + Lao húc, Có Khiên)
- **Tạo file:** `Assets/Project/Scripts/Enemies/AI/ShadowCrawler.cs`
- **Code chuẩn (copy-paste toàn bộ):**

```csharp
using UnityEngine;
using CradleOfLight.Core.Audio;
using CradleOfLight.Enemies.Base;
using CradleOfLight.Player;

namespace CradleOfLight.Enemies.AI
{
    /// <summary>
    /// Quái tuần tra mặt đất (LVL-02):
    /// - Tuần tra 2.0 u/s, tự quay đầu khi gặp mép vực hoặc tường.
    /// - Phát hiện Player trong tầm thẳng 4.0 u (không bị che bởi Ground) -> lao húc (5.5 u/s), gây 1 HP.
    /// - Có Khiên Sương Đen (2 HP): đạn 1 phá khiên + Stun 1.5s, đạn 2 tiêu diệt (Empowered Light 1 đạn chết).
    /// </summary>
    [RequireComponent(typeof(Rigidbody2D), typeof(Collider2D))]
    public class ShadowCrawler : EnemyBase
    {
        [Header("Patrol & Charge Settings (GDD MEC-05)")]
        [SerializeField] private float patrolSpeed = 2.0f;
        [SerializeField] private float chargeSpeed = 5.5f;
        [SerializeField] private float detectRange = 4.0f;
        [SerializeField] private float chargeLoseSightTime = 0.6f;
        [SerializeField] private int contactDamage = 1;
        [SerializeField] private float contactDamageCooldown = 0.6f;

        [Header("Environment Checks")]
        [SerializeField] private Transform groundCheckPoint;
        [SerializeField] private Transform wallCheckPoint;
        [SerializeField] private float groundCheckDistance = 0.7f;
        [SerializeField] private float wallCheckDistance = 0.35f;
        [SerializeField] private LayerMask groundLayer;
        [SerializeField] private LayerMask playerLayer;

        [Header("Visuals & Audio (Tùy chọn)")]
        [SerializeField] private Transform visualRoot;
        [SerializeField] private Animator crawlerAnimator;
        [SerializeField] private SoundData chargeAlertSFX;

        private Rigidbody2D rb;
        private int moveDirection = 1; // 1 = Phải, -1 = Trái
        private bool isCharging = false;
        private float loseSightTimer = 0f;
        private float nextContactDamageTime = 0f;

        private void Reset()
        {
            maxHealth = 2;
            currentHealth = 2;
            hasShadowShield = true;
            stunDuration = 1.5f;
            groundLayer = LayerMask.GetMask("Ground", "OneWayPlatform");
            playerLayer = LayerMask.GetMask("Player");
        }

        protected override void Awake()
        {
            base.Awake();
            rb = GetComponent<Rigidbody2D>();
            rb.freezeRotation = true;

            if (groundLayer.value == 0) groundLayer = LayerMask.GetMask("Ground", "OneWayPlatform");
            if (playerLayer.value == 0) playerLayer = LayerMask.GetMask("Player");
            if (crawlerAnimator == null) crawlerAnimator = GetComponentInChildren<Animator>();
            if (visualRoot == null && bodyRenderer != null) visualRoot = bodyRenderer.transform;

            ApplyFacingVisual();
        }

        private void FixedUpdate()
        {
            if (isDead) return;

            if (isStunned)
            {
                isCharging = false;
                rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);
                return;
            }

            if (DetectPlayerAhead())
            {
                if (!isCharging)
                {
                    isCharging = true;
                    AudioManager.Instance?.PlaySFX(chargeAlertSFX, transform.position);
                }
                loseSightTimer = chargeLoseSightTime;
            }
            else if (isCharging)
            {
                loseSightTimer -= Time.fixedDeltaTime;
                if (loseSightTimer <= 0f)
                {
                    isCharging = false;
                }
            }

            if (isCharging)
            {
                ChargePlayer();
            }
            else
            {
                PatrolUpdate();
            }
        }

        public void PatrolUpdate()
        {
            if (ShouldTurnAround())
            {
                FlipDirection();
            }

            rb.linearVelocity = new Vector2(moveDirection * patrolSpeed, rb.linearVelocity.y);
        }

        public void ChargePlayer()
        {
            // Chặn lao xuống vực hoặc húc kẹt tường
            if (ShouldTurnAround())
            {
                isCharging = false;
                rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);
                FlipDirection();
                return;
            }

            rb.linearVelocity = new Vector2(moveDirection * chargeSpeed, rb.linearVelocity.y);
        }

        private bool DetectPlayerAhead()
        {
            Vector2 origin = (Vector2)transform.position + Vector2.up * 0.1f;
            Vector2 dir = new Vector2(moveDirection, 0f);
            int mask = groundLayer | playerLayer;

            RaycastHit2D hit = Physics2D.Raycast(origin, dir, detectRange, mask);
            if (hit.collider == null) return false;

            return hit.collider.CompareTag("Player") || ((1 << hit.collider.gameObject.layer) & playerLayer) != 0;
        }

        private bool ShouldTurnAround()
        {
            Vector2 groundOrigin = groundCheckPoint != null
                ? (Vector2)groundCheckPoint.position
                : (Vector2)transform.position + new Vector2(moveDirection * 0.55f, 0f);

            Vector2 wallOrigin = wallCheckPoint != null
                ? (Vector2)wallCheckPoint.position
                : (Vector2)transform.position + new Vector2(moveDirection * 0.45f, 0.1f);

            bool hasGroundAhead = Physics2D.Raycast(groundOrigin, Vector2.down, groundCheckDistance, groundLayer);
            bool hitWallAhead = Physics2D.Raycast(wallOrigin, new Vector2(moveDirection, 0f), wallCheckDistance, groundLayer);

            return !hasGroundAhead || hitWallAhead;
        }

        private void FlipDirection()
        {
            moveDirection = -moveDirection;
            ApplyFacingVisual();
        }

        private void ApplyFacingVisual()
        {
            if (visualRoot != null)
            {
                Vector3 scale = visualRoot.localScale;
                scale.x = Mathf.Abs(scale.x) * moveDirection;
                visualRoot.localScale = scale;
            }

            if (groundCheckPoint != null)
            {
                Vector3 lp = groundCheckPoint.localPosition;
                lp.x = Mathf.Abs(lp.x) * moveDirection;
                groundCheckPoint.localPosition = lp;
            }

            if (wallCheckPoint != null)
            {
                Vector3 lp = wallCheckPoint.localPosition;
                lp.x = Mathf.Abs(lp.x) * moveDirection;
                wallCheckPoint.localPosition = lp;
            }
        }

        private void OnCollisionStay2D(Collision2D collision)
        {
            TryDamagePlayer(collision.gameObject);
        }

        private void OnTriggerStay2D(Collider2D other)
        {
            TryDamagePlayer(other.gameObject);
        }

        private void TryDamagePlayer(GameObject target)
        {
            if (isDead || isStunned || Time.time < nextContactDamageTime) return;
            if (!target.CompareTag("Player")) return;

            if (target.TryGetComponent<PlayerStats>(out var stats))
            {
                stats.TakeDamage(contactDamage, transform.position);
                nextContactDamageTime = Time.time + contactDamageCooldown;
            }
        }

        private void OnDrawGizmosSelected()
        {
            int dir = Application.isPlaying ? moveDirection : 1;
            Vector3 origin = transform.position + Vector3.up * 0.1f;

            Gizmos.color = Color.red;
            Gizmos.DrawRay(origin, Vector3.right * (dir * detectRange));

            Vector3 gOrigin = groundCheckPoint != null
                ? groundCheckPoint.position
                : transform.position + new Vector3(dir * 0.55f, 0f, 0f);
            Gizmos.color = Color.yellow;
            Gizmos.DrawRay(gOrigin, Vector3.down * groundCheckDistance);

            Vector3 wOrigin = wallCheckPoint != null
                ? wallCheckPoint.position
                : transform.position + new Vector3(dir * 0.45f, 0.1f, 0f);
            Gizmos.color = Color.cyan;
            Gizmos.DrawRay(wOrigin, Vector3.right * (dir * wallCheckDistance));
        }
    }
}
```

- **Cách tạo Prefab `Assets/Project/Prefabs/Enemies/ShadowCrawler.prefab`:**
  1. Tạo Empty `ShadowCrawler` (Layer = **`Enemy` (9)**).
  2. Gắn `Rigidbody2D` (`Gravity Scale = 3`, `Freeze Rotation Z = true`), `BoxCollider2D` (`Size = (0.9, 0.7)`), `ShadowCrawler`.
  3. Tạo các con bên trong:
     - `Visuals` (Layer `Enemy`): gắn `SpriteRenderer` (tạm dùng hình vuông/viên thuốc màu tím sẫm, `Sorting Layer = Characters`).
     - `ShieldVisual` (con của `Visuals`): `SpriteRenderer` hình tròn mờ màu xanh tím (`Scale = 1.25`).
     - `GroundCheckPoint` tại `Local Position = (0.55, -0.3, 0)`.
     - `WallCheckPoint` tại `Local Position = (0.5, 0.05, 0)`.
  4. Kéo các tham chiếu vào Inspector `ShadowCrawler`:
     - `Max Health = 2`, `Has Shadow Shield = true`, `Stun Duration = 1.5`
     - `Light Shard Prefab` = `Assets/Project/Prefabs/Projectile/LightShardPickup.prefab` (`Min Shards = 1`, `Max Shards = 3`)
     - `Ground Layer = Ground | OneWayPlatform`, `Player Layer = Player`
     - Kéo `GroundCheckPoint`, `WallCheckPoint`, `Visuals`, `ShieldVisual` vào đúng ô.
  5. Kéo vào `Assets/Project/Prefabs/Enemies/ShadowCrawler.prefab`.

---

### B. Quái #2: `ShadowSlime` (Di chuyển chậm + Telegraph nén thân `0.5s` + Bắn gai `6.0 u/s`, Có Khiên)
- **Tạo file:** `Assets/Project/Scripts/Enemies/AI/ShadowSlime.cs`
- **Code chuẩn (copy-paste toàn bộ):**

```csharp
using System.Collections;
using UnityEngine;
using CradleOfLight.Core.Audio;
using CradleOfLight.Enemies.Base;
using CradleOfLight.Player;
using CradleOfLight.Projectiles;

namespace CradleOfLight.Enemies.AI
{
    /// <summary>
    /// Quái tầm xa (LVL-02):
    /// - Di chuyển chậm 1.2 u/s, tự quay đầu ở mép vực/tường.
    /// - Khi Player trong tầm 6.0 u: dừng lại -> nén thân telegraph 0.5s (QA-UX-02 đọc rõ cả khi Mute)
    ///   -> bắn EnemyProjectile 6.0 u/s mỗi chu kỳ 3.0s.
    /// - Bị đánh vỡ khiên/choáng sẽ ngắt ngay đòn tụ lực.
    /// </summary>
    [RequireComponent(typeof(Rigidbody2D), typeof(Collider2D))]
    public class ShadowSlime : EnemyBase
    {
        [Header("Movement & Ranged Attack (GDD MEC-05)")]
        [SerializeField] private float moveSpeed = 1.2f;
        [SerializeField] private float attackRange = 6.0f;
        [SerializeField] private float shootInterval = 3.0f;
        [SerializeField] private float telegraphDuration = 0.5f;
        [SerializeField] private float projectileSpeed = 6.0f;
        [SerializeField] private int contactDamage = 1;
        [SerializeField] private float contactDamageCooldown = 0.6f;

        [Header("Telegraph Visuals (Nén thân trước khi bắn)")]
        [SerializeField] private Transform visualRoot;
        [SerializeField] private Vector3 squashScale = new Vector3(1.25f, 0.7f, 1f);
        [SerializeField] private Color telegraphColor = new Color(1f, 0.45f, 0.65f, 1f);

        [Header("References")]
        [SerializeField] private Transform firePoint;
        [SerializeField] private GameObject enemyProjectilePrefab;
        [SerializeField] private Transform groundCheckPoint;
        [SerializeField] private LayerMask groundLayer;
        [SerializeField] private SoundData telegraphSFX;
        [SerializeField] private SoundData shootSFX;

        private Rigidbody2D rb;
        private Transform playerTransform;
        private int moveDirection = 1;
        private float shootTimer = 0f;
        private bool isAttacking = false;
        private float nextContactDamageTime = 0f;
        private Vector3 baseVisualScale = Vector3.one;
        private Color baseVisualColor = Color.white;
        private Coroutine attackRoutine;

        private void Reset()
        {
            maxHealth = 2;
            currentHealth = 2;
            hasShadowShield = true;
            stunDuration = 1.5f;
            groundLayer = LayerMask.GetMask("Ground", "OneWayPlatform");
        }

        protected override void Awake()
        {
            base.Awake();
            rb = GetComponent<Rigidbody2D>();
            rb.freezeRotation = true;

            if (groundLayer.value == 0) groundLayer = LayerMask.GetMask("Ground", "OneWayPlatform");
            if (firePoint == null) firePoint = transform;
            if (visualRoot == null && bodyRenderer != null) visualRoot = bodyRenderer.transform;
            if (visualRoot != null) baseVisualScale = visualRoot.localScale;
            if (bodyRenderer != null) baseVisualColor = bodyRenderer.color;
        }

        private void Start()
        {
            GameObject playerObj = GameObject.FindGameObjectWithTag("Player");
            if (playerObj != null) playerTransform = playerObj.transform;
        }

        private void FixedUpdate()
        {
            if (isDead) return;

            if (isStunned)
            {
                InterruptAttack();
                rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);
                return;
            }

            if (isAttacking)
            {
                rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);
                return;
            }

            float distToPlayer = playerTransform != null
                ? Vector2.Distance(transform.position, playerTransform.position)
                : float.MaxValue;

            if (distToPlayer <= attackRange)
            {
                // Quay mặt về phía Player & dừng lại chuẩn bị bắn
                moveDirection = playerTransform.position.x >= transform.position.x ? 1 : -1;
                ApplyFacing();
                rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);

                shootTimer += Time.fixedDeltaTime;
                if (shootTimer >= shootInterval)
                {
                    shootTimer = 0f;
                    attackRoutine = StartCoroutine(TelegraphAndShootRoutine());
                }
            }
            else
            {
                PatrolUpdate();
            }
        }

        private void PatrolUpdate()
        {
            Vector2 gOrigin = groundCheckPoint != null
                ? (Vector2)groundCheckPoint.position
                : (Vector2)transform.position + new Vector2(moveDirection * 0.5f, 0f);

            bool hasGround = Physics2D.Raycast(gOrigin, Vector2.down, 0.7f, groundLayer);
            bool hitWall = Physics2D.Raycast(transform.position, new Vector2(moveDirection, 0f), 0.6f, groundLayer);

            if (!hasGround || hitWall)
            {
                moveDirection = -moveDirection;
                ApplyFacing();
            }

            rb.linearVelocity = new Vector2(moveDirection * moveSpeed, rb.linearVelocity.y);
        }

        private IEnumerator TelegraphAndShootRoutine()
        {
            isAttacking = true;
            yield return TelegraphSquash();

            if (!isDead && !isStunned)
            {
                ShootThorn();
            }

            RestoreVisuals();
            isAttacking = false;
            attackRoutine = null;
        }

        public IEnumerator TelegraphSquash()
        {
            AudioManager.Instance?.PlaySFX(telegraphSFX, transform.position);

            float elapsed = 0f;
            while (elapsed < telegraphDuration)
            {
                if (isDead || isStunned) yield break;

                elapsed += Time.deltaTime;
                float k = Mathf.Clamp01(elapsed / Mathf.Max(0.01f, telegraphDuration));

                if (visualRoot != null)
                {
                    Vector3 target = new Vector3(
                        Mathf.Abs(baseVisualScale.x) * squashScale.x * moveDirection,
                        baseVisualScale.y * squashScale.y,
                        baseVisualScale.z
                    );
                    Vector3 start = new Vector3(Mathf.Abs(baseVisualScale.x) * moveDirection, baseVisualScale.y, baseVisualScale.z);
                    visualRoot.localScale = Vector3.Lerp(start, target, k);
                }

                if (bodyRenderer != null)
                {
                    bodyRenderer.color = Color.Lerp(baseVisualColor, telegraphColor, k);
                }

                yield return null;
            }
        }

        public void ShootThorn()
        {
            if (enemyProjectilePrefab == null)
            {
                Debug.LogWarning($"[ShadowSlime] {name} chưa gán EnemyProjectile Prefab!", this);
                return;
            }

            Vector2 dir = new Vector2(moveDirection, 0f);
            if (playerTransform != null)
            {
                dir = ((Vector2)(playerTransform.position - firePoint.position)).normalized;
            }

            GameObject proj = Instantiate(enemyProjectilePrefab, firePoint.position, Quaternion.identity);
            if (proj.TryGetComponent<EnemyProjectile>(out var ep))
            {
                ep.Setup(dir, projectileSpeed);
            }
            else if (proj.TryGetComponent<Rigidbody2D>(out var projRb))
            {
                projRb.linearVelocity = dir * projectileSpeed;
            }

            AudioManager.Instance?.PlaySFX(shootSFX, firePoint.position);
        }

        private void InterruptAttack()
        {
            if (attackRoutine != null)
            {
                StopCoroutine(attackRoutine);
                attackRoutine = null;
            }
            isAttacking = false;
            RestoreVisuals();
        }

        private void RestoreVisuals()
        {
            if (visualRoot != null)
            {
                visualRoot.localScale = new Vector3(Mathf.Abs(baseVisualScale.x) * moveDirection, baseVisualScale.y, baseVisualScale.z);
            }
            if (bodyRenderer != null)
            {
                bodyRenderer.color = baseVisualColor;
            }
        }

        private void ApplyFacing()
        {
            if (visualRoot != null)
            {
                Vector3 s = visualRoot.localScale;
                s.x = Mathf.Abs(s.x) * moveDirection;
                visualRoot.localScale = s;
            }

            if (groundCheckPoint != null)
            {
                Vector3 lp = groundCheckPoint.localPosition;
                lp.x = Mathf.Abs(lp.x) * moveDirection;
                groundCheckPoint.localPosition = lp;
            }
        }

        private void OnCollisionStay2D(Collision2D collision)
        {
            if (isDead || isStunned || Time.time < nextContactDamageTime) return;
            if (!collision.gameObject.CompareTag("Player")) return;

            if (collision.gameObject.TryGetComponent<PlayerStats>(out var stats))
            {
                stats.TakeDamage(contactDamage, transform.position);
                nextContactDamageTime = Time.time + contactDamageCooldown;
            }
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(1f, 0.5f, 0.2f, 0.5f);
            Gizmos.DrawWireSphere(transform.position, attackRange);
        }
    }
}
```

- **Cách tạo Prefab `Assets/Project/Prefabs/Enemies/ShadowSlime.prefab`:**
  1. Tạo Empty `ShadowSlime` (Layer = **`Enemy` (9)**).
  2. Gắn `Rigidbody2D` (`Gravity Scale = 3`, `Freeze Rotation Z = true`), `CircleCollider2D` (`Radius = 0.45`), `ShadowSlime`.
  3. Tạo các con: `Visuals` (`SpriteRenderer`, `Sorting Layer = Characters`), `ShieldVisual`, `FirePoint` tại `(0, 0.2, 0)`, `GroundCheckPoint` tại `(0.5, -0.35, 0)`.
  4. Inspector `ShadowSlime`:
     - `Max Health = 2`, `Has Shadow Shield = true`, `Stun Duration = 1.5`
     - `Enemy Projectile Prefab` = `Assets/Project/Prefabs/Projectile/EnemyProjectile.prefab`
     - `Light Shard Prefab` = `Assets/Project/Prefabs/Projectile/LightShardPickup.prefab`
     - `Move Speed = 1.2`, `Attack Range = 6.0`, `Shoot Interval = 3.0`, `Telegraph Duration = 0.5`, `Projectile Speed = 6.0`.
  5. Lưu thành `Assets/Project/Prefabs/Enemies/ShadowSlime.prefab`.

---

### C. Quái #3: `ShadowWeaver` (Ngủ trần → Thả dây lao trục Y `15.0 u/s` → Lơ lửng bắn tơ, Không Khiên)
- **Tạo file:** `Assets/Project/Scripts/Enemies/AI/ShadowWeaver.cs`
- **Code chuẩn (copy-paste toàn bộ):**

```csharp
using UnityEngine;
using CradleOfLight.Core.Audio;
using CradleOfLight.Enemies.Base;
using CradleOfLight.Player;
using CradleOfLight.Projectiles;

namespace CradleOfLight.Enemies.AI
{
    /// <summary>
    /// Nhện bóng tối phục kích trên trần hang (LVL-03):
    /// - Không khiên (1 đạn tiêu diệt ngay).
    /// - Ngủ trên trần (Gravity Scale = 0). Khi Player vào cột cảm biến bên dưới (ceilingSensor) ->
    ///   thả dây tơ lao thẳng xuống ngang cao độ Y của Player (15.0 u/s).
    /// - Sau khi chạm cao độ mục tiêu -> lơ lửng bắn tơ (EnemyProjectile) nếu Player ở trong tầm.
    /// </summary>
    [RequireComponent(typeof(Rigidbody2D), typeof(Collider2D))]
    public class ShadowWeaver : EnemyBase
    {
        private enum WeaverState { SleepingOnCeiling, Dropping, Hovering, Retracting }

        [Header("Ambush & Hover Settings (GDD MEC-05)")]
        [SerializeField] private float dropSpeed = 15.0f;
        [SerializeField] private float retractSpeed = 5.0f;
        [SerializeField] private float returnToCeilingDelay = 5.0f;
        [SerializeField] private float maxDropDistance = 8.0f;
        [SerializeField] private float hoverAmplitude = 0.25f;
        [SerializeField] private float hoverFrequency = 2.5f;
        [SerializeField] private float hoverShootInterval = 2.5f;
        [SerializeField] private float webProjectileSpeed = 7.0f;
        [SerializeField] private float shootRange = 9.0f;
        [SerializeField] private int contactDamage = 1;
        [SerializeField] private float contactDamageCooldown = 0.6f;

        [Header("Ceiling Sensor & Silk Thread")]
        [Tooltip("BoxCollider2D (Is Trigger = true) kéo dài dọc xuống phía dưới nhện để phát hiện Player.")]
        [SerializeField] private BoxCollider2D ceilingSensor;
        [SerializeField] private LineRenderer silkLine;
        [SerializeField] private Transform firePoint;
        [SerializeField] private GameObject enemyProjectilePrefab;
        [SerializeField] private SoundData dropAmbushSFX;
        [SerializeField] private SoundData shootWebSFX;

        private Rigidbody2D rb;
        private Collider2D bodyCollider;
        private Transform playerTransform;
        private WeaverState currentState = WeaverState.SleepingOnCeiling;
        private Vector3 ceilingAnchorPos;
        private float targetDropY;
        private float hoverBaseY;
        private float hoverTimer = 0f;
        private float shootTimer = 0f;
        private float lostPlayerTimer = 0f;
        private float nextContactDamageTime = 0f;

        private void Reset()
        {
            maxHealth = 1;
            currentHealth = 1;
            hasShadowShield = false;
        }

        protected override void Awake()
        {
            hasShadowShield = false;
            base.Awake();

            rb = GetComponent<Rigidbody2D>();
            bodyCollider = GetComponent<Collider2D>();
            rb.gravityScale = 0f;
            rb.freezeRotation = true;

            ceilingAnchorPos = transform.position;
            if (firePoint == null) firePoint = transform;

            if (silkLine != null)
            {
                silkLine.positionCount = 2;
                silkLine.useWorldSpace = true;
                UpdateSilkLine();
            }
        }

        private void Start()
        {
            GameObject playerObj = GameObject.FindGameObjectWithTag("Player");
            if (playerObj != null) playerTransform = playerObj.transform;
        }

        private void Update()
        {
            if (isDead) return;

            UpdateSilkLine();

            if (isStunned) return;

            switch (currentState)
            {
                case WeaverState.SleepingOnCeiling:
                    if (DetectPlayerBelow())
                    {
                        DropAttack();
                    }
                    break;

                case WeaverState.Dropping:
                    UpdateDropMovement();
                    break;

                case WeaverState.Hovering:
                    HoverAndShootWeb();
                    break;

                case WeaverState.Retracting:
                    UpdateRetractMovement();
                    break;
            }
        }

        public bool DetectPlayerBelow()
        {
            if (playerTransform == null) return false;

            if (ceilingSensor != null)
            {
                return ceilingSensor.bounds.Contains(playerTransform.position);
            }

            // Fallback nếu chưa gán ceilingSensor: cột rộng 2.5u dọc xuống maxDropDistance
            float dx = Mathf.Abs(playerTransform.position.x - transform.position.x);
            float dy = transform.position.y - playerTransform.position.y;
            return dx <= 1.25f && dy >= 0f && dy <= maxDropDistance;
        }

        public void DropAttack()
        {
            currentState = WeaverState.Dropping;
            if (ceilingSensor != null) ceilingSensor.enabled = false;
            float playerY = playerTransform != null ? playerTransform.position.y : (ceilingAnchorPos.y - maxDropDistance * 0.5f);
            float minAllowedY = ceilingAnchorPos.y - maxDropDistance;
            targetDropY = Mathf.Clamp(playerY, minAllowedY, ceilingAnchorPos.y - 1.0f);

            AudioManager.Instance?.PlaySFX(dropAmbushSFX, transform.position);
        }

        private void UpdateDropMovement()
        {
            Vector3 pos = transform.position;
            pos.y = Mathf.MoveTowards(pos.y, targetDropY, dropSpeed * Time.deltaTime);
            transform.position = pos;

            if (Mathf.Abs(pos.y - targetDropY) <= 0.05f)
            {
                hoverBaseY = pos.y;
                hoverTimer = 0f;
                lostPlayerTimer = 0f;
                shootTimer = hoverShootInterval * 0.5f;
                currentState = WeaverState.Hovering;
            }
        }

        public void HoverAndShootWeb()
        {
            hoverTimer += Time.deltaTime;
            Vector3 pos = transform.position;
            pos.y = hoverBaseY + Mathf.Sin(hoverTimer * hoverFrequency) * hoverAmplitude;
            transform.position = pos;

            bool playerInRange = playerTransform != null &&
                                 Vector2.Distance(transform.position, playerTransform.position) <= shootRange;

            if (!playerInRange)
            {
                lostPlayerTimer += Time.deltaTime;
                if (lostPlayerTimer >= returnToCeilingDelay)
                {
                    StartRetractToCeiling();
                }
                return;
            }

            lostPlayerTimer = 0f;
            shootTimer += Time.deltaTime;
            if (shootTimer >= hoverShootInterval)
            {
                shootTimer = 0f;
                SpawnWebProjectile();
            }
        }

        private void StartRetractToCeiling()
        {
            lostPlayerTimer = 0f;
            shootTimer = 0f;
            currentState = WeaverState.Retracting;
        }

        private void UpdateRetractMovement()
        {
            Vector3 pos = transform.position;
            pos.y = Mathf.MoveTowards(pos.y, ceilingAnchorPos.y, retractSpeed * Time.deltaTime);
            transform.position = pos;

            if (Mathf.Abs(pos.y - ceilingAnchorPos.y) <= 0.05f)
            {
                transform.position = ceilingAnchorPos;
                if (ceilingSensor != null) ceilingSensor.enabled = true;
                currentState = WeaverState.SleepingOnCeiling;
            }
        }

        private void SpawnWebProjectile()
        {
            if (enemyProjectilePrefab == null || playerTransform == null) return;

            Vector2 dir = ((Vector2)(playerTransform.position - firePoint.position)).normalized;
            GameObject proj = Instantiate(enemyProjectilePrefab, firePoint.position, Quaternion.identity);

            if (proj.TryGetComponent<EnemyProjectile>(out var ep))
            {
                ep.Setup(dir, webProjectileSpeed);
            }
            else if (proj.TryGetComponent<Rigidbody2D>(out var projRb))
            {
                projRb.linearVelocity = dir * webProjectileSpeed;
            }

            AudioManager.Instance?.PlaySFX(shootWebSFX, firePoint.position);
        }

        private void UpdateSilkLine()
        {
            if (silkLine == null) return;
            silkLine.SetPosition(0, ceilingAnchorPos);
            silkLine.SetPosition(1, transform.position);
        }

        private void OnTriggerStay2D(Collider2D other)
        {
            if (isDead || isStunned || Time.time < nextContactDamageTime) return;
            if (!other.CompareTag("Player")) return;

            // Chỉ trừ máu khi Player chạm trực tiếp collider thân nhện (bỏ qua Trigger của con CeilingSensor)
            if (bodyCollider != null && !bodyCollider.IsTouching(other)) return;

            if (other.TryGetComponent<PlayerStats>(out var stats))
            {
                stats.TakeDamage(contactDamage, transform.position);
                nextContactDamageTime = Time.time + contactDamageCooldown;
            }
        }

        private void OnDrawGizmosSelected()
        {
            Vector3 anchor = Application.isPlaying ? ceilingAnchorPos : transform.position;
            Gizmos.color = new Color(0.8f, 0.3f, 1f, 0.45f);
            Gizmos.DrawWireCube(anchor + Vector3.down * (maxDropDistance * 0.5f), new Vector3(2.5f, maxDropDistance, 0.1f));
        }
    }
}
```

- **Cách tạo Prefab `Assets/Project/Prefabs/Enemies/ShadowWeaver.prefab`:**
  1. Tạo Empty `ShadowWeaver` (Layer = **`Enemy` (9)**).
  2. Gắn `Rigidbody2D` (`Body Type = Kinematic`, `Gravity Scale = 0`), `CircleCollider2D` (`Radius = 0.45`, `Is Trigger = true`), `LineRenderer` (`Start Width = 0.05`, `End Width = 0.05`, `Material = Sprites-Default`, màu trắng xám mờ), `ShadowWeaver`.
  3. Tạo con `Visuals` (`SpriteRenderer`, `Sorting Layer = Characters`) và con `CeilingSensor` (Empty gắn `BoxCollider2D` `Is Trigger = true`, `Size = (2.5, 8.0)`, `Offset = (0, -4.0)` — đặt ở Layer `Ignore Raycast` để không bị đạn bắn trúng vùng cảm biến!).
  4. Inspector `ShadowWeaver`:
     - `Max Health = 1`, `Has Shadow Shield = false`
     - `Ceiling Sensor` = kéo `CeilingSensor` vào, `Silk Line` = kéo `LineRenderer` vào.
     - `Enemy Projectile Prefab` = `EnemyProjectile.prefab`, `Light Shard Prefab` = `LightShardPickup.prefab`.
  5. Lưu thành `Assets/Project/Prefabs/Enemies/ShadowWeaver.prefab`.

---

## 3.2 Code cụm Lore & Thư viện Codex (`M05.05`, `M07.04`) ✅ HOÀN THÀNH (`35d27cf`)

### A. `MemoryFragmentSO.cs`
- **Tạo file:** `Assets/Project/Scripts/Upgrades/MemoryFragmentSO.cs`

```csharp
using UnityEngine;

namespace CradleOfLight.Upgrades
{
    /// <summary>
    /// Dữ liệu 1 Mảnh Ký Ức cổ đại (Vùng Gió gồm Mảnh #01 tại LVL-02 và Mảnh #02 tại LVL-03).
    /// </summary>
    [CreateAssetMenu(fileName = "Fragment_01", menuName = "CradleOfLight/Lore/MemoryFragmentSO")]
    public class MemoryFragmentSO : ScriptableObject
    {
        public int fragmentID = 1;
        public string title = "Mảnh Ký Ức #01";
        public string areaName = "Vùng Gió — Hẻm Núi Thì Thầm";

        [TextArea(4, 10)]
        public string loreContent = "Nội dung cổ ngữ...";
    }
}
```

### B. `CodexManager.cs`
- **Tạo file:** `Assets/Project/Scripts/Upgrades/CodexManager.cs`
- **Gắn component này vào `Assets/Project/Prefabs/Core/GameManager.prefab`** (giống `UpgradeManager` & `CannonNetworkManager`).

```csharp
using System;
using System.Collections.Generic;
using UnityEngine;
using CradleOfLight.Core.SaveSystem;
using CradleOfLight.UI;

namespace CradleOfLight.Upgrades
{
    /// <summary>
    /// Quản lý bộ sưu tập Mảnh Ký Ức (Codex), đồng bộ 2 chiều với SaveManager.CurrentData.collectedMemoryFragmentIDs.
    /// </summary>
    public class CodexManager : MonoBehaviour
    {
        public static CodexManager Instance { get; private set; }

        [Header("All Memory Fragments (Kéo Fragment_01, Fragment_02... vào đây)")]
        [SerializeField] private List<MemoryFragmentSO> allFragments = new List<MemoryFragmentSO>();

        private readonly HashSet<int> unlockedIDs = new HashSet<int>();

        public IReadOnlyList<MemoryFragmentSO> AllFragments => allFragments;
        public IReadOnlyCollection<int> UnlockedIDs => unlockedIDs;

        public static event Action<MemoryFragmentSO> OnFragmentUnlocked;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(this);
                return;
            }
            Instance = this;
            SyncFromSaveData();
        }

        public void SyncFromSaveData()
        {
            unlockedIDs.Clear();
            if (SaveManager.Instance == null || SaveManager.Instance.CurrentData == null) return;

            var saved = SaveManager.Instance.CurrentData.collectedMemoryFragmentIDs;
            if (saved == null) return;

            for (int i = 0; i < saved.Count; i++)
            {
                unlockedIDs.Add(saved[i]);
            }
        }

        public MemoryFragmentSO FindFragmentByID(int id)
        {
            for (int i = 0; i < allFragments.Count; i++)
            {
                if (allFragments[i] != null && allFragments[i].fragmentID == id)
                {
                    return allFragments[i];
                }
            }
            return null;
        }

        public bool IsUnlocked(int id) => unlockedIDs.Contains(id);

        public void UnlockFragment(int id, bool showNotification = true)
        {
            if (id <= 0) return;

            bool isNew = unlockedIDs.Add(id);
            if (!isNew) return;

            if (SaveManager.Instance != null && SaveManager.Instance.CurrentData != null)
            {
                var list = SaveManager.Instance.CurrentData.collectedMemoryFragmentIDs;
                if (!list.Contains(id))
                {
                    list.Add(id);
                }
                SaveManager.Instance.TriggerAutosave();
            }

            MemoryFragmentSO frag = FindFragmentByID(id);
            OnFragmentUnlocked?.Invoke(frag);

            if (showNotification)
            {
                string label = frag != null ? $"Đã mở khóa Codex: {frag.title}" : $"Đã mở khóa Mảnh Ký Ức #{id:00}";
                DialogueUI.Instance?.ShowNotification(label, 3.0f);
            }
        }

        public List<MemoryFragmentSO> GetUnlockedList()
        {
            SyncFromSaveData();
            List<MemoryFragmentSO> result = new List<MemoryFragmentSO>();
            for (int i = 0; i < allFragments.Count; i++)
            {
                if (allFragments[i] != null && unlockedIDs.Contains(allFragments[i].fragmentID))
                {
                    result.Add(allFragments[i]);
                }
            }
            return result;
        }
    }
}
```

### C. `LoreStele.cs`
- **Tạo file:** `Assets/Project/Scripts/Environment/Interactables/LoreStele.cs`

```csharp
using UnityEngine;
using UnityEngine.Rendering.Universal;
using CradleOfLight.Core.Audio;
using CradleOfLight.Environment.Interfaces;
using CradleOfLight.UI;
using CradleOfLight.Upgrades;

namespace CradleOfLight.Environment.Interactables
{
    /// <summary>
    /// Bia Ký Ức cổ đại đặt ở nhánh phụ (LVL-02: Mảnh #01, LVL-03: Mảnh #02).
    /// Bấm [F] mở DialogueUI đọc cốt truyện, nạp vào CodexManager và làm dịu ánh sáng bia đá.
    /// </summary>
    [RequireComponent(typeof(Collider2D))]
    public class LoreStele : MonoBehaviour, IInteractable
    {
        [Header("Lore Data")]
        [SerializeField] private int fragmentID = 1;
        [SerializeField] private MemoryFragmentSO fallbackFragment;
        [SerializeField] private string promptLabel = "Read Memory Stele";

        [Header("Visuals & Outline")]
        [SerializeField] private SpriteRenderer steleRenderer;
        [SerializeField] private Light2D steleLight;
        [SerializeField] private float unreadLightIntensity = 1.2f;
        [SerializeField] private float readLightIntensity = 0.35f;
        [SerializeField] private Material defaultMaterial;
        [SerializeField] private Material outlineMaterial;
        [SerializeField] private SoundData readSFX;

        public string InteractionPrompt => promptLabel;
        public float HoldDuration => 0f;

        private void Awake()
        {
            GetComponent<Collider2D>().isTrigger = true;
            if (steleRenderer == null) steleRenderer = GetComponentInChildren<SpriteRenderer>();
            if (steleLight == null) steleLight = GetComponentInChildren<Light2D>();
            if (defaultMaterial == null && steleRenderer != null) defaultMaterial = steleRenderer.sharedMaterial;
        }

        private void Start()
        {
            RefreshReadVisual();
        }

        public void Interact()
        {
            MemoryFragmentSO frag = CodexManager.Instance != null
                ? CodexManager.Instance.FindFragmentByID(fragmentID)
                : null;

            if (frag == null) frag = fallbackFragment;

            string title = frag != null ? frag.title : $"Mảnh Ký Ức #{fragmentID:00}";
            string content = frag != null ? frag.loreContent : "Những dòng cổ ngữ mờ nhạt về Cội Nguồn Ánh Sáng...";

            AudioManager.Instance?.PlaySFX(readSFX, transform.position);

            DialogueUI.Instance?.ShowDialogue(title, content, () =>
            {
                CodexManager.Instance?.UnlockFragment(fragmentID);
                RefreshReadVisual();
            });
        }

        public void Highlight(bool state)
        {
            if (steleRenderer == null) return;

            if (outlineMaterial != null && defaultMaterial != null)
            {
                steleRenderer.sharedMaterial = state ? outlineMaterial : defaultMaterial;
                steleRenderer.color = Color.white;
            }
            else
            {
                steleRenderer.color = state ? new Color(1f, 0.96f, 0.8f) : Color.white;
            }
        }

        private void RefreshReadVisual()
        {
            bool alreadyRead = CodexManager.Instance != null && CodexManager.Instance.IsUnlocked(fragmentID);
            if (steleLight != null)
            {
                steleLight.intensity = alreadyRead ? readLightIntensity : unreadLightIntensity;
            }
        }
    }
}
```

### D. Tạo 2 Asset `MemoryFragmentSO` & Prefab `LoreStele.prefab`
1. Tạo thư mục `Assets/Project/ScriptableObjects/Lore/`.
2. Chuột phải → **Create → CradleOfLight → Lore → MemoryFragmentSO** để tạo 2 file:
   - **`Fragment_01.asset`**:
     - `Fragment ID`: `1`
     - `Title`: `Mảnh Ký Ức #01 — Tiếng Đục Giữa Hẻm Gió`
     - `Area Name`: `Hẻm Núi Thì Thầm (LVL-02)`
     - `Lore Content`: *"Khi màn sương đen tràn xuống từ Đỉnh Gió Gầm, các thợ đá đã dựng lên những tấm gương pha lê để giữ lại tia sáng cuối cùng. Boran ở lại khóa chặt cổng lò rèn, tin rằng một ngày nào đó Tinh Linh sẽ quay về thắp lại ngọn lửa cổ xưa."*
   - **`Fragment_02.asset`**:
     - `Fragment ID`: `2`
     - `Title`: `Mảnh Ký Ức #02 — Mạng Lưới Đại Bác Cổ Đại`
     - `Area Name`: `Đỉnh Gió Gầm (LVL-03)`
     - `Lore Content`: *"Trước khi cơn bão vĩnh cửu xé nát bầu trời, những khẩu Đại Bác Ánh Sáng từng nối liền Cổ Thụ với mọi đỉnh núi nguyên tố. Chỉ cần đánh thức một khẩu ngoài biên giới, khẩu gốc dưới tán Cổ Thụ sẽ tự khắc hưởng ứng."*
3. Mở **`Assets/Project/Prefabs/Core/GameManager.prefab`** → gắn `CodexManager` → kéo `Fragment_01` và `Fragment_02` vào `All Fragments`.
4. Tạo **`Assets/Project/Prefabs/Hazards/LoreStele.prefab`**:
   - Root Layer = **`Interactable` (14)**, `BoxCollider2D` (`Is Trigger = true`, `Size = (1.2, 1.8)`), script `LoreStele`.
   - Con `Visuals`: `SpriteRenderer` (`Sorting Layer = Props_Interactive`), con `SteleLight`: `Spot Light 2D` (`Outer Angle = 360`, màu xanh dương nhạt, `Radius = 3.0`).
   - Gán `Outline Material = Assets/Project/Art/Materials/Mat_WhiteOutline.mat`.

---

## 3.3 Dựng Scene `Assets/Project/Scenes/LVL02_WhisperingCaverns.unity` bằng Tilemap chuẩn (`M10.03`) ✅ HOÀN THÀNH

### Cách tạo Scene mới chuẩn & nhanh nhất (không dựng Greybox rời nữa!)
1. Trong cửa sổ **Project** của Unity, chọn `Assets/Project/Scenes/AREA02_TheCradle_Hub.unity` → bấm **`Ctrl + D`** (Duplicate) → đổi tên thành **`LVL02_WhisperingCaverns.unity`**.
2. Mở `LVL02_WhisperingCaverns.unity`:
   - **Giữ nguyên** `CORE_and_UI`, `PLAYER_SPAWN`, `ParallaxBackground` (`BG_Far`, `BG_Mid`, `BG_Near`), và **`Grid`** (gồm 3 Tilemap đã cấu hình sẵn Layer/Collider/Effector: `Tilemap_Background`, `Tilemap_Ground` [Layer `Ground (6)`], `Tilemap_OneWayPlatform` [Layer `OneWayPlatform (8)` + `PlatformEffector2D`]).
   - **Xóa toàn bộ con cũ** bên trong `ROOMS_and_PUZZLES`.
   - Chọn lần lượt `Tilemap_Ground`, `Tilemap_Background`, `Tilemap_OneWayPlatform` → bấm dấu `⋮` trên component **`Tilemap` → `Clear All Tiles`**.
   - Dùng **Tile Palette** có sẵn trong repo (`Assets/Project/Art/Enviroment/Cavern/Tilemap/ground_auto.asset` — Rule Tile tự bo góc) để vẽ thẳng địa hình!
   - *(Đừng quên thêm `LVL02_WhisperingCaverns.unity` vào `File → Build Profiles / Build Settings` để test chuyển cảnh 2 chiều với Hub ngay lập tức!)*

### Cấu trúc Hierarchy chuẩn (khớp 100% `AREA02_TheCradle_Hub`)
```text
LVL02_WhisperingCaverns
├── CORE_and_UI
│   ├── Main Camera               (Prefab)
│   ├── GlobalLight_Base          (Global Light 2D, Intensity = 0.4)
│   ├── GameManager               (Prefab)
│   ├── HUDCanvas                 (Prefab)
│   ├── DialogueCanvas            (Prefab)
│   ├── PauseMenuCanvas           (Prefab)
│   └── EventSystem
├── PLAYER_SPAWN
│   ├── PlayerSpawnPoint          (Pos: (3, 1, 0))
│   └── Player                    (Prefab Player.prefab — Pos: (3, 1, 0))
├── ROOMS_and_PUZZLES
│   ├── Room_LVL02_01_WindIntro   (RoomController: roomID = "LVL02_Room1")
│   ├── Room_LVL02_02_LaunchChasm (RoomController: roomID = "LVL02_Room2")
│   ├── Room_LVL02_03_BoranBranch (RoomController: roomID = "LVL02_Room3_Boran")
│   └── Room_LVL02_04_ExitTempest (RoomController: roomID = "LVL02_Room4")
├── ParallaxBackground
│   ├── BG_Far
│   ├── BG_Mid
│   └── BG_Near
└── Grid                          (Cell Size = 1x1)
    ├── Tilemap_Background        (Layer: Default, Sorting: Background_Parallax / Order -10)
    ├── Tilemap_Ground            (Tag: Ground, Layer: Ground = 6, TilemapCollider2D)
    └── Tilemap_OneWayPlatform    (Tag: Ground, Layer: OneWayPlatform = 8, PlatformEffector2D)
```

### Quy ước tọa độ Tile (`Grid Cell Size = 1×1`)
- Vẽ 1 ô Tile tại tọa độ `(x, y)` sẽ chiếm vùng `[x .. x+1, y .. y+1]`.
- Quy ước **sàn mặt đất tầng trệt vẽ ở hàng `Y = -1` (dày xuống `-4..-1`)** → bề mặt đứng của Player là đúng **`Y = 0.0`**.
- **Nhảy thường (`Space`):** cao max `2.88u` (qua bậc `2` tile), ngang max `4.3u` (qua hố `3` tile).
- **`Launch` (Chuột phải):** vượt mượt hố rộng **`5–6` tile** và bậc cao **`4–5` tile**.

---

### Bảng tọa độ chi tiết từng phòng (đã chuẩn hóa theo Phòng 1 thực tế trên `LVL02_WhisperingCaverns.unity`)

> **Quy ước chung của toàn Scene `LVL02` (đã áp dụng thực tế ở Phòng 1):**
> - Mọi object `Room_LVL02_0X_*` đặt **`Transform Position = (0, 0, 0)`**, căn vùng Trigger bằng `BoxCollider2D.Offset` và `Size` để Local Position của mọi object con trùng 100% World Position.
> - Sàn tầng trệt vẽ tại `Y = -6..-1` → bề mặt đứng của Player là **`Y = 0.0`**.
> - Trần tầng trệt vẽ tại `Y = 10..12` → mặt dưới trần là **`Y = 10.0`** *(chừa độ cao lòng hang `10 units`)*.
> - Do pivot prefab: `CheckpointAltar` và `RemotePedestal` đặt ở **`Y = mặt_sàn + 0.5`**; `SealGate` đặt ở **`Y = mặt_sàn`**.

#### Phòng 1 — `Room_LVL02_01_WindIntro` (`X: -2 → 32`, `Y: 0 → 10`) — ✅ HOÀN THÀNH *(đã test & chặn cheese bắn thẳng)*
- **Tile thực tế đã vẽ (`Tilemap_Ground` — 415 tiles):**
  - Tường trái: `X: -5..-2`, `Y: -6..12`
  - Sàn chính: `X: -2..32`, `Y: -6..-1` *(mặt sàn `Y = 0`)*
  - Trần phòng: `X: -2..32`, `Y: 10..12` *(mặt dưới trần `Y = 10`)*
  - Bục đá giữa phòng: `X: 13..15`, `Y: 0` *(mặt bục `Y = 1.0`, dùng đứng ngắm bù gió)*
  - Tường chắn & gờ đá chống bắn thẳng bên dưới `EnergyPylon`:
    - `X: 27..32`, `Y: 6..7` *(gờ đá nhô ra chặn đường bắn thẳng từ sàn dưới!)*
    - `X: 29..32`, `Y: 5` và `Y: 8..9`
    - `X: 30..32`, `Y: 3..4` *(chừa khe cửa cao `3u` từ `Y = 0..2` cho `SealGate`)*
- **Tile thực tế (`Tilemap_OneWayPlatform`):** `X: 6..8`, `Y: 2` *(3 tiles)*.
- **Objects thực tế trong `Room_LVL02_01_WindIntro` (Transform `(0, 0, 0)`):**

| Object / Prefab | Position `(X, Y, Z)` | Thông số Inspector thực tế |
| :--- | :---: | :--- |
| `Room_LVL02_01_WindIntro` (`RoomController`) | `(0, 0, 0)` | `BoxCollider2D`: `Offset = (16, 5.5)`, `Size = (34, 11)` \| `Room ID = "LVL02_Room1"` |
| `PlayerSpawnPoint` & `Player` (`PLAYER_SPAWN`) | `(0, 1, 0)` | *(Có thể nhích sang `(2, 1, 0)` nếu muốn cách xa Portal hơn)* |
| `Portal_BackToHu` (`ScenePortalTrigger`) | `(-1.5, 1.5, 0)` | `Scale = (1.5, 4, 1)` \| `Target Scene = "AREA02_TheCradle_Hub"`, `Target Spawn = (91, -2, 0)`, `Facing = -1` |
| `CheckpointAltar` | `(5, 0.5, 0)` | `Checkpoint ID = "CP_LVL02_01"` \| `Hint Text = "Gió ngang làm cong tia sáng — hãy ngắm lệch sang phải để bù gió rồi dội qua gương!"` |
| `WindZone` | `(19, 5, 0)` | `BoxCollider2D Size = (18, 6)` \| `Wind Vector = (-1, 0)`, `Is Periodic = false`, `Player Push Speed = 3.5`, **`Projectile Deflect Force = 1.6`** |
| `RemotePedestal` | `(11, 0.5, 0)` | `Linked Mirror` = `ReflectionMirror` |
| `ReflectionMirror` + `Mirror_Chain` | `(19, 8.8, 0)` & `(19, 9.74, 0)` | `Type = Steerable_Pedestal`, `Current Angle = 90` *(xoay 1 lần thành `135°`)*; `Mirror_Chain` `Size.y = 1.78` |
| `EnergyPylon` | `(29.3, 9.7, 0)` | **`Rotation Z = 90°`** *(hitbox nằm gọn ngoài tường tại `(28.5, 9.7)`)* \| `Target Behaviours`: `SealGate_LVL02_01`, `Room_LVL02_01_WindIntro` |
| `SealGate_LVL02_01` (`SealGate`) | `(31.5, 0, 0)` | `Gate ID = "GATE_LVL02_01"` |
| `LightShardPickup` (×2) | `(15, 1.1, 0)` & `(23, 0.1, 0)` | — |

---

#### Phòng 2 — `Room_LVL02_02_LaunchChasm` (`X: 33 → 75`, `Y: 0 → 10`) — ✅ HOÀN THÀNH (`18/12`)
*(Nối liền sát mép phải Phòng 1 tại **`X = 33`**, đồng bộ trần `Y = 10..12`!)*
- **Vẽ Tile (`Tilemap_Ground`):**
  - Bờ 1 (nối liền Phòng 1): `X: 33..39`, `Y: -6..-1`
  - **Vực 1 rộng `6 tile`:** để trống `X: 40..45`
  - Đảo giữa (bờ 2 — dài `10u` cho `ShadowCrawler` tuần tra): `X: 46..55`, `Y: -6..-1`
  - **Vực 2 rộng `6 tile`:** để trống `X: 56..61`
  - Bờ 3: `X: 62..74`, `Y: -6..-1`
  - Bục đá cao để Launch rẽ lên Phòng 3 (Boran): `X: 64..68`, `Y: 4` *(mặt bục `Y = 5`, cao `5u` vừa tầm Launch)*
  - Trần phòng: `X: 33..57`, `Y: 10..12` và `X: 64..74`, `Y: 10..12` *(**CHỪA LỖI LÊN PHÒNG 3** ở `X: 58..63`!)*
- **Vẽ Tile (`Tilemap_OneWayPlatform`):**
  - Bậc lên Phòng 3: `X: 59..63`, `Y: 7` *(nhảy thường từ bục `Y = 5` lên `Y = 8` → nhảy lên sàn Phòng 3 ở `Y = 11`!)*.
- **Đặt Objects (con của `Room_LVL02_02_LaunchChasm` — Transform `(0, 0, 0)`):**

| Object / Prefab | Position `(X, Y, Z)` | Thông số Inspector quan trọng |
| :--- | :---: | :--- |
| `Room_LVL02_02_LaunchChasm` (`RoomController`) | `(0, 0, 0)` | `BoxCollider2D`: `Offset = (54, 5.0)`, `Size = (42, 10)` \| `Room ID = "LVL02_Room2"` |
| `CheckpointAltar` | `(35, 0.5, 0)` | `Checkpoint ID = "CP_LVL02_02"` |
| `DarkAbyss` (×2) | `(43, -4.5, 0)` & `(59, -4.5, 0)` | `BoxCollider2D Size = (10, 2)` mỗi hố |
| `DarkSpikes` (×2) | `(39, 0.2, 0)` & `(73, 0.2, 0)` | Đặt gọn sát mép/góc để không vướng đường tuần tra của Crawler |
| `RespawnPoint` (`SafeRespawnTrigger` ×3) | `(37.5, 0.5, 0)`, `(48, 0.5, 0)`, `(64, 0.5, 0)` | Lưu điểm đứng an toàn ở đầu mỗi bờ |
| **`ShadowCrawler`** | `(51, 0.6, 0)` | Tuần tra trên đảo giữa `X: 46..55` (`Patrol Speed = 2`, `Charge Speed = 5.5`, `Detect Range = 4`) |
| **`ShadowSlime`** | `(70, 0.6, 0)` | Đón đầu trên bờ 3 (`Attack Range = 6`, `Telegraph = 0.5s`, `Projectile Speed = 6`) |
| `LightShardPickup` (×2) | `(66, 6.2, 0)` & `(61, 9.2, 0)` | Dẫn mắt người chơi nhìn thấy lối rẽ lên nhánh Boran |

---

#### Phòng 3 — `Room_LVL02_03_BoranBranch` (`X: 53 → 95`, `Y: 11 → 21`) — ✅ HOÀN THÀNH (`18/12`) (*Giải cứu Boran `SQ-01` & Mảnh `#01`*)
> **Cập nhật thực tế đã nâng cấp (`18/12`):**
> - Xây tường chặn chống cheese Launch ở `X: 65..66, Y: 15..22`; dời `ReflectionMirror` về **`(73.0, 16.5)`** (`Current Angle = 135°` → vặn 1 lần sang `180°` bắn từ `RemotePedestal` góc `18.5°–23°` với `Projectile Deflect Force = 1.2` trúng `ShadowCage`).
> - `WindZone` implement `IActivatable` (`Deactivate On Activate = true`, `Player Push Speed = 10`) chặn cứng lối sang Boran; `ShadowCage` thêm `onBreakTargets` nối tới `WindZone` → phá lồng là **ngắt gió ngay** (và tự tắt sẵn nếu load lại file Save đã cứu Boran).
> - Đã gắn `RadiantBloom` nối `Room3_BloomLight` (`Dark Intensity = 0`), `DarkSpikes` khớp collider `Size X = 4.0`, `LoreStele` (`Fragment_01`), `BoranNPC` (`isForgeStation = false`, `demoUnlockForge = false`, `State = Trapped`).
- **Vẽ Tile (`Tilemap_Ground`):**
  - Tường trái: `X: 51..52`, `Y: 10..22` | Tường phải: `X: 95..96`, `Y: 10..22`
  - Trần phòng: `X: 53..94`, `Y: 21..22`
  - Sàn bờ trái (vào từ Phòng 2): `X: 53..57`, `Y: 10` và `X: 64..65`, `Y: 10` *(mặt sàn `Y = 11`)*
  - **Vực gió rộng `6 tile`:** để trống `X: 66..71`, `Y: 10` *(rớt xuống sẽ đáp an toàn xuống bờ 3 Phòng 2)*
  - Bệ giam Boran + Bia Ký Ức: `X: 72..89`, `Y: 10` và `X: 93..94`, `Y: 10` *(**CHỪA KHE LỐI TẮT** rộng `3 tile` tại `X: 90..92, Y: 10` thông xuống Phòng 4!)*
  - Vách trên cửa tắt: `X: 87..89`, `Y: 14..20` *(chừa khe cửa `Y = 11..13` cho `SealGate`)*
- **Vẽ Tile (`Tilemap_OneWayPlatform`):**
  - Nắp lỗ leo lên từ Phòng 2: `X: 58..63`, `Y: 10`
  - Nắp khe lối tắt xuống Phòng 4: `X: 90..92`, `Y: 10` *(đi được 2 chiều sau khi mở cửa!)*
- **Đặt Objects (con của `Room_LVL02_03_BoranBranch` — Transform `(0, 0, 0)`):**

| Object / Prefab | Position `(X, Y, Z)` | Thông số Inspector quan trọng |
| :--- | :---: | :--- |
| `Room_LVL02_03_BoranBranch` (`RoomController`) | `(0, 0, 0)` | `BoxCollider2D`: `Offset = (74, 16)`, `Size = (42, 10)` \| `Room ID = "LVL02_Room3_Boran"` |
| `CheckpointAltar` | `(55.5, 11.5, 0)` | `Checkpoint ID = "CP_LVL02_Boran"` \| `Hint Text = "Bắn dội gương bù gió phá lồng hắc thạch, hoặc Phóng Thân qua vực rồi giữ [F] giải cứu Boran!"` |
| `WindZone` | `(69, 15.5, 0)` | `BoxCollider2D Size = (10, 8)` \| `Wind Vector = (-1, 0)`, `Is Periodic = false`, `Player Push Speed = 3.0`, **`Projectile Deflect Force = 1.6`** |
| `RemotePedestal` | `(64.5, 11.5, 0)` | Kéo `ReflectionMirror` bên dưới vào `Linked Mirror` |
| `ReflectionMirror` | `(77, 18.8, 0)` | `Type = Steerable_Pedestal`, `Current Angle = 180` *(xoay 1 lần thành `225°` pháp tuyến xuống-trái → bắn chéo từ bờ trái xuyên gió lên gương sẽ nảy thẳng xuống `ShadowCage` tại `(77, 11.5)`!)* |
| **`ShadowCage`** | `(77, 11.5, 0)` | `Durability = 2` \| Kéo `BoranNPC` vào ô `Jailed NPC` |
| **`BoranNPC`** | `(77, 11.3, 0)` | **CỰC QUAN TRỌNG:** `Is Forge Station = false`, `Demo Unlock Forge = false`, `State = Trapped`, `Npc ID = "NPC_Boran"` |
| **`LoreStele`** | `(82.5, 11.5, 0)` | `Fragment ID = 1`, `Fallback Fragment = Fragment_01` |
| `EnergyPylon` | `(85.5, 14.5, 0)` | Nối `Target Behaviours` tới `SealGate_LVL02_BORAN_SHORTCUT` + `Room_LVL02_03_BoranBranch` |
| `SealGate` (`SealGate_LVL02_BORAN_SHORTCUT`) | `(88, 11, 0)` | `Gate ID = "GATE_LVL02_BORAN_SHORTCUT"` *(mở 2 chiều sang khe lối tắt `X: 90..92`)* |

---

#### Phòng 4 — `Room_LVL02_04_ExitTempest` (`X: 75 → 115`, `Y: 0 → 10`) — ✅ HOÀN THÀNH (`18/12`) (*Hoa Soi Sáng + Gió ép xuống + Cầu `SealGate` nâng che gai → Cổng `LVL-03`*)
> **Cập nhật thực tế đã nâng cấp (`18/12`):**
> - Cơ chế giải đố nâng cấp: dùng `WindZone` (`Updraft_Vertical`, `Wind Vector = (0, -1)`, `Wind Force = 10`) ép xuống bãi `DarkSpikes` (`Size X = 8.45`); bắn `EnergyPylon` qua gương để mở `SealGate_midroom4` (`GATE_LVL02_04_MID`) **VÀ** kéo dàn 5 `SealGate_platform` (`GATE_LVL02_04_BRIDGE`, **`Keep Collider When Open = true`**) từ `Y = -5` lên làm cầu che gai!
> - Bước qua cầu lên bục kích hoạt `LightPressurePad` tại `(100, 6)` mở `SealGate_Winroom` (`GATE_LVL02_04_EXIT`) + clear `Room_LVL02_04_ExitTempest` → đi tới `ScenePortalTrigger` sang `LVL03_EyeOfTheTempest` (`Target Spawn = (2, 1)`).
> - Đã gắn `RadiantBloom` nối `Room4_BloomLight` (`Dark Intensity = 0`).
- **Vẽ Tile (`Tilemap_Ground`):**
  - Sàn chính: `X: 75..114`, `Y: -6..-1` *(mặt sàn `Y = 0`)*
  - Trần phòng: `X: 75..89`, `Y: 10..10` và `X: 93..114`, `Y: 10..12` *(khớp khe `X: 90..92` nối Phòng 3!)*
  - Tường chắn phải: `X: 115..118`, `Y: -6..12`
  - Bục cao bên phải (đặt `ShadowSlime` & `EnergyPylon`): `X: 97..105`, `Y: 4` *(mặt bục `Y = 5`)*
  - Vách đá che phía trước bục (chặn bắn thẳng từ sàn dưới): `X: 96`, `Y: 4..7` *(đỉnh vách `Y = 8`)*
  - Vách trên cửa cuối: `X: 108..110`, `Y: 3..9`
- **Vẽ Tile (`Tilemap_OneWayPlatform`):**
  - Bậc thang lối tắt lên/xuống Phòng 3: `X: 90..92`, `Y: 4` và `Y: 7`.
- **Đặt Objects (con của `Room_LVL02_04_ExitTempest` — Transform `(0, 0, 0)`):**

| Object / Prefab | Position `(X, Y, Z)` | Thông số Inspector quan trọng |
| :--- | :---: | :--- |
| `Room_LVL02_04_ExitTempest` (`RoomController`) | `(0, 0, 0)` | `BoxCollider2D`: `Offset = (95, 5)`, `Size = (40, 10)` \| `Room ID = "LVL02_Room4"` \| Kéo `Room4_AmbientLight`, `EnergyPylon`, `CheckpointAltar` vào Inspector |
| `Room4_AmbientLight` (`Spot Light 2D` / `Freeform Light 2D`) | `(95, 5, 0)` | `Intensity = 0.2`, phủ trọn Phòng 4 để `RadiantBloom` nâng sáng lên `1.0` |
| `CheckpointAltar` | `(77, 0.5, 0)` | `Checkpoint ID = "CP_LVL02_04"` \| `Hint Text = "Thắp sáng Hoa Soi Sáng, vặn bệ xoay gương rồi bắn vượt qua vách đá!"` |
| `RadiantBloom` | `(81, 2.2, 0)` | Kéo `Room4_AmbientLight` vào `Ambient Room Light` |
| **`ShadowCrawler`** | `(87, 0.6, 0)` | Tuần tra sàn dưới |
| **`ShadowSlime`** | `(100, 5.6, 0)` | Đứng trên bục cao `Y = 5` bắn gai xuống |
| `RemotePedestal` | `(84, 0.5, 0)` | Kéo `ReflectionMirror` bên dưới vào `Linked Mirror` |
| `ReflectionMirror` | `(91, 8.8, 0)` | `Type = Steerable_Pedestal`, `Current Angle = 90` *(xoay 1 lần thành `135°` → bắn thẳng lên nảy ngang qua đỉnh vách `Y = 8` trúng `EnergyPylon`!)* |
| `EnergyPylon` | `(104.3, 8.8, 0)` | **`Rotation Z = 90°`** \| Nối `Target Behaviours` tới `SealGate_LVL02_EXIT` + `Room_LVL02_04_ExitTempest` |
| `SealGate` (`SealGate_LVL02_EXIT`) | `(109, 0, 0)` | `Gate ID = "GATE_LVL02_EXIT"` |
| `Portal_ToLVL03` (`ScenePortalTrigger`) | `(113.5, 1.5, 0)` | `Scale = (1.5, 4, 1)` \| `Target Scene = "LVL03_EyeOfTheTempest"`, `Target Spawn = (2, 1, 0)`, `Facing = 1` |

---

### Đồng bộ cổng 2 chiều trên `AREA02_TheCradle_Hub.unity` — ✅ HOÀN THÀNH (`18/12`)
- Đã cập nhật `Portal_To_LVL02` tại `(94, -2, 0)` trên `AREA02_TheCradle_Hub.unity`:
  - `Target Scene Name`: **`LVL02_WhisperingCaverns`**
  - `Target Spawn Position`: **`(0, 1, 0)`** *(khớp `PlayerSpawnPoint` của `LVL02`, hết kẹt mặt sàn)*
- Đã audit tự động toàn bộ `LVL02_WhisperingCaverns.unity` & `AREA02_TheCradle_Hub.unity` — **0 lỗi reference, 0 trùng `Gate ID`/`Checkpoint ID`**. Commit & bàn giao Scene `LVL02_WhisperingCaverns.unity` cho Huy làm Art Pass tối `18/12`!

---

# 4. GIAI ĐOẠN 2 — GREY-BOX `LVL-03`, NÂNG CẤP `SaveManager` 3 SLOTS & BUILD SETTINGS (19/12 – 20/12)

## 4.1 Dựng Scene `Assets/Project/Scenes/LVL03_EyeOfTheTempest.unity` bằng Tilemap chuẩn (`M10.04`)

### Cấu trúc Hierarchy chuẩn (Duplicate từ `AREA02_TheCradle_Hub`, xóa con trong `ROOMS_and_PUZZLES` & `Clear All Tiles`)
```text
LVL03_EyeOfTheTempest
├── CORE_and_UI
│   ├── Main Camera               (Prefab)
│   ├── GlobalLight_Base          (Global Light 2D, Intensity = 0.35 — màu xanh bão tối)
│   ├── GameManager               (Prefab)
│   ├── HUDCanvas                 (Prefab)
│   ├── DialogueCanvas            (Prefab)
│   ├── PauseMenuCanvas           (Prefab)
│   ├── CannonSelectCanvas        (Prefab — BẮT BUỘC có để mở bảng chọn Đại Bác!)
│   └── EventSystem
├── PLAYER_SPAWN
│   ├── PlayerSpawnPoint          (Pos: (3, 1, 0))
│   └── Player                    (Prefab Player.prefab — Pos: (3, 1, 0))
├── ROOMS_and_PUZZLES
│   ├── Room_LVL03_01_Updrafts    (RoomController: roomID = "LVL03_Room1")
│   ├── Room_LVL03_02_Storm       (RoomController: roomID = "LVL03_Room2")
│   ├── Room_LVL03_03_CannonPrep  (RoomController: roomID = "LVL03_Room3_Cannon")
│   ├── Room_LVL03_04_BossArena   (RoomController: roomID = "LVL03_Room4_Boss")
│   └── [SLOT_HUY]_WindCoreBoss   (Empty placeholder tại tâm Đấu trường Boss)
├── ParallaxBackground
│   ├── BG_Far
│   ├── BG_Mid
│   └── BG_Near
└── Grid                          (Cell Size = 1x1)
    ├── Tilemap_Background
    ├── Tilemap_Ground            (Layer: Ground = 6)
    └── Tilemap_OneWayPlatform    (Layer: OneWayPlatform = 8)
```

### Bố trí chi tiết 4 Khu vực (Phong huyệt thẳng đứng kết hợp cao trào Boss)
1. **Khu 1 — Trục Gió Nâng (`X: 0 → 26`, `Y: 0 → 22`):**
   - `Portal_BackToLVL02` tại `(0.5, 1.5)` trỏ về `LVL02_WhisperingCaverns`.
   - `CheckpointAltar` (`CP_LVL03_01`) tại `(4, 0.5)`.
   - Ghép **2–3 cột `WindZone_Updraft.prefab`** (`Zone Type = Updraft_Vertical`, `Wind Vector = (0, 1)`, `Wind Force = 12.0`) xen kẽ các bậc `OneWayPlatform` để đưa Player leo từ `Y = 0` lên `Y = 20`.
   - Đặt **2 `ShadowWeaver.prefab`** bám trên trần các hốc nghỉ giữa trục nâng (thả rơi phục kích dọc trục Y khi Player lơ lửng đi ngang!) và 1 `ShadowSpitter.prefab` trên vách đối diện.
2. **Khu 2 — Hành lang Bão Đổi Chiều `4s` & Mảnh Ký Ức `#02` (`X: 26 → 66`, `Y: 20`):**
   - `CheckpointAltar` (`CP_LVL03_02`) tại `(28, 20.5)`.
   - Đặt **`WindZone.prefab`** phủ dọc hành lang bão:
     - `Zone Type = Gust_Horizontal`, `Wind Vector = (-1, 0)`
     - `Is Periodic = true`, **`Reverse Instead Of Pause = true`**, **`Blow Time = 4.0`** *(cứ 4s tự đổi chiều trái ↔ phải)*
     - `Projectile Deflect Force = 2.0`.
   - Đặt 1 hốc nhỏ phía trên hành lang (`Y = 26`, dùng `Launch` lúc xuôi gió bay lên) chứa **`LoreStele.prefab`** (`Fragment ID = 2`, `Fallback Fragment = Fragment_02`).
   - Rải 1 `ShadowWeaver` + 1 `ShadowCrawler` trên bục đá giữa bão.
3. **Khu 3 — Tiền Phòng Boss: Câu đố Gương Tự Động Xoay mở Khẩu Đại Bác (`X: 66 → 98`, `Y: 20`):**
   - `CheckpointAltar` (`CP_LVL03_BossPrep`) tại `(68, 20.5)`.
   - **Câu đố Gương Tự Động Xoay (`M05.01`):**
     - Đặt **`ReflectionMirror.prefab`** tại `(76, 25)`:
       - `Type = AutoRotating_Clockwise`
       - `Auto Rotation Speed = 35` *(độ/s; khi bật Bullet Time `0.1x` sẽ xoay cực chậm `3.5°/s` để căn bắn cực sướng!)*
     - Đặt **`EnergyPylon.prefab`** tại `(86, 25)` sau vách chắn (chỉ bắn trúng bằng cách nảy qua gương tự xoay lúc đúng góc).
   - **Khẩu Đại Bác Tiền Phòng Boss (`QA-CAN-01`):**
     - Đặt **`TravelCannon.prefab`** tại `(84, 20.5)`:
       - `Station Data` = **`Assets/Project/ScriptableObjects/Cannons/Cannon_LVL03_BossPrep.asset`**
       - `Current State` = **`Locked`**
       - Kiểm tra lại file `Cannon_LVL03_BossPrep.asset`: đảm bảo `sceneName = "LVL03_EyeOfTheTempest"`, `isHubBaseCannon = false`.
     - **Nối dây kích hoạt:** Kéo `TravelCannon` này vào mảng `Target Behaviours` của `EnergyPylon` ở `(86, 25)` (cùng với `SealGate` `GATE_LVL03_BOSS_DOOR` ở `(96, 20)`).
     - *Kết quả test ngay tại chỗ:* Bắn trúng `EnergyPylon` → mở cửa vào Boss **VÀ** gọi `TravelCannon.Activate()` → mở khóa cả `CANNON_LVL03_BossPrep` lẫn `CANNON_Hub_Base` (Luật Base)! Bấm `[F]` vào khẩu Đại Bác → hiện `CannonSelectUI` có đích **Cổ Thụ Ánh Sáng (Base)** + nút **Exit** → bay mượt về `AREA02_TheCradle_Hub` và bay ngược lên lại `LVL03`!
4. **Khu 4 — Đấu trường `WindCoreBoss` & Lối vòng về Hub (`X: 98 → 134`, `Y: 20`):**
   - Sân đấu rộng `28u × 14u`, có 2 bục `OneWayPlatform` 2 bên và 2 `ReflectionMirror` (`Steerable_Pedestal` hoặc `Fixed_45Deg`) đặt sẵn hai góc trên cao đấu trường để Huy nối vào `WindCoreBoss.arenaMirrors`.
   - Đặt sẵn 1 `WindZone.prefab` giữa sân (tắt mặc định hoặc để Huy nối vào `WindCoreBoss.bossVortex`).
   - Đặt Empty **`[SLOT_HUY]_WindCoreBoss`** tại `(114, 26, 0)`.
   - Phía bên phải đấu trường `(128, 20)` đặt `SealGate` (`GATE_LVL03_AFTER_BOSS`) và phía sau nó là **`Portal_LoopBackToHub`** (`ScenePortalTrigger` trỏ về `AREA02_TheCradle_Hub`, tạo thành vòng lặp Metroidvania hoàn chỉnh).
5. **Commit & bàn giao Scene `LVL03_EyeOfTheTempest.unity` cho Huy tối `20/12`!**

---

## 4.2 Nâng cấp `SaveManager.cs` đầy đủ 3 Save Slots + Mã hóa JSON (`M02.02`)

- **Mở và thay thế toàn bộ nội dung file:** `Assets/Project/Scripts/Core/SaveSystem/SaveManager.cs`
- **Tương thích ngược 100%:** Giữ nguyên toàn bộ hàm/event cũ (`SaveGame`, `LoadGame`, `TriggerAutosave`, `OnAutosaveTriggered`), tự đọc được cả file JSON cũ chưa mã hóa lẫn file đã mã hóa `COL1:...`, và bổ sung `GetSlotSummary`, `CreateNewSave`, `DeleteSlot`, `GetMostRecentValidSlot` cho `MainMenuUI`.

```csharp
using System;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CradleOfLight.Core.SaveSystem
{
    [Serializable]
    public struct SaveSlotSummary
    {
        public int slotIndex;
        public bool exists;
        public bool isCorrupted;
        public string gameMode;
        public string currentSceneName;
        public int lightShards;
        public int purifiedAreasCount;
        public int rescuedNPCsCount;
        public DateTime lastWriteLocal;
    }

    public class SaveManager : MonoBehaviour
    {
        public static SaveManager Instance { get; private set; }

        private const string EncryptedHeader = "COL1:";
        private const string ObfuscationKey = "CradleOfLight_Team3009_SaveKey";

        [Header("Save Configuration")]
        [SerializeField] private bool encryptSaveFiles = true;

        [Header("Runtime State")]
        [SerializeField] private GameSaveData currentData = new GameSaveData();

        private readonly WorldState worldState = new WorldState();
        private string savePath;

        public GameSaveData CurrentData => currentData;
        public WorldState WorldState => worldState;

        /// <summary>HUDController đăng ký sự kiện này để hiện icon đốm sáng xoay 1.5s.</summary>
        public event Action OnAutosaveTriggered;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
            savePath = Application.persistentDataPath;
            worldState.LoadFromSaveData(currentData);
        }

        public string GetSlotFilePath(int slotIndex)
        {
            int clamped = Mathf.Clamp(slotIndex, 1, 3);
            if (string.IsNullOrEmpty(savePath)) savePath = Application.persistentDataPath;
            return Path.Combine(savePath, $"save_slot_{clamped}.json");
        }

        public bool HasSaveFile(int slotIndex) => File.Exists(GetSlotFilePath(slotIndex));

        public GameSaveData CreateNewSave(int slotIndex, string gameMode = "Campaign", string startScene = "LVL01_AwakeningHollow")
        {
            int clamped = Mathf.Clamp(slotIndex, 1, 3);
            currentData = new GameSaveData
            {
                saveSlotIndex = clamped,
                gameMode = string.IsNullOrWhiteSpace(gameMode) ? "Campaign" : gameMode,
                currentSceneName = startScene,
                lastCheckpointPosition = Vector3.zero,
                currentHealth = 3,
                currentMaxMana = 100f,
                lightShardsCount = 0
            };

            worldState.LoadFromSaveData(currentData);
            WriteDataToDisk(currentData, clamped);
            return currentData;
        }

        public void SaveGame(int slotIndex)
        {
            int clamped = Mathf.Clamp(slotIndex, 1, 3);
            currentData.saveSlotIndex = clamped;

            string activeScene = SceneManager.GetActiveScene().name;
            if (!string.IsNullOrEmpty(activeScene) && !string.Equals(activeScene, "MainMenu", StringComparison.OrdinalIgnoreCase))
            {
                currentData.currentSceneName = activeScene;
            }

            worldState.WriteToSaveData(currentData);
            WriteDataToDisk(currentData, clamped);
        }

        public GameSaveData LoadGame(int slotIndex)
        {
            int clamped = Mathf.Clamp(slotIndex, 1, 3);
            string filePath = GetSlotFilePath(clamped);

            if (!File.Exists(filePath))
            {
                Debug.LogWarning($"[SaveManager] Slot {clamped} không tồn tại, tạo dữ liệu mới.");
                currentData = new GameSaveData { saveSlotIndex = clamped };
                worldState.LoadFromSaveData(currentData);
                return currentData;
            }

            GameSaveData loaded = ReadDataFromDisk(filePath, out bool corrupted);
            if (corrupted || loaded == null)
            {
                Debug.LogError($"[SaveManager] File save slot {clamped} bị hỏng định dạng!");
                return null;
            }

            loaded.saveSlotIndex = clamped;
            currentData = loaded;
            worldState.LoadFromSaveData(currentData);
            Debug.Log($"[SaveManager] Loaded slot {clamped} thành công (Scene: {currentData.currentSceneName}).");
            return currentData;
        }

        public void DeleteSlot(int slotIndex)
        {
            string filePath = GetSlotFilePath(slotIndex);
            if (File.Exists(filePath))
            {
                try
                {
                    File.Delete(filePath);
                    Debug.Log($"[SaveManager] Đã xóa save slot {slotIndex}.");
                }
                catch (Exception e)
                {
                    Debug.LogError($"[SaveManager] Lỗi xóa slot {slotIndex}: {e.Message}");
                }
            }
        }

        public SaveSlotSummary GetSlotSummary(int slotIndex)
        {
            int clamped = Mathf.Clamp(slotIndex, 1, 3);
            string filePath = GetSlotFilePath(clamped);

            SaveSlotSummary summary = new SaveSlotSummary
            {
                slotIndex = clamped,
                exists = File.Exists(filePath)
            };

            if (!summary.exists) return summary;

            summary.lastWriteLocal = File.GetLastWriteTime(filePath);
            GameSaveData data = ReadDataFromDisk(filePath, out bool corrupted);
            summary.isCorrupted = corrupted || data == null;

            if (!summary.isCorrupted)
            {
                summary.gameMode = string.IsNullOrEmpty(data.gameMode) ? "Campaign" : data.gameMode;
                summary.currentSceneName = data.currentSceneName;
                summary.lightShards = data.lightShardsCount;
                summary.purifiedAreasCount = data.purifiedAreaIDs != null ? data.purifiedAreaIDs.Count : 0;
                summary.rescuedNPCsCount = data.rescuedNPCIDs != null ? data.rescuedNPCIDs.Count : 0;
            }

            return summary;
        }

        /// <summary>Tìm slot hợp lệ được lưu gần nhất cho nút Continue ở MainMenuUI (trả -1 nếu trống).</summary>
        public int GetMostRecentValidSlot()
        {
            int bestSlot = -1;
            DateTime latestTime = DateTime.MinValue;

            for (int i = 1; i <= 3; i++)
            {
                SaveSlotSummary s = GetSlotSummary(i);
                if (s.exists && !s.isCorrupted && s.lastWriteLocal >= latestTime)
                {
                    latestTime = s.lastWriteLocal;
                    bestSlot = i;
                }
            }

            return bestSlot;
        }

        public void TriggerAutosave()
        {
            SaveGame(currentData.saveSlotIndex);
            OnAutosaveTriggered?.Invoke();
        }

        private void WriteDataToDisk(GameSaveData data, int slotIndex)
        {
            string filePath = GetSlotFilePath(slotIndex);
            try
            {
                string json = JsonUtility.ToJson(data, true);
                string payload = encryptSaveFiles ? EncryptPayload(json) : json;
                File.WriteAllText(filePath, payload, Encoding.UTF8);
                Debug.Log($"[SaveManager] Saved slot {slotIndex} -> {filePath}");
            }
            catch (Exception e)
            {
                Debug.LogError($"[SaveManager] Failed to save file: {e.Message}");
            }
        }

        private GameSaveData ReadDataFromDisk(string filePath, out bool isCorrupted)
        {
            isCorrupted = false;
            try
            {
                string raw = File.ReadAllText(filePath, Encoding.UTF8);
                if (string.IsNullOrWhiteSpace(raw))
                {
                    isCorrupted = true;
                    return null;
                }

                string json = raw.StartsWith(EncryptedHeader, StringComparison.Ordinal)
                    ? DecryptPayload(raw)
                    : raw;

                GameSaveData loaded = JsonUtility.FromJson<GameSaveData>(json);
                if (loaded == null)
                {
                    isCorrupted = true;
                    return null;
                }

                return loaded;
            }
            catch (Exception e)
            {
                Debug.LogError($"[SaveManager] Lỗi đọc/giải mã save file '{filePath}': {e.Message}");
                isCorrupted = true;
                return null;
            }
        }

        private static string EncryptPayload(string plainJson)
        {
            byte[] dataBytes = Encoding.UTF8.GetBytes(plainJson);
            byte[] keyBytes = Encoding.UTF8.GetBytes(ObfuscationKey);
            for (int i = 0; i < dataBytes.Length; i++)
            {
                dataBytes[i] = (byte)(dataBytes[i] ^ keyBytes[i % keyBytes.Length]);
            }
            return EncryptedHeader + Convert.ToBase64String(dataBytes);
        }

        private static string DecryptPayload(string encoded)
        {
            string base64 = encoded.Substring(EncryptedHeader.Length);
            byte[] dataBytes = Convert.FromBase64String(base64);
            byte[] keyBytes = Encoding.UTF8.GetBytes(ObfuscationKey);
            for (int i = 0; i < dataBytes.Length; i++)
            {
                dataBytes[i] = (byte)(dataBytes[i] ^ keyBytes[i % keyBytes.Length]);
            }
            return Encoding.UTF8.GetString(dataBytes);
        }
    }
}
```

## 4.3 Cập nhật `EditorBuildSettings` (`M00.05`)
Trong Unity Editor: **File → Build Profiles (hoặc Build Settings) → Scene List**:
- **Bỏ tick** mọi Scene trong `Assets/Project/Scenes/Prototypes/`.
- Sắp xếp đúng thứ tự **5 Scene chính** (Index `0` là Scene khởi chạy khi mở `.exe`):
  - `0`: `Assets/Project/Scenes/MainMenu.unity` *(thêm ngay khi dựng xong ở GĐ 3)*
  - `1`: `Assets/Project/Scenes/LVL01_AwakeningHollow.unity`
  - `2`: `Assets/Project/Scenes/AREA02_TheCradle_Hub.unity`
  - `3`: `Assets/Project/Scenes/LVL02_WhisperingCaverns.unity`
  - `4`: `Assets/Project/Scenes/LVL03_EyeOfTheTempest.unity`

---

# 5. GIAI ĐOẠN 3 — `MainMenuUI`, SCENE `MainMenu.unity` & HOÀN THIỆN AUDIO (21/12 – 22/12)

## 5.1 Code `MainMenuUI.cs` (`M08.04`)
- **Tạo file:** `Assets/Project/Scripts/UI/MainMenuUI.cs`
- Hỗ trợ đầy đủ: **Continue**, **New Game / Load Game (3 Save Slots + chọn Campaign/Survival + xóa slot)**, **Settings (Master/BGM/SFX/Mute/ScreenShake)**, **Codex (hiển thị danh sách Mảnh Ký Ức đã mở khóa từ `CodexManager`)**, **Credits**, **Quit**.

```csharp
using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using CradleOfLight.Core;
using CradleOfLight.Core.Audio;
using CradleOfLight.Core.SaveSystem;
using CradleOfLight.Upgrades;

namespace CradleOfLight.UI
{
    /// <summary>
    /// Màn hình chính của The Cradle of Light (Scene MainMenu.unity):
    /// Continue, New/Load Game (3 Save Slots + Mode Campaign/Survival), Settings, Codex, Credits, Quit.
    /// </summary>
    public class MainMenuUI : MonoBehaviour
    {
        [Serializable]
        public class SaveSlotRowUI
        {
            public int slotIndex = 1;
            public TextMeshProUGUI infoText;
            public Button playOrCreateButton;
            public TextMeshProUGUI playButtonLabel;
            public Button deleteButton;
        }

        [Header("Navigation Panels")]
        [SerializeField] private GameObject mainButtonsPanel;
        [SerializeField] private GameObject saveSlotsPanel;
        [SerializeField] private GameObject settingsPanel;
        [SerializeField] private GameObject codexPanel;
        [SerializeField] private GameObject creditsPanel;

        [Header("Main Buttons")]
        [SerializeField] private Button continueButton;
        [SerializeField] private TextMeshProUGUI continueSubLabel;

        [Header("Save Slots (3 Slots) & Mode")]
        [SerializeField] private SaveSlotRowUI[] slotRows = new SaveSlotRowUI[3];
        [SerializeField] private TMP_Dropdown gameModeDropdown; // Option 0: Campaign, Option 1: Survival
        [SerializeField] private string firstGameplayScene = "LVL01_AwakeningHollow";

        [Header("Settings Controls")]
        [SerializeField] private Slider masterVolumeSlider;
        [SerializeField] private Slider bgmVolumeSlider;
        [SerializeField] private Slider sfxVolumeSlider;
        [SerializeField] private Toggle muteMasterToggle;
        [SerializeField] private Toggle screenShakeToggle;

        [Header("Codex Panel")]
        [SerializeField] private TextMeshProUGUI codexContentText;

        [Header("Audio")]
        [SerializeField] private SoundData mainMenuBGM;
        [SerializeField] private SoundData buttonClickSFX;

        private string selectedNewGameMode = "Campaign";

        private void Start()
        {
            Time.timeScale = 1f;
            GameManager.Instance?.ChangeState(GameState.MainMenu);

            if (mainMenuBGM != null)
            {
                AudioManager.Instance?.PlayBGM(mainMenuBGM, 1.5f);
            }

            BindSlotButtons();
            LoadSettingsToUI();
            RefreshContinueButton();
            ShowPanel(mainButtonsPanel);
        }

        public void OnContinueClicked()
        {
            PlayClickSFX();
            if (SaveManager.Instance == null) return;

            int recentSlot = SaveManager.Instance.GetMostRecentValidSlot();
            if (recentSlot < 1) return;

            LoadSlotAndStartGame(recentSlot);
        }

        public void OnNewOrLoadGameClicked()
        {
            PlayClickSFX();
            RefreshSaveSlotsUI();
            ShowPanel(saveSlotsPanel);
        }

        public void OnSettingsClicked()
        {
            PlayClickSFX();
            LoadSettingsToUI();
            ShowPanel(settingsPanel);
        }

        public void OnCodexClicked()
        {
            PlayClickSFX();
            RefreshCodexUI();
            ShowPanel(codexPanel);
        }

        public void OnCreditsClicked()
        {
            PlayClickSFX();
            ShowPanel(creditsPanel);
        }

        public void OnBackToMainClicked()
        {
            PlayClickSFX();
            RefreshContinueButton();
            ShowPanel(mainButtonsPanel);
        }

        public void OnQuitClicked()
        {
            PlayClickSFX();
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        public void OnGameModeDropdownChanged(int index)
        {
            selectedNewGameMode = (index == 1) ? "Survival" : "Campaign";
        }

        public void OnNewGameSelected(int slotIndex, string mode)
        {
            if (SaveManager.Instance == null) return;

            SaveManager.Instance.CreateNewSave(slotIndex, mode, firstGameplayScene);
            UpgradeManager.Instance?.SyncFromSaveData();
            CodexManager.Instance?.SyncFromSaveData();

            StartSceneTransition(firstGameplayScene, useSavedCheckpoint: false, Vector3.zero);
        }

        public void OnMasterVolumeChanged(float value) => AudioManager.Instance?.SetMasterVolume(value);
        public void OnBGMVolumeChanged(float value) => AudioManager.Instance?.SetBGMVolume(value);
        public void OnSFXVolumeChanged(float value) => AudioManager.Instance?.SetSFXVolume(value);
        public void OnMuteMasterChanged(bool muted) => AudioManager.Instance?.SetMuted(muted);

        public void OnScreenShakeChanged(bool enabled)
        {
            PlayerPrefs.SetInt("Setting_ScreenShake", enabled ? 1 : 0);
            PlayerPrefs.Save();
        }

        private void BindSlotButtons()
        {
            if (slotRows == null) return;

            for (int i = 0; i < slotRows.Length; i++)
            {
                SaveSlotRowUI row = slotRows[i];
                if (row == null) continue;
                int slot = Mathf.Clamp(row.slotIndex, 1, 3);

                if (row.playOrCreateButton != null)
                {
                    row.playOrCreateButton.onClick.RemoveAllListeners();
                    row.playOrCreateButton.onClick.AddListener(() => OnSlotPrimaryClicked(slot));
                }

                if (row.deleteButton != null)
                {
                    row.deleteButton.onClick.RemoveAllListeners();
                    row.deleteButton.onClick.AddListener(() => OnSlotDeleteClicked(slot));
                }
            }
        }

        private void OnSlotPrimaryClicked(int slotIndex)
        {
            PlayClickSFX();
            if (SaveManager.Instance == null) return;

            SaveSlotSummary summary = SaveManager.Instance.GetSlotSummary(slotIndex);
            if (summary.exists && !summary.isCorrupted)
            {
                LoadSlotAndStartGame(slotIndex);
            }
            else
            {
                OnNewGameSelected(slotIndex, selectedNewGameMode);
            }
        }

        private void OnSlotDeleteClicked(int slotIndex)
        {
            PlayClickSFX();
            SaveManager.Instance?.DeleteSlot(slotIndex);
            RefreshSaveSlotsUI();
            RefreshContinueButton();
        }

        private void LoadSlotAndStartGame(int slotIndex)
        {
            GameSaveData data = SaveManager.Instance.LoadGame(slotIndex);
            if (data == null) return;

            UpgradeManager.Instance?.SyncFromSaveData();
            CodexManager.Instance?.SyncFromSaveData();

            string targetScene = string.IsNullOrEmpty(data.currentSceneName) ? firstGameplayScene : data.currentSceneName;
            bool hasCheckpointPos = data.lastCheckpointPosition.sqrMagnitude > 0.01f;
            StartSceneTransition(targetScene, hasCheckpointPos, data.lastCheckpointPosition);
        }

        private void StartSceneTransition(string sceneName, bool useSavedCheckpoint, Vector3 spawnPos)
        {
            if (!Application.CanStreamedLevelBeLoaded(sceneName))
            {
                Debug.LogError($"[MainMenuUI] Scene '{sceneName}' chưa được thêm vào Build Settings!");
                return;
            }

            if (GameManager.Instance != null)
            {
                if (useSavedCheckpoint)
                {
                    GameManager.Instance.LoadSceneWithFade(sceneName, spawnPos, 1);
                }
                else
                {
                    GameManager.Instance.ChangeState(GameState.Gameplay);
                    GameManager.Instance.LoadScene(sceneName);
                }
            }
            else
            {
                UnityEngine.SceneManagement.SceneManager.LoadScene(sceneName);
            }
        }

        private void RefreshContinueButton()
        {
            int recentSlot = SaveManager.Instance != null ? SaveManager.Instance.GetMostRecentValidSlot() : -1;
            bool canContinue = recentSlot >= 1;

            if (continueButton != null) continueButton.interactable = canContinue;
            if (continueSubLabel != null)
            {
                if (canContinue)
                {
                    SaveSlotSummary s = SaveManager.Instance.GetSlotSummary(recentSlot);
                    continueSubLabel.text = $"Slot {recentSlot} • {s.gameMode} • {FormatSceneLabel(s.currentSceneName)}";
                }
                else
                {
                    continueSubLabel.text = "Chưa có dữ liệu lưu";
                }
            }
        }

        private void RefreshSaveSlotsUI()
        {
            if (SaveManager.Instance == null || slotRows == null) return;

            for (int i = 0; i < slotRows.Length; i++)
            {
                SaveSlotRowUI row = slotRows[i];
                if (row == null) continue;

                SaveSlotSummary s = SaveManager.Instance.GetSlotSummary(row.slotIndex);
                if (!s.exists)
                {
                    if (row.infoText != null) row.infoText.text = $"Slot {row.slotIndex} — [Trống]";
                    if (row.playButtonLabel != null) row.playButtonLabel.text = "Tạo Mới";
                    if (row.deleteButton != null) row.deleteButton.gameObject.SetActive(false);
                }
                else if (s.isCorrupted)
                {
                    if (row.infoText != null) row.infoText.text = $"Slot {row.slotIndex} — [File lỗi - Bấm để tạo mới]";
                    if (row.playButtonLabel != null) row.playButtonLabel.text = "Ghi Đè";
                    if (row.deleteButton != null) row.deleteButton.gameObject.SetActive(true);
                }
                else
                {
                    if (row.infoText != null)
                    {
                        row.infoText.text = $"Slot {row.slotIndex} ({s.gameMode}) | {FormatSceneLabel(s.currentSceneName)} | {s.lightShards} LS | Đã thanh tẩy: {s.purifiedAreasCount}";
                    }
                    if (row.playButtonLabel != null) row.playButtonLabel.text = "Tiếp Tục";
                    if (row.deleteButton != null) row.deleteButton.gameObject.SetActive(true);
                }
            }
        }

        private void RefreshCodexUI()
        {
            if (codexContentText == null) return;

            if (CodexManager.Instance == null || CodexManager.Instance.AllFragments.Count == 0)
            {
                codexContentText.text = "Chưa có dữ liệu Thư viện Ký Ức.";
                return;
            }

            // Nạp tạm slot mới nhất nếu người chơi vào Codex ngay từ Main Menu
            if (SaveManager.Instance != null)
            {
                int recent = SaveManager.Instance.GetMostRecentValidSlot();
                if (recent >= 1)
                {
                    SaveManager.Instance.LoadGame(recent);
                    CodexManager.Instance.SyncFromSaveData();
                }
            }

            System.Text.StringBuilder sb = new System.Text.StringBuilder();
            IReadOnlyList<MemoryFragmentSO> all = CodexManager.Instance.AllFragments;

            for (int i = 0; i < all.Count; i++)
            {
                MemoryFragmentSO frag = all[i];
                if (frag == null) continue;

                bool unlocked = CodexManager.Instance.IsUnlocked(frag.fragmentID);
                if (unlocked)
                {
                    sb.AppendLine($"<b>{frag.title}</b> <i>({frag.areaName})</i>");
                    sb.AppendLine(frag.loreContent);
                }
                else
                {
                    sb.AppendLine($"<b>Mảnh Ký Ức #{frag.fragmentID:00}</b> — <i>[Chưa khám phá]</i>");
                }
                sb.AppendLine();
            }

            codexContentText.text = sb.ToString();
        }

        private void ShowPanel(GameObject target)
        {
            if (mainButtonsPanel != null) mainButtonsPanel.SetActive(target == mainButtonsPanel);
            if (saveSlotsPanel != null) saveSlotsPanel.SetActive(target == saveSlotsPanel);
            if (settingsPanel != null) settingsPanel.SetActive(target == settingsPanel);
            if (codexPanel != null) codexPanel.SetActive(target == codexPanel);
            if (creditsPanel != null) creditsPanel.SetActive(target == creditsPanel);
        }

        private void LoadSettingsToUI()
        {
            if (masterVolumeSlider != null) masterVolumeSlider.SetValueWithoutNotify(PlayerPrefs.GetFloat("Audio_Master", 1f));
            if (bgmVolumeSlider != null) bgmVolumeSlider.SetValueWithoutNotify(PlayerPrefs.GetFloat("Audio_BGM", 0.8f));
            if (sfxVolumeSlider != null) sfxVolumeSlider.SetValueWithoutNotify(PlayerPrefs.GetFloat("Audio_SFX", 1f));
            if (muteMasterToggle != null) muteMasterToggle.SetIsOnWithoutNotify(PlayerPrefs.GetInt("Audio_Muted", 0) == 1);
            if (screenShakeToggle != null) screenShakeToggle.SetIsOnWithoutNotify(PlayerPrefs.GetInt("Setting_ScreenShake", 1) == 1);
        }

        private void PlayClickSFX()
        {
            AudioManager.Instance?.PlaySFX(buttonClickSFX);
        }

        private static string FormatSceneLabel(string sceneName)
        {
            return sceneName switch
            {
                "LVL01_AwakeningHollow" => "Hang Tỉnh Thức (LVL-01)",
                "AREA02_TheCradle_Hub" => "Cội Nguồn Ánh Sáng (Hub)",
                "LVL02_WhisperingCaverns" => "Hẻm Núi Thì Thầm (LVL-02)",
                "LVL03_EyeOfTheTempest" => "Đỉnh Gió Gầm (LVL-03)",
                _ => sceneName
            };
        }
    }
}
```

## 5.2 Cách dựng Scene `Assets/Project/Scenes/MainMenu.unity`
1. Tạo Scene mới: `File → New Scene → Basic 2D (URP)` → lưu tại **`Assets/Project/Scenes/MainMenu.unity`**.
2. Thả Prefab **`Assets/Project/Prefabs/Core/GameManager.prefab`** vào Scene (để `SaveManager`, `AudioManager`, `UpgradeManager`, `CodexManager`, `CannonNetworkManager` tồn tại từ lúc khởi chạy game!).
3. Tạo **`MainMenuCanvas`** (`Canvas` Screen Space - Overlay, `CanvasScaler` Scale With Screen Size **`1920 × 1080`**, `Match = 0.5` để hiển thị chuẩn ở cả `1280×720` và `1920×1080`), gắn script **`MainMenuUI`**.
4. Tạo 5 Panel con bên trong `MainMenuCanvas` (mặc định chỉ bật `MainButtonsPanel`):
   - **`MainButtonsPanel`:** Tiêu đề *THE CRADLE OF LIGHT* + 6 nút TMP (`Continue`, `Play / Save Slots`, `Settings`, `Codex`, `Credits`, `Quit`) nối `OnClick()` tới đúng các hàm `OnContinueClicked`, `OnNewOrLoadGameClicked`, `OnSettingsClicked`, `OnCodexClicked`, `OnCreditsClicked`, `OnQuitClicked`.
   - **`SaveSlotsPanel`:** Dropdown `GameMode` (`Campaign`, `Survival`) + 3 hàng `Slot1..3` (mỗi hàng gồm `InfoText`, nút `Play/Create`, nút `Delete`) + nút `Back`. Kéo từng ô vào mảng `Slot Rows` (Size = `3`, `Slot Index = 1, 2, 3`).
   - **`SettingsPanel`:** Copy nguyên cụm Slider/Toggle từ `PauseMenuCanvas.prefab` (Master, BGM, SFX, Mute Master, Screen Shake) + nút `Back`, nối sự kiện `OnValueChanged` về `MainMenuUI`.
   - **`CodexPanel`:** `ScrollView` chứa `CodexContentText` (`TextMeshProUGUI`) + nút `Back`.
   - **`CreditsPanel`:** Text ghi tên nhóm: *Team 3009 — Dương Gia Huy (23127052) & Nguyễn Hiếu Thuận (23127125)* + nút `Back`.
5. Kiểm tra luôn `PauseMenuUI.cs` → nút **Return to Main Menu** (đã trỏ sẵn `mainMenuSceneName = "MainMenu"`): khi vào game bấm `Esc → Return to Main Menu → Confirm` sẽ quay về `MainMenu.unity` mượt mà!

## 5.3 Hoàn thiện Audio còn thiếu (`M09.06`)
Tìm các clip CC0 miễn phí trên **Pixabay / OpenGameArt / Kenney**, thả vào `Assets/Project/Audio/` và tạo `SoundData` tương ứng trong `Assets/Project/ScriptableObjects/Audio/`:

| Loại | Tên file `SoundData` cần bổ sung | Gắn vào đâu |
| :--- | :--- | :--- |
| **BGM** | `BGM_MainMenu.asset` *(nhạc piano/ambient nhẹ)* | `MainMenuUI.mainMenuBGM` |
| **BGM** | `BGM_WindPurified.asset` *(dây + sáo tươi sáng, fade 2.0s)* | Gọi `AudioManager.Instance.PlayBGM(...)` khi hạ `WindCoreBoss` / vào Hub đã hồi sinh |
| **BGM** | `BGM_WindBoss.asset` *(nhạc dồn dập đấu trùm)* | Đấu trường `WindCoreBoss` (`LVL-03`) |
| **SFX** | `SFX_CannonCharge.asset`, `SFX_CannonFire.asset`, `SFX_CannonLand.asset` | `TravelCannon.prefab` (`chargeSFX`, `fireSFX`, `landingSFX`) |
| **SFX** | `SFX_ForgeHammer.asset` *(tiếng búa rèn 2D spatial)* | `BoranNPC` / `UpgradeManager.purchaseSuccessSFX` |
| **SFX** | `SFX_EnemyCharge.asset`, `SFX_SlimeTelegraph.asset`, `SFX_WeaverDrop.asset` | 3 Prefab quái mới (`ShadowCrawler`, `ShadowSlime`, `ShadowWeaver`) |
| **Dọn dẹp** | Di chuyển các clip đang dùng thật từ `Assets/Project/Audio/Testing/` ra `Assets/Project/Audio/` *(tránh phá GUID: **kéo thả trực tiếp bên trong cửa sổ Project của Unity Editor**, không di chuyển bằng Windows Explorer!)* | — |

---

# 6. GIAI ĐOẠN 4 — DỌN CỜ DEMO 16/12, NGHIỆM THU 7 TEST CASE QA & BUILD `.exe` (23/12 – 24/12)

## 6.1 Checklist Dọn Cờ Tạm của Bản Demo 16/12 (BẮT BUỘC LÀM TRƯỚC KHI BUILD!)
- [ ] **Tắt mở khóa Lò rèn sẵn:**
  1. Trong `Assets/Project/Scripts/NPC/BoranNPC.cs` (dòng 25): đổi `demoUnlockForge = true;` → **`false;`**.
  2. Mở `Assets/Project/Scenes/AREA02_TheCradle_Hub.unity`, chọn `BoranNPC` (ở khu Lò rèn) và đảm bảo ô **`Demo Unlock Forge` đã BỎ TICK (`false`)** trên Inspector!
- [ ] **Gỡ khẩu Đại Bác Test ở Hub:**
  - Trong `AREA02_TheCradle_Hub.unity`: xóa/tắt khẩu dùng `Cannon_Hub_Test.asset`, chỉ giữ lại duy nhất 1 khẩu Base gắn **`Cannon_Hub_Base.asset`** (`Current State = Locked`).
  - Trong `GameManager.prefab` → `CannonNetworkManager.allStations`: chỉ giữ 2 trạm chính (`Cannon_Hub_Base`, `Cannon_LVL03_BossPrep`), xóa `Cannon_Hub_Test`.
- [ ] **Kiểm tra không còn Debug/Prototype lọt vào bản Build:**
  - Đảm bảo không có object nào gắn `GreyboxPlaytestHelper` trong 5 Scene chính.
  - Kiểm tra `EditorBuildSettings`: chỉ tick 5 Scene chính (`MainMenu` ở index `0`), bỏ tick toàn bộ `Prototypes/`.

## 6.2 Checklist Nghiệm thu Kỹ thuật (7 Test Case bắt buộc trước khi nộp)
- [ ] **`QA-PHY-01` (Quang học):** Bắn đạn vào 2 gương song song → nảy đúng **3 lần**, lần chạm thứ **4** tự nổ AOE `1.5u` và biến mất. Test thêm bắn đạn xuyên `WindZone` ở `LVL-02` → thấy rõ đường đạn uốn cong!
- [ ] **`QA-MEC-01` (Launch & Air Dash & Combat):** Chuột phải trên không bị chặn + tiếng *buzz*; bị trúng đòn khi đang Hold Bullet Time → ngắt ngắm không trừ 20 Mana; Air Dash chỉ dùng 1 lần/nhảy và reset khi chạm đất.
- [ ] **`QA-ENV-01` (Hoa Soi Sáng):** Bắn `RadiantBloom` → sáng toàn phòng `8.0s` (`1s` tăng, `5s` cực đại, `2s` mờ héo xám) → chờ đúng **`60.0s`** hồi về `Ready`.
- [ ] **`QA-CAN-01` (Đại Bác Dịch Chuyển):**
  - Trước khi mở khẩu `LVL-03`: bấm `[F]` khẩu Base ở Hub → hiện `"Tạm chưa mở khóa"`.
  - Sau khi giải đố Gương Tự Động Xoay mở khẩu `LVL-03`: cả 2 khẩu chuyển `Unlocked_Active`, bấm `[F]` hiện `CannonSelectUI` có điểm đến + nút `Exit`; chọn bay chạy đủ xoay nòng → hút Tinh linh → tụ lực → bắn vút khỏi màn hình → chuyển cảnh → đáp từ trên trời xuống `landingPoint`.
- [ ] **`QA-QST-01` (NPC Chức năng vs NPC Sự kiện):**
  - Trước khi cứu Boran: bấm `[F]` Lò rèn ở Hub → hiện thông báo khóa gợi ý tìm Boran ở `LVL-02`.
  - Bỏ qua Boran ở `LVL-02` sang `LVL-03` rồi quay lại → Boran vẫn ở trong lồng cứu được; cứu xong quay về Hub thấy Lò rèn cháy lửa và mua được đủ 8 nâng cấp.
  - Bỏ qua `EventNPC` Phòng 4 `LVL-01` đi sang Phòng 5 → chuyển `Missed`.
- [ ] **`QA-UX-01` (Đa độ phân giải):** Kiểm tra toàn bộ UI (`MainMenu`, `HUD`, `Dialogue`, `ForgeShop`, `CannonSelect`, `PauseMenu`) hiển thị rõ nét, không tràn/chồng chữ ở cả **`1280×720`** và **`1920×1080`**.
- [ ] **`QA-UX-02` (Mute Audio):** Tích `Mute Master` trong Settings → vẫn nhận biết rõ ràng mọi trạng thái qua hình ảnh (telegraph nén thân của `ShadowSlime`, chớp vỡ khiên, vệt gió ngang vs cột gió xanh ngọc, viền trắng White Outline).

## 6.3 Đóng gói Build `.exe` Windows (`24/12`)
1. `File → Build Profiles → Windows` (x86_64), bỏ tích `Development Build` cho bản nộp cuối.
2. `Player Settings`:
   - `Product Name`: `The Cradle of Light`
   - `Company Name`: `Team 3009`
   - `Fullscreen Mode`: `Fullscreen Window` (hoặc hỗ trợ cả `1920×1080` / `1280×720`).
3. Build ra thư mục **bên ngoài repo** (VD: `C:\Builds\TheCradleOfLight_v1.0\`) để không đẩy file `.exe` nặng lên Git.
4. Chạy file `.exe` độc lập ngoài Unity Editor, chơi thử trọn tuyến `MainMenu → LVL-01 → Hub → LVL-02 → LVL-03 → Boss`, kiểm tra Save/Load thoát game vào lại 3 Slot, đảm bảo **60FPS ổn định, 0 crash, 0 soft-lock**.
5. Merge bản chốt vào nhánh `main` và gắn tag `v1.0-defense`.

---

# 7. PHỤ LỤC (LÀM SAU CÙNG) — BẢN ĐỒ TỔNG METROIDVANIA (`MapUI`)

> **Chỉ làm phần này sau khi đã hoàn thành sạch Giai đoạn 1 → 4.** Toàn bộ dữ liệu `WorldState.exploredRoomIDs` và input `Tab`/`M` (`ToggleMap`) đã sẵn sàng trong repo nên chỉ mất ~2–3 tiếng để gắn thêm.

### Bước 1 — Ghi nhận phòng hiện tại trong `Assets/Project/Scripts/Core/RoomController.cs`
Thêm 1 dòng static property vào đầu class `RoomController`:
```csharp
public static string CurrentRoomID { get; private set; }
```
Và gán trong `OnPlayerEnterRoom()`:
```csharp
CurrentRoomID = roomID;
```

### Bước 2 — Tạo `Assets/Project/Scripts/UI/MapRoomNode.cs`
```csharp
using UnityEngine;
using UnityEngine.UI;
using CradleOfLight.Core;
using CradleOfLight.Core.SaveSystem;

namespace CradleOfLight.UI
{
    /// <summary>
    /// Gắn lên mỗi ô phòng (UI Image) trong MapCanvas để tự bật/tắt theo Fog of War & marker.
    /// </summary>
    public class MapRoomNode : MonoBehaviour
    {
        [Header("Room Mapping (Khớp 100% với RoomController.roomID)")]
        [SerializeField] private string roomID = "LVL01_Room1";
        [SerializeField] private bool alwaysVisible = false; // Bật true cho Hub nếu muốn luôn hiện sau khi tới

        [Header("Visuals")]
        [SerializeField] private Image roomBoxImage;
        [SerializeField] private Color exploredColor = new Color(0.25f, 0.55f, 0.65f, 0.9f);
        [SerializeField] private Color currentRoomColor = new Color(1f, 0.85f, 0.35f, 1f);
        [SerializeField] private GameObject playerDotMarker;

        [Header("Optional World Markers")]
        [SerializeField] private string linkedCannonID = "";
        [SerializeField] private GameObject cannonIcon;
        [SerializeField] private string linkedNPCID = "";
        [SerializeField] private GameObject npcQuestionMarker;

        public void Refresh(WorldState worldState, GameSaveData saveData)
        {
            bool explored = alwaysVisible || (worldState != null && worldState.IsRoomExplored(roomID));
            gameObject.SetActive(explored);
            if (!explored) return;

            bool isCurrent = !string.IsNullOrEmpty(RoomController.CurrentRoomID) &&
                             RoomController.CurrentRoomID == roomID;

            if (roomBoxImage != null)
            {
                roomBoxImage.color = isCurrent ? currentRoomColor : exploredColor;
            }

            if (playerDotMarker != null)
            {
                playerDotMarker.SetActive(isCurrent);
            }

            if (cannonIcon != null)
            {
                bool cannonOpen = !string.IsNullOrEmpty(linkedCannonID) &&
                                  worldState != null &&
                                  worldState.IsCannonUnlocked(linkedCannonID);
                cannonIcon.SetActive(cannonOpen);
            }

            if (npcQuestionMarker != null)
            {
                bool npcAlreadyRescued = !string.IsNullOrEmpty(linkedNPCID) &&
                                         saveData != null &&
                                         saveData.rescuedNPCIDs != null &&
                                         saveData.rescuedNPCIDs.Contains(linkedNPCID);
                npcQuestionMarker.SetActive(!npcAlreadyRescued);
            }
        }
    }
}
```

### Bước 3 — Tạo `Assets/Project/Scripts/UI/MapUI.cs`
```csharp
using UnityEngine;
using UnityEngine.InputSystem;
using CradleOfLight.Core;
using CradleOfLight.Core.SaveSystem;
using CradleOfLight.Player;

namespace CradleOfLight.UI
{
    /// <summary>
    /// Bản đồ toàn vùng đã khám phá kiểu Metroidvania (Bật/tắt bằng phím Tab hoặc M).
    /// </summary>
    public class MapUI : MonoBehaviour
    {
        public static MapUI Instance { get; private set; }

        [Header("UI References")]
        [SerializeField] private GameObject mapPanel;
        [SerializeField] private MapRoomNode[] roomNodes;

        private bool isOpen = false;
        private bool lockedPlayerControl = false;
        private PlayerController cachedPlayer;

        public bool IsOpen => isOpen;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            if (mapPanel != null) mapPanel.SetActive(false);
            if (roomNodes == null || roomNodes.Length == 0)
            {
                roomNodes = GetComponentsInChildren<MapRoomNode>(true);
            }
        }

        private void Update()
        {
            if (Keyboard.current == null) return;

            bool togglePressed = Keyboard.current.tabKey.wasPressedThisFrame || Keyboard.current.mKey.wasPressedThisFrame;
            if (togglePressed)
            {
                if (!isOpen && !CanOpenMap()) return;
                ToggleMap(!isOpen);
            }
            else if (isOpen && Keyboard.current.escapeKey.wasPressedThisFrame)
            {
                ToggleMap(false);
            }
        }

        public void ToggleMap(bool show)
        {
            isOpen = show;
            if (mapPanel != null) mapPanel.SetActive(isOpen);

            if (isOpen)
            {
                RefreshExploredRooms(SaveManager.Instance?.WorldState);
                LockPlayerControl(true);
            }
            else
            {
                LockPlayerControl(false);
            }
        }

        public void RefreshExploredRooms(WorldState worldState)
        {
            GameSaveData data = SaveManager.Instance != null ? SaveManager.Instance.CurrentData : null;
            if (roomNodes == null) return;

            for (int i = 0; i < roomNodes.Length; i++)
            {
                if (roomNodes[i] != null)
                {
                    roomNodes[i].Refresh(worldState, data);
                }
            }
        }

        private bool CanOpenMap()
        {
            if (GameManager.Instance != null)
            {
                var st = GameManager.Instance.CurrentState;
                if (st != GameState.Gameplay) return false;
            }
            if (DialogueUI.Instance != null && DialogueUI.Instance.IsShowingDialogue) return false;
            if (ForgeShopUI.Instance != null && ForgeShopUI.Instance.IsOpen) return false;
            if (CannonSelectUI.Instance != null && CannonSelectUI.Instance.IsOpen) return false;
            return true;
        }

        private void LockPlayerControl(bool locked)
        {
            if (cachedPlayer == null) cachedPlayer = FindAnyObjectByType<PlayerController>();
            if (cachedPlayer == null) return;

            if (locked && cachedPlayer.IsControlEnabled)
            {
                cachedPlayer.SetControlEnabled(false);
                lockedPlayerControl = true;
            }
            else if (!locked && lockedPlayerControl)
            {
                cachedPlayer.SetControlEnabled(true);
                lockedPlayerControl = false;
            }
        }
    }
}
```

### Bước 4 — Dựng `Assets/Project/Prefabs/UI/MapCanvas.prefab`
1. Tạo Canvas `MapCanvas` (`Screen Space - Overlay`, `Scale With Screen Size 1920×1080`), gắn script `MapUI`.
2. Tạo Panel nền tối `MapPanel` (alpha `0.85`), bên trong xếp tay ~14 ô `Image` đại diện cho các phòng:
   - `LVL01_Room1` .. `LVL01_Room5`
   - `AREA02_Hub` *(gắn `Linked Cannon ID = "CANNON_Hub_Base"`)*
   - `LVL02_Room1`, `LVL02_Room2`, `LVL02_Room3_Boran` *(gắn `Linked NPC ID = "NPC_Boran"`)*, `LVL02_Room4`
   - `LVL03_Room1`, `LVL03_Room2`, `LVL03_Room3_Cannon` *(gắn `Linked Cannon ID = "CANNON_LVL03_BossPrep"`)*, `LVL03_Room4_Boss`
3. Gắn `MapRoomNode` lên từng ô, nhập đúng `Room ID` trùng với `RoomController.roomID` trong các Scene → lưu thành `MapCanvas.prefab` và thả vào 4 Scene gameplay.
4. *(Chống mở đè Pause khi đóng Map bằng `Esc`):* Mở `Assets/Project/Scripts/UI/PauseMenuUI.cs`, trong `Update()` ngay dưới dòng kiểm tra `CannonSelectUI.Instance.IsOpen`, thêm 1 dòng:
```csharp
if (MapUI.Instance != null && MapUI.Instance.IsOpen) return;
```


---

# 8. CONVERSATION HANDOFF — `conversation_in_17122026`

> **Mục đích:** Tóm tắt ngữ cảnh phiên làm việc ngày `17/12/2026` (Thuận làm việc trên máy net, nhánh `ruby`) để phiên chat ngày mai (`18/12/2026`) nắm bắt ngay 100% hiện trạng mà không cần rà soát lại từ đầu.

## 8.1 Những gì đã hoàn thành trong ngày `17/12/2026`
1. **Kiểm kê toàn bộ repo & lập kế hoạch chốt cuối (`planing_final_for_thuan.md`):**
   - Xác nhận phân công: `MainMenuUI.cs` + `MainMenu.unity` là của Thuận (đưa vào GĐ 3); `MapUI` (bản đồ toàn map bấm `Tab`/`M`, bỏ minimap theo ý kiến thầy) để ở Phụ lục làm sau cùng.
   - Bỏ cách dựng Greybox rời, chuẩn hóa dựng `LVL02` & `LVL03` trực tiếp bằng cách Duplicate `AREA02_TheCradle_Hub.unity` (`CORE_and_UI`, `PLAYER_SPAWN`, `ROOMS_and_PUZZLES`, `ParallaxBackground`, `Grid` với 3 Tilemap).
2. **Hoàn tất 100% Giai đoạn 0 — Commit `a07c71c`:**
   - Phát hiện và vá lỗi ngầm Unity 2D khiến `WindZone` không làm lệch đạn (gắn `Rigidbody2D` `Body Type = Kinematic` vào `WindZone.prefab`), tách biến `projectileDeflectForce` độc lập trong `WindZone.cs`, thêm `windParticles.Clear()` khi đảo chiều.
   - Tạo Prefab Variant `Assets/Project/Prefabs/Environment/WindZone_Updraft.prefab` (`Updraft_Vertical`, `Wind Vector = (0, 1)`, `Wind Force = 12`, particle xanh ngọc).
3. **Hoàn tất 100% Giai đoạn 1.1 & 1.2 — Commit `35d27cf`:**
   - Code + Prefab 3 quái mới: `ShadowCrawler`, `ShadowSlime`, `ShadowWeaver` (`Assets/Project/Scripts/Enemies/AI/` & `Assets/Project/Prefabs/Enemies/`).
   - Fix lỗi **Compound Collider** trên `ShadowWeaver` (kiểm tra `bodyCollider.IsTouching(other)` để không bị trừ máu khi chạm `CeilingSensor`, tắt `ceilingSensor` khi rơi) và bổ sung trạng thái `Retracting` (**tự thu dây leo lên trần sau `5.0s` không detect thấy Player**).
   - Code + Asset + Prefab cụm Lore/Codex: `MemoryFragmentSO.cs`, `CodexManager.cs` (gắn vào `GameManager.prefab`), `LoreStele.cs`, `Fragment_01.asset`, `Fragment_02.asset`, `LoreStele.prefab`.
4. **Hoàn tất Phòng 1 của `LVL02_WhisperingCaverns.unity` (`Room_LVL02_01_WindIntro`) + thêm vào `EditorBuildSettings.asset`:**
   - Đã chạy mô phỏng quỹ đạo đạn qua `WindZone` & `ReflectionMirror` thực tế: hạ `ReflectionMirror` xuống `(19, 8.8)`, `EnergyPylon` tại `(29.3, 9.7)` xoay `Z = 90°` (hitbox `(28.5, 9.7)`), và xây thêm gờ đá nhô ra `X: 27..32, Y: 6..7` để chặn hoàn toàn việc bắn thẳng bỏ qua gương.
   - Toàn bộ thông số Phòng 1 thực tế đã được ghi lại ở mục `3.3` và các Phòng 2, 3, 4 đã được căn chỉnh nối tiếp sát từ **`X = 33`** (cùng quy ước `Room_*` Transform `(0, 0, 0)` + `BoxCollider2D.Offset`, trần `Y = 10..12`, sàn `Y = -6..-1`).

## 8.2 Việc cần làm ngay đầu buổi ngày mai (`18/12/2026`)
1. Tiếp tục mở `Assets/Project/Scenes/LVL02_WhisperingCaverns.unity` và dựng nốt **Phòng 2 (`X: 33..74`), Phòng 3 — Nhánh Boran + Lore `#01` (`X: 53..94, Y: 11..21`), và Phòng 4 (`X: 75..114`)** theo đúng bảng tọa độ đã đồng bộ ở mục `3.3`.
2. Trên `AREA02_TheCradle_Hub.unity`, cập nhật `Portal_To_LVL02` → `Target Spawn Position = (0, 1, 0)` *(hoặc `(2, 1, 0)` khớp `PlayerSpawnPoint` của `LVL02`)* và test đi qua lại 2 chiều Hub ↔ LVL-02.
3. Playtest trọn vẹn 4 phòng `LVL-02` (đạn cong gió, Launch qua vực 6 tile, `ShadowCrawler`, `ShadowSlime`, giải cứu `BoranNPC` trong `ShadowCage`, đọc `LoreStele #01`, mở cửa tắt 2 chiều), commit và **bàn giao Scene `LVL02_WhisperingCaverns.unity` cho Huy làm Art Pass tối `18/12`**.
4. Nếu còn thời gian trong ngày `18/12` → chuyển sang **Giai đoạn 2** (dựng `LVL03_EyeOfTheTempest.unity` & nâng cấp `SaveManager.cs` 3 Slots).

## 8.3 Prompt mẫu để mở phiên chat mới ngày mai (`18/12/2026`)
Copy-paste đoạn này vào đầu cuộc trò chuyện mới để AI nắm ngữ cảnh ngay lập tức:

> Hãy đọc mục `8. CONVERSATION HANDOFF — conversation_in_17122026` và mục `3.3` trong `@[Assets/GDD/planing_final_for_thuan.md]` để nắm toàn bộ hiện trạng nhánh `ruby` của Thuận sau ngày `17/12/2026`. Hôm nay (`18/12`) tôi muốn tiếp tục dựng nốt Phòng 2, 3, 4 của `LVL02_WhisperingCaverns.unity` (và chuyển tiếp Giai đoạn 2 nếu kịp). Hãy hỗ trợ tôi từng bước nhé!

---

# 9. CONVERSATION HANDOFF — `conversation_in_18122026`

> **Mục đích:** Tóm tắt đầy đủ phiên làm việc ngày `18/12/2026` (nhánh `ruby`) để khi Thuận chuyển sang thiết bị mới / mở phiên chat mới có thể bắt tay ngay vào **Giai đoạn 2 (`LVL03_EyeOfTheTempest.unity` & `SaveManager` 3 Slots)** liền mạch mà không phải rà soát lại.

## 9.1 Những gì đã hoàn thành trong ngày `18/12/2026` (Hoàn tất 100% Giai đoạn 1)
1. **Hoàn thiện trọn vẹn 4 phòng của `Assets/Project/Scenes/LVL02_WhisperingCaverns.unity` (`M10.03`):**
   - **Phòng 1 (`Room_LVL02_01_WindIntro`):** Bổ sung `RadiantBloom` nối `Room1_BloomLight` (`Dark Intensity = 0`) hỗ trợ chiếu sáng giải đố gương-gió.
   - **Phòng 2 (`Room_LVL02_02_LaunchChasm`):** Dựng đủ 2 hố `DarkAbyss` (kéo rộng cả `Visuals` Tiled + `BoxCollider2D`), 3 `RespawnPoint`, `ShadowCrawler`, `ShadowSlime`, `ShadowSpitter`, `WindZone`, `LightShardPickup`, `RadiantBloom → Room2_BloomLight`.
   - **Phòng 3 (`Room_LVL02_03_BoranBranch`):**
     - Dựng tường chống cheese Launch (`X: 65..66, Y: 15..22`), chạy mô phỏng quỹ đạo đạn để đặt `ReflectionMirror` tại `(73.0, 16.5)` (`Current Angle = 135°` → vặn 1 lần thành `180°`, `WindZone` `Projectile Deflect Force = 1.2`, cửa sổ bắn rộng `4.5°`).
     - Gắn `BoranNPC` (`isForgeStation = false`, `demoUnlockForge = false`, `State = Trapped`), `ShadowCage` (`jailedNPC = BoranNPC`, `onBreakTargets = [WindZone]`), `LoreStele` (`Fragment_01`), `RadiantBloom → Room3_BloomLight`, `DarkSpikes` khớp collider `Size X = 4.0`, `EnergyPylon → SealGate (GATE_LVL02_BORAN_SHORTCUT) + Room3`.
   - **Phòng 4 (`Room_LVL02_04_ExitTempest`):**
     - Nâng cấp thành câu đố gió ép xuống (`WindZone` `Updraft_Vertical`, `Wind Vector = (0, -1)`, `Wind Force = 10`) trên bãi `DarkSpikes` (`Size X = 8.45`); bắn `EnergyPylon` qua gương để mở `SealGate_midroom4` (`GATE_LVL02_04_MID`) đồng thời kéo 5 cây `SealGate_platform` (`GATE_LVL02_04_BRIDGE`, `Keep Collider When Open = true`) lên làm cầu đứng che gai.
     - Bước qua cầu giẫm `LightPressurePad` `(100, 6)` mở `SealGate_Winroom` (`GATE_LVL02_04_EXIT`) + clear Room 4 → đi tới `ScenePortalTrigger` trỏ sang `LVL03_EyeOfTheTempest` (`Target Spawn = (2, 1)`).
     - Gắn `RadiantBloom → Room4_BloomLight`.
2. **Đồng bộ Portal 2 chiều trên `Assets/Project/Scenes/AREA02_TheCradle_Hub.unity`:**
   - Cập nhật `Portal_To_LVL02` → `Target Spawn Position = (0, 1, 0)` khớp `PlayerSpawnPoint` của `LVL02`.
3. **Nâng cấp 5 Script C# (đều nằm trong thư mục Thuận phụ trách — không đụng `Scripts/Player/` của Huy):**
   - `Assets/Project/Scripts/Environment/Puzzles/WindZone.cs`: Implement `IActivatable` (`startEnabled`, `deactivateOnActivate`, `SetZoneEnabled`) — cho phép tắt/bật gió động từ `ShadowCage` / `EnergyPylon` (nhả luôn lực đẩy + icon HUD + audio/particle).
   - `Assets/Project/Scripts/Environment/Interactables/ShadowCage.cs`: Thêm `onBreakTargets` (`List<MonoBehaviour>`) — tự gọi `Activate()` khi lồng vỡ và khi load lại Save mà NPC đã được cứu.
   - `Assets/Project/Scripts/Environment/Puzzles/SealGate.cs`: Thêm `keepColliderWhenOpen` (`bool`, mặc định `false`) — giữ collider Layer `Ground` khi mở để dùng `SealGate` làm cầu/bệ đứng sau khi nâng lên.
   - `Assets/Project/Scripts/Environment/Hazards/DarkSpikes.cs`: Vá lỗi đứng yên trên bãi gai không bị trừ máu tiếp sau `1.5s` i-frames (thêm `OnTriggerStay2D`/`OnCollisionStay2D` + theo dõi `overlappingPlayer` trong `Update()`, kiểm tra `stats.IsInvulnerable || stats.IsDead` chống spam log).
   - `Assets/Project/Scripts/Upgrades/UpgradeManager.cs`: Thêm 2 hàm `[ContextMenu]` playtest nhanh (`DebugUnlockFullPlayer` và `DebugUnlockMobilityOnly`) — chỉ ghi RAM, không ghi đè file Save đĩa.
4. **Kiểm kê & nghiệm thu Giai đoạn 1 (`planing.md` + `schema_design.md`):**
   - Đã chạy audit tự động toàn scene `LVL02` & `Hub`: **0 lỗi missing reference, 0 trùng `Gate ID`/`Checkpoint ID`, 0 lỗi Collider mismatch**.
   - Hoàn tất 100% `M05.04`, `M05.05`, `M05.07`, `M06.03`, `M07.02` (Boran trong `LVL02`), `M07.04`, `M10.03`.

## 9.2 Việc cần làm ngay khi sang thiết bị / phiên làm việc tiếp theo
1. **Commit & Push phần hoàn thiện Giai đoạn 1** (nếu chưa commit trước khi đổi máy) và báo Huy nhận `LVL02_WhisperingCaverns.unity` làm Art Pass.
2. **Bắt đầu Giai đoạn 2 (`19/12 – 20/12` — mục `4.1` & `4.2` của tài liệu này):**
   - **Bước 2.1 — Dựng `Assets/Project/Scenes/LVL03_EyeOfTheTempest.unity`** (Duplicate từ `AREA02_TheCradle_Hub.unity`, xóa con `ROOMS_and_PUZZLES`, `Clear All Tiles`, nhớ có `CannonSelectCanvas` trong `CORE_and_UI`):
     - Khu 1: Trục gió nâng (`WindZone_Updraft.prefab`) + `2 ShadowWeaver` + `1 ShadowSpitter` + `Portal_BackToLVL02`.
     - Khu 2: Hành lang bão đổi chiều `4s` (`Reverse Instead Of Pause = true`) + hốc chứa `LoreStele` (`Fragment ID = 2`, `Fragment_02`) + `ShadowWeaver` + `ShadowCrawler`.
     - Khu 3: Tiền phòng Boss — Gương Tự Động Xoay (`AutoRotating_Clockwise`, `35°/s`) + `EnergyPylon` nối tới `TravelCannon` (`Cannon_LVL03_BossPrep.asset`, `Locked`) & `SealGate` (`GATE_LVL03_BOSS_DOOR`).
     - Khu 4: Đấu trường Boss (`[SLOT_HUY]_WindCoreBoss`, 2 bục `OneWayPlatform`, 2 gương góc trên, 1 `WindZone`) + `SealGate` (`GATE_LVL03_AFTER_BOSS`) + `Portal_LoopBackToHub`.
   - **Bước 2.2 — Nâng cấp `Assets/Project/Scripts/Core/SaveSystem/SaveManager.cs`** theo code mẫu ở mục `4.2` (3 Save Slots + mã hóa `COL1:` tương thích ngược JSON cũ + `GetSlotSummary`, `CreateNewSave`, `DeleteSlot`, `GetMostRecentValidSlot`).
   - **Bước 2.3 — Cập nhật `EditorBuildSettings.asset`** thêm `LVL03_EyeOfTheTempest.unity`, test liên thông 2 chiều `LVL02 ↔ LVL03` và bay Đại Bác `LVL03 ↔ Hub`, bàn giao `LVL03` cho Huy tối `20/12`.

## 9.3 Prompt mẫu để mở phiên chat mới trên thiết bị tiếp theo
Copy-paste đoạn này vào đầu cuộc trò chuyện mới để AI nắm ngữ cảnh ngay lập tức:

> Hãy đọc mục `9. CONVERSATION HANDOFF — conversation_in_18122026` và mục `4. GIAI ĐOẠN 2` trong `@[Assets/GDD/planing_final_for_thuan.md]` để nắm toàn bộ hiện trạng nhánh `ruby` của Thuận sau khi hoàn thành 100% Giai đoạn 1 (`LVL02_WhisperingCaverns.unity`). Hôm nay tôi muốn triển khai **Giai đoạn 2**: dựng `LVL03_EyeOfTheTempest.unity`, nâng cấp `SaveManager.cs` 3 Save Slots + mã hóa JSON và test Đại Bác Dịch Chuyển 2 chiều với Hub. Hãy hỗ trợ tôi từng bước nhé!
