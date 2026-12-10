# KẾ HOẠCH HOÀN THIỆN & BÁO CÁO TIẾN ĐỘ (10/12 – 16/12/2026)
## DỰ ÁN: *THE CRADLE OF LIGHT* — MỐC BÁO CÁO TIẾN ĐỘ (MILESTONE 1)
**Nhóm thực hiện:** Team 3009 — **Dương Gia Huy (`huy`)** & **Nguyễn Hiếu Thuận (`ruby`)**  
**Ngày lập kế hoạch:** `10/12/2026` | **Commit nền tảng đồng bộ (`dev`):** `c181ae4`  
**Ngày Báo cáo tiến độ chính thức:** **`16/12/2026`** *(Quỹ thời gian: 6 ngày làm việc `10/12 – 15/12`)*  
**Mục tiêu đầu ra 16/12:**
1. **Ưu tiên số 1 (Cốt lõi):** Hoàn thiện, sửa sạch bug, tối ưu toàn bộ **UI/HUD** và phủ Art/Lighting/Animation cho **`LVL01_AwakeningHollow.unity` (5 phòng Tutorial)** chơi mượt đạt chuẩn nghiệm thu.
2. **Ưu tiên số 2 (Mở rộng ăn điểm demo):** Bổ sung khu vực **Main Base (`AREA02_TheCradle_Hub.unity` liền mạch Hub Cổ Thụ + Trạm Nghỉ/Lò Rèn Boran)** ngay phía sau Cánh Cổng Cổ Đại Phòng 5 LVL-01 để trình diễn trực tiếp: **mở khóa `Launch`, 8 gói nâng cấp Lò rèn hoạt động thật, và Khẩu Đại Bác Base (`Locked`)**.

---

# 1. TỔNG QUAN TIẾN ĐỘ THỰC TẾ (TÍNH ĐẾN `10/12/2026`)

* **Đã hoàn thành rất tốt (~85% tính năng Mốc 1):**
  * **49 script C#** nền tảng (Khung 1–2 code xong ~100%: Core, SaveSystem JSON, AudioManager, 7 module Player SRP, `LightProjectile`, `FloatingLightOrb`, `EnemyProjectile`, `LightShardPickup`, toàn bộ Puzzles/Hazards/Interactables LVL-01, `EnemyBase`/`BossBase`, `ShadowSpitter`, `TutorialDarkCore`, `EventNPC`, `RoomController`, `HUDController`, `DialogueUI`, `PauseMenuUI`).
  * **26 Prefab** + **23 `SoundData` SFX/BGM** + Physics2D Collision Matrix chuẩn (`c47aad4`).
  * Grey-box + Logic đủ 5 phòng của `LVL01_AwakeningHollow.unity`.
* **Những điểm còn thiếu / cần xử lý trước `16/12`:**
  * **2 bug kỹ thuật tồn đọng (Huy xử lý):** `BulletTimeVignette` bị co thành hình vuông `100×100` giữa màn hình; lỗi double-input phím `[F]` (và 8 nút khác) làm gương xoay `90°` thay vì `45°`.
  * **UI/HUD cần hoàn thiện & tối ưu trước (Thuận xử lý):** Bổ sung hiển thị nhãn `[F]` + thanh nạp `Giữ [F] 2.0s` (`InteractionPromptPanel`), cân chỉnh lại vị trí/font/text/vạch chia Mana trên `HUDCanvas`, `DialogueCanvas`, `PauseMenuCanvas` cho rõ đẹp ở cả `1280×720` và `1920×1080`.
  * **Art 2D & Animations (`Assets/Project/Animations/` đang trống):** Chia đôi gánh nặng — **Huy** tìm Tilemap/Nền hang động + vẽ Animation nhân vật/quái/boss/VFX; **Thuận** đi tìm Art tĩnh/ít animation (Props, Gương, Bệ đá, Hoa, Đại Bác, Icon UI/Phím bấm).
  * **Khu vực Main Base (sau khi xong UI & LVL-01):** Code hệ thống Nâng cấp Boran (Cụm 4.2), Đại Bác (Cụm 4.1), cổng chuyển cảnh `ScenePortalTrigger.cs`, và dựng Scene `AREA02_TheCradle_Hub.unity`.

---

# 2. ĐẦU MỤC TINH CHỈNH & TÍNH NĂNG CHI TIẾT CHO MỐC `16/12`

## 2.1 Nhiệm vụ Kỹ thuật & Bug Fix Bắt buộc ở `LVL-01`

### A. Phần của **Huy** (Bug Fix + Input/Combat UX)
- [ ] **Fix #1 — Lỗi hình vuông đen giữa màn hình (`HUDCanvas.prefab`):**
  * Mở `Assets/Project/Prefabs/UI/HUDCanvas.prefab` $\rightarrow$ chọn `BulletTimeVignette` $\rightarrow$ chỉnh `Rect Transform` về `Left = 0, Top = 0, Right = 0, Bottom = 0` (`m_SizeDelta: {x: 0, y: 0}`) để phủ kín màn hình khi vào Bullet Time.
- [ ] **Fix #2 — Lỗi bấm `[F]` xoay gương `90°` (gọi đúp Input trên `Player.prefab` & `PlayerInput.inputactions`):**
  1. Mở `Assets/Project/Prefabs/Characters/Player.prefab` $\rightarrow$ trên `PlayerController` **bỏ tick `Bind Input Actions In Code` (`false`)** *(vì `PlayerInput` đang dùng `Invoke Unity Events` và đã nối sẵn cả 9 callback trên Inspector)* — hoặc đổi `PlayerInput > Behavior` sang `Invoke C# Events` nếu muốn giữ bind bằng code.
  2. Mở `Assets/Project/Scripts/Player/PlayerInput.inputactions` $\rightarrow$ chọn binding `<Keyboard>/f` dưới Action `Interact` $\rightarrow$ **xóa `"Hold,Tap"`** ở mục *Interactions* (để trống `""`), rồi bấm *Save Asset*.
  3. Trong `PlayerInteraction.BeginInteractInput()`, thêm dòng `if (isHoldingInteract) return;` ngay đầu hàm để chặn tuyệt đối gọi đúp.
- [ ] **Tinh chỉnh UX cơ chế Tap-Aim (`PlayerCombat.cs` — Đề xuất thống nhất nhóm):**
  * *Kết quả test thực tế:* Cơ chế Tap tạo cầu rồi phải click lại vào quả cầu nhỏ để ngắm gây loạn hướng ngắm, xung đột phản xạ với Hold-to-Aim và không thêm chiều sâu giải đố.
  * *Phương án trước `16/12`:* **Tắt bỏ thao tác click-vào-cầu cũ** (chỉ giữ **Giữ Chuột Trái Hold Bullet Time** cực mượt cho bản demo).
  * *Hướng phát triển sau `16/12` (P1/Skill mới):* Biến `FloatingLightOrb` thành **Kỹ năng Cầu Vệ Tinh (Homing Sentinel Orb)** — cầu bay theo nhân vật, tự lao vào kẻ địch trong tầm (có kiểm tra *Line-of-Sight* qua Layer `Ground` để không phá câu đố gương, giới hạn 1–2 cầu, gây 1 Hit).
- [ ] **Nối 8 Gói Nâng Cấp vào Player (`PlayerStats`, `PlayerCombat`, `PlayerLightAura`):**
  * Đăng ký lắng nghe `UpgradeManager.OnUpgradeApplied` (sau khi Thuận commit Cụm 4.2) để 8 nâng cấp tại Lò rèn Boran có hiệu lực thật ngay khi mua (Mana 125/150/200, Regen 3%/s, Quick Charge 2s, Light Aura 1.5×, Empowered Light 2 Hit, Radiant Burst 1.5u).

### B. Phần của **Thuận** (Ưu tiên #1: Tối ưu toàn bộ UI/HUD $\rightarrow$ Ưu tiên #2: Hệ thống Main Base)
- [ ] **Hoàn thiện & Tối ưu toàn bộ HUD/UI hiện có (`HUDCanvas`, `DialogueCanvas`, `PauseMenuCanvas`) — *LÀM TRƯỚC TIÊN*:**
  1. **Bổ sung `InteractionPromptPanel` trên `HUDCanvas` & `HUDController.cs`:**
     * Lắng nghe `PlayerInteraction.OnTargetChanged(IInteractable)` và `PlayerInteraction.OnHoldProgressChanged(float)` để hiển thị rõ nhãn động (`[F] Vặn cần xoay`, `Giữ [F] Giải cứu`, `[F] Mở Lò Rèn`, `[F] Use Cannon`...) kèm thanh nạp tiến trình khi giữ `[F] 2.0s`.
  2. **Tối ưu bố cục `HUDCanvas`:**
     * Căn lại vị trí & kích thước 3 đốm máu HP, thanh Mana (thêm vạch chia mỗi 20 điểm để người chơi đếm số viên đạn bắn được), bộ đếm Light Shards (`0–999`), vị trí icon hướng gió & icon Autosave.
     * Kiểm tra hiển thị rõ nét, không tràn/chồng chữ ở cả hai độ phân giải **`1280×720`** và **`1920×1080`**.
  3. **Tối ưu `DialogueCanvas` & `PauseMenuCanvas`:**
     * Căn chỉnh lại font chữ, lề, độ tương phản nền hộp thoại; kiểm tra bấm `[F]`/`Space` chuyển thoại mượt và không kích hoạt nhầm tương tác phía sau.
     * Hoàn thiện nội dung tab **Controls & Hints** trong `PauseMenuCanvas` (đúng bộ phím thực tế) và kiểm tra hộp thoại xác nhận trước khi thoát về Menu.
- [ ] **Bổ sung `ScenePortalTrigger.cs` cuối Phòng 5 `LVL-01`:**
  * Đặt ngay phía sau `GATE_LVL01_ANCIENT_EXIT` để sau khi hạ `TutorialDarkCore` và đi qua Cánh Cổng Cổ Đại, game tự lưu Autosave và chuyển mượt sang **`AREA02_TheCradle_Hub.unity`** (đăng ký cả 2 Scene trong `Build Settings`).
- [ ] **Bổ sung Hệ thống cho Khu vực Main Base (sau khi đã tối ưu xong UI/HUD):**
  * **Cụm Nâng cấp & NPC:** `UpgradeItemSO.cs` (tạo đủ **8 asset** chuẩn giá GDD 4.8), `UpgradeManager.cs`, `ForgeShopUI.cs` + `ForgeShopCanvas.prefab`, `BoranNPC.cs` *(có cờ `bool demoUnlockForge = true` tạm mở sẵn Lò rèn cho bản demo `16/12`; về sau tắt thành `false` khi có LVL-02)*, `SacredTreeNPC.cs`.
  * **Cụm Đại Bác Dịch Chuyển:** `CannonStationSO.cs` (`Cannon_Hub_Base` & `Cannon_LVL03_BossPrep`), `CannonNetworkManager.cs`, `TravelCannon.cs` (bấm `[F]` lúc `Locked` hiện `"Tạm chưa mở khóa"`), `CannonSelectUI.cs` + `CannonSelectCanvas.prefab`.
  * **Dựng Grey-box + Logic Scene `AREA02_TheCradle_Hub.unity` (Gộp liền Hub Cổ Thụ + Hành lang Trạm Nghỉ/Lò rèn):**
    - *Khu Trái (`AREA-02` Hub):* Cổ Thụ Ánh Sáng (`SacredTreeNPC`), `CheckpointAltar`, và **Khẩu Đại Bác Base** (`Locked` $\rightarrow$ `[F]` hiện `"Tạm chưa mở khóa"`).
    - *Khu Phải (`AREA-03` Trạm Nghỉ & Lò rèn):* Trigger mở khóa vĩnh viễn **`Ability_Launch`** (Chuột phải) + 1 bục/vực tập phóng `Launch`, Lò rèn **`BoranNPC`** mở `ForgeShopUI`, vài `LightShardPickup` (hoặc 1 hòm LS test) + 1 `ShadowSpitter` / bia thử đạn để test trực tiếp 8 nâng cấp ngay khi mua!

---

# 3. LỊCH TRÌNH 6 NGÀY HƯỚNG TỚI BÁO CÁO `16/12/2026`

> **Nguyên tắc thứ tự:** Ngày `10–11/12` tập trung hoàn thiện **UI/HUD + Bug Fix + Art LVL-01** trước; Ngày `12–14/12` mới triển khai **Khu vực Main Base**; Ngày `15/12` chốt Playtest & đóng gói Demo!

| Ngày | **Thuận (`ruby`)** | **Huy (`huy`)** |
| :---: | :--- | :--- |
| **Ngày 1**<br>`10/12` *(Hôm nay)* | • **Ưu tiên #1 — Tối ưu toàn bộ UI/HUD hiện có:** thêm `InteractionPromptPanel` (nhãn `[F]` + thanh nạp Hold) vào `HUDCanvas`/`HUDController`; căn lại vị trí, font, vạch Mana 20 điểm, tối ưu `DialogueCanvas` & `PauseMenuCanvas` chuẩn 720p & 1080p.<br>• Bắt đầu tìm bộ **Art Props tĩnh & UI/Key Icons** (Bảng A bên dưới). | • **Fix ngay 2 bug:** `BulletTimeVignette` (`0,0,0,0` trong `HUDCanvas.prefab`) & lỗi double-input `[F]` (`Player.prefab` + `PlayerInput.inputactions` + guard `PlayerInteraction`).<br>• Tìm & nhập bộ **Tilemap Hang đá + Nền Parallax Hang động** cho `LVL-01`.<br>• Bắt đầu làm Animation `Player` & `TutorialDarkCore`. |
| **Ngày 2**<br>`11/12` | • Hoàn tất & test sạch toàn bộ UI/HUD + bàn giao bộ **Art Props tĩnh & UI/Key Icons** (Bảng A) vào `Assets/Project/Art/` cho Huy lọc & gắn.<br>• Code **`ScenePortalTrigger.cs`** và bắt đầu Cụm 4.2 (`UpgradeItemSO` ×8, `UpgradeManager`, `BoranNPC`, `SacredTreeNPC`). | • Hoàn thiện Animation `Player` (Idle/Move/Jump/Dash/Aim/Hit) và `TutorialDarkCore` (`DarkCore.aseprite`).<br>• Làm Animation `ShadowSpitter`, `EventNPC` và bộ VFX cơ bản `LVL-01`.<br>• Tắt thao tác Tap-click-aim cũ trên `PlayerCombat.cs`. |
| **Ngày 3**<br>`12/12` | • Hoàn thiện **`ForgeShopUI.cs`** + `ForgeShopCanvas.prefab` (test mua đủ 8 gói nâng cấp trên `Thuan.unity`).<br>• Code Cụm 4.1 Đại Bác (`CannonStationSO`, `CannonNetworkManager`, `TravelCannon`, `CannonSelectUI`). | • **Nhận quyền giữ `LVL01_AwakeningHollow.unity`:** Phủ toàn bộ Tilemap, Nền Parallax, Props (từ bộ Art Thuận tìm), biển chỉ dẫn phím đầu 5 phòng & Lighting URP 2D cho **`LVL-01`**. |
| **Ngày 4**<br>`13/12` | • Dựng Grey-box + Logic Scene **`AREA02_TheCradle_Hub.unity`** (Cổ Thụ + Đại Bác Base `Locked` + Trigger mở `Launch` + Lò rèn Boran `demoUnlockForge = true` + góc thử đạn nâng cấp).<br>• Gắn `ScenePortalTrigger` cuối Phòng 5 LVL-01 (sau khi Huy bàn giao `LVL-01`) & thêm cả 2 Scene vào `Build Settings`. | • Hoàn tất Art Pass + Lighting cho **`LVL01_AwakeningHollow.unity`** và bàn giao lại lên `dev`.<br>• Nối **`UpgradeManager.OnUpgradeApplied`** vào `PlayerStats`, `PlayerCombat`, `PlayerLightAura` để 8 gói nâng cấp hoạt động thật 100%! |
| **Ngày 5**<br>`14/12` | • Playtest kỹ luồng liên hoàn **`LVL-01` $\rightarrow$ `Main Base`** (5 phòng + chuyển cảnh + mở `Launch` + mua 8 nâng cấp + thử bắn + bấm Đại Bác `"Tạm chưa mở khóa"` + Save/Load).<br>• Chuẩn bị sẵn bộ Art Props cho Mốc 2 (Bảng B — nếu dư thời gian). | • **Nhận quyền giữ `AREA02_TheCradle_Hub.unity`:** Phủ Tilemap, Cổ Thụ Ánh Sáng, Lò rèn Boran đỏ lửa, Khẩu Đại Bác Base & Lighting URP cho **Main Base**. |
| **Ngày 6**<br>`15/12` | • **Cả hai cùng Tổng duyệt Playtest toàn tuyến**, đo thời gian chạy (5–7 phút LVL-01 + 3 phút demo Main Base), sửa sạch lỗi Blocker/Critical, build thử `.exe` và merge nhánh **`milestone-1-report`** lên `master` trước tối `15/12`! | • Hoàn thiện polish VFX/Lighting lần cuối, kiểm tra mượt 60FPS trên bản `.exe` và thống nhất kịch bản trình diễn sáng **`16/12`**. |

---

# 4. DANH SÁCH ART 2D & SỐ LƯỢNG CHI TIẾT (PHÂN RÕ THUẬN TÌM VS HUY PHỤ TRÁCH)

### Quy chuẩn kỹ thuật chung *(để mọi Asset ghép vào không bị lệch style)*:
* **Phong cách:** **Pixel Art 2D** (góc nhìn ngang Side-Scroller, viền sắc nét), đồng bộ với `Player.aseprite` & `DarkCore.aseprite`. Tránh trộn ảnh vector trơn hay ảnh chụp.
* **Thông số Unity Import:** `Filter Mode = Point (no filter)`, `Compression = None`, lưới Tile chuẩn `16×16` hoặc `32×32 px` (Props là bội số `32×32`, `32×64`, `48×48`, `160×160`).
* **Bảng màu định hướng:** Suy tàn (`#1A2238`, `#3A3F51`, `#0B0C10`) $\leftrightarrow$ Ánh sáng/Phồn vinh (`#FFD166`, `#06D6A0`, `#F77F00`).
* **Nguồn miễn phí CC0 khuyên dùng:** **itch.io** *(lọc `Free` + `Pixel Art`)*, **OpenGameArt.org**, **Kenney.nl** *(bộ Input Prompts & UI cực chuẩn)*.

---

## BẢNG A: ART TĨNH / ÍT ANIMATION **THUẬN ĐI TÌM** — ƯU TIÊN MỐC `16/12` (PROPS & UI)
*(Tilemap và Nền Parallax Hang động đã chuyển sang Huy phụ trách ở Bảng C!)*

| # | Đối tượng (Prefab / UI) | Số lượng cần tìm | Trạng thái / Biến thể cần có | Cỡ đề xuất (px) | Từ khóa tìm kiếm gợi ý |
| :-: | :--- | :---: | :--- | :---: | :--- |
| **1** | **Bệ Đá Ánh Sáng (`LightPressurePad`)** | **2 ảnh** | 1 bản tối (`Inactive`), 1 bản phát sáng vàng (`Active`) | `32×16` | `pixel art pressure plate stone rune` |
| **2** | **Bệ Cần Xoay (`RemotePedestal`)** | **2–3 ảnh** | Trụ đá + cần gạt (trạng thái thường / nghiêng khi vặn `[F]`) | `32×32` | `pixel art stone lever pedestal switch` |
| **3** | **Gương Phản Xạ (`ReflectionMirror`)** | **2–3 ảnh** | 1 bản gương cố định/xoay (khung đồng + mặt kính sáng); 1 bản có bánh răng cho Gương Tự Động Xoay (dùng ở LVL-03) | `32×32` hoặc `48×16` | `pixel art crystal mirror brass gear` |
| **4** | **Hoa Soi Sáng (`RadiantBloom`)** | **3 ảnh** | 1: Nụ chuông xanh ngọc (`Ready`)<br>2: Hoa nở bung sáng rực (`FlareActive`)<br>3: Hoa rủ cánh xám tro (`Withered`) | `32×32` | `pixel art glowing flower blossom plant` |
| **5** | **Lõi Năng Lượng (`EnergyPylon`)** | **2 ảnh** | 1: Trụ pha lê tối bị dây đen quấn (`Inactive`)<br>2: Pha lê sáng vàng rực (`Active`) | `32×48` | `pixel art crystal pylon obelisk rune` |
| **6** | **Cửa Phong Ấn (`SealGate`)** | **1–2 ảnh** | Phiến cửa đá cổ chạm khắc phù văn (1 bản khóa tối, 1 bản sáng viền khi mở) | `32×96` *(tỷ lệ 1×3 tile)* | `pixel art stone gate door dungeon` |
| **7** | **Bệ Thờ Checkpoint (`CheckpointAltar`)** | **2–3 ảnh** | Cột đá cổ + ngọn lửa (tách cột đá riêng 1 ảnh, lửa đổi màu xanh $\leftrightarrow$ vàng) | `32×64` | `pixel art shrine altar statue bonfire` |
| **8** | **Lồng Giam Hắc Thạch (`ShadowCage`)** | **2–3 ảnh** | 1: Lồng nguyên vẹn<br>2: Lồng nứt sáng (sau 1 đạn)<br>3: Mảnh vỡ (tùy chọn) | `48×48` | `pixel art prison cage crystal trap` |
| **9** | **Bãi Gai Đen (`DarkSpikes`)** | **1–2 ảnh** | Cụm gai đá/gai đen nhọn (có thể xoay gắn sàn/tường/trần) | `32×16` | `pixel art spikes trap dark hazard` |
| **10** | **Cổ Thụ Ánh Sáng (`SacredTreeNPC` — Base)** | **2 ảnh lớn** | 1: Cây cổ thụ héo úa tối màu (lúc đầu game)<br>2: Cây cổ thụ tán xanh phát sáng vàng kim (sau thanh tẩy) | `160×160` – `256×256` | `pixel art giant ancient tree glowing sacred` |
| **11** | **Lò Rèn Boran (Props Base `AREA-03`)** | **3–4 ảnh** | 1 Đe đá (`Anvil`), 1 Lò lửa (tắt vs cháy đỏ), 1 giá công cụ/rương đá trang trí | `32×32` – `64×48` | `pixel art blacksmith forge anvil furnace` |
| **12** | **Khẩu Đại Bác (`TravelCannon` — tách 2 mảnh!)** | **2 ảnh tách rời** | **Mảnh 1:** Bệ chân đế cố định (`Base`)<br>**Mảnh 2:** Nòng pháo cổ đại (`Barrel`) — *bắt buộc tách rời 2 ảnh để xoay `barrelPivot` bằng code!* | `48×48` mỗi mảnh | `pixel art ancient stone cannon turret` |
| **13** | **UI Frames, Key Icons & 8 Icon Nâng Cấp** | **1 bộ UI + 1 bộ Key + 8 Icon** | • Khung HUD/Dialogue/ForgeShop/Pause tối giản phong cách dark fantasy<br>• Icon phím (`W A S D`, `Space`, `Ctrl`, `F`, `X`, `Tab`, `Esc`, `LMB`, `RMB`)<br>• **8 icon nâng cấp Lò rèn** (Mana I/II/III, Regen, Quick Charge, Light Aura, Pierce, Burst) | Key: `16×16`<br>Upgrade Icons: `24×24` hoặc `32×32` | • **Kenney Input Prompts** *(miễn phí, cực chuẩn)*<br>• `pixel art fantasy ui rpg icons free` |

*👉 Tổng khối lượng Bảng A cho Thuận: **~28–32 sprite props & icon UI** (gọn nhẹ, tìm theo pack trên itch.io + Kenney trong 1 buổi là xong sạch!).*

---

## BẢNG B: ART PROPS TĨNH **THUẬN TÌM THÊM** — DÀNH CHO MỐC `25/12` (LVL-02 & LVL-03)

| # | Đối tượng | Số lượng | Chi tiết cần có | Cỡ đề xuất (px) | Từ khóa tìm kiếm |
| :-: | :--- | :---: | :--- | :---: | :--- |
| **1** | **Bia Ký Ức (`LoreStele`)** | **2 ảnh** | 1: Bia đá ký tự cổ phát sáng (`Chưa đọc`)<br>2: Bia đá tắt sáng mờ (`Đã đọc`) | `32×48` | `pixel art rune tombstone monolith stele` |
| **2** | **Đồ trang trí động Vùng Gió (Decorative Props)** | **3–5 ảnh** | Phong chông/chong chóng đá cổ, dây leo phát sáng, bụi cỏ/nấm dạ quang *(không có dáng tròn giống gương)* | `16×16` – `32×32` | `pixel art glowing mushrooms vines windmill` |
| **3** | **Icon Bản đồ (`MapUI`)** | **4 icon nhỏ** | Icon Ngọn lửa (Checkpoint), Icon Cây (Hub), Icon Pháo (Đại Bác), Dấu `?` vàng (NPC) | `16×16` | `pixel art minimap icons` |

---

## BẢNG C: PHẦN ART, TILEMAP & ANIMATION **HUY PHỤ TRÁCH** (KHÔNG TÌM TRÙNG)

1. **Môi trường nền & Tilemap (Huy tự tìm/tinh chỉnh đồng nhất màu & ánh sáng):**
   * **Mốc `16/12`:** 1 bộ **Tilemap Hang đá rêu phong (`LVL-01` & Base)** (gồm nền 1 chiều `OneWayPlatform`) + **2–3 lớp Nền Parallax Hang động**.
   * **Mốc `25/12`:** Tilemap Vách đá vôi & Phong huyệt (`LVL-02`/`LVL-03`) + 2 bộ Nền Parallax (Mây bão vs Trời quang).
2. **Animation nhân vật chính (`Player.aseprite`):** Idle, Move/Lean $15^\circ$, Jump, Fall, Aim, Dash, Launch (giọt nước), Hit/Respawn.
3. **Animation NPCs có chuyển động:** `EventNPC` (Phòng 4 LVL-01), `BoranNPC` (gõ búa bên lò rèn).
4. **Animation 4 Quái Bóng tối (cần Telegraph rõ ràng):** `ShadowSpitter` *(Mốc `16/12`)*; `ShadowCrawler`, `ShadowSlime`, `ShadowWeaver` *(Mốc `25/12`)*.
5. **Animation 2 Boss Lõi:** `TutorialDarkCore` *(Mốc `16/12` — đã có `DarkCore.aseprite`)* & `WindCoreBoss` *(Mốc `25/12`)*.
6. **VFX Particles & URP 2D Lighting:** Bụi sáng, sóng xung kích Hoa Soi Sáng, hiệu ứng tụ lực/bắn Đại Bác, sóng thanh tẩy phòng/vùng.

---

# 5. TIÊU CHÍ NGHIỆM THU BẢN BÁO CÁO NGÀY `16/12` (CHECKLIST CHỐT DEMO)

- [ ] **Bug sạch:** Không còn hình vuông đen `100×100` giữa màn hình khi ngắm bắn; bấm `[F]` tại `RemotePedestal` xoay gương đúng `45°` mỗi lần bấm; bỏ hẳn lỗi ngắm loạn Tap-Aim cũ.
- [ ] **UI/HUD chuẩn đẹp:** Đủ 3 đốm máu, thanh Mana chia vạch 20, đếm LS, nhãn `[F]` động + thanh nạp `Giữ [F] 2.0s` khi tới gần vật thể tương tác; hiển thị rõ ở cả `1280×720` và `1920×1080`.
- [ ] **`LVL-01` hoàn chỉnh 5 phòng (5–7 phút):** Đủ Art/Tilemap/Lighting/SFX/BGM, biển chỉ dẫn phím, Hoa Soi Sáng (8s sáng / 5s cực đại / 60s hồi), ShadowSpitter, cứu `EventNPC`, hạ `TutorialDarkCore` mở Cánh Cổng Cổ Đại.
- [ ] **Main Base hoạt động ngay sau Phòng 5:** Bước qua Cánh Cổng Cổ Đại chuyển cảnh mượt sang `AREA02_TheCradle_Hub.unity`; nói chuyện Cổ Thụ (`SacredTreeNPC`); bấm `[F]` Khẩu Đại Bác Base hiện `"Tạm chưa mở khóa"`; bước sang hành lang mở khóa & thử **`Launch`** (Chuột phải); mở **Lò rèn Boran** mua & thấy rõ hiệu ứng của các gói nâng cấp!
