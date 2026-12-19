# HƯỚNG DẪN TRIỂN KHAI CHI TIẾT PHASE 2 (GIAI ĐOẠN 2: `19/12 – 20/12/2026`)
## DỰ ÁN: *THE CRADLE OF LIGHT* — `LVL03_EyeOfTheTempest` & `SaveManager` 3 SLOTS

> **Người thực hiện:** Nguyễn Hiếu Thuận (`23127125` — nhánh `ruby`)  
> **Tài liệu gốc bám sát:** [planing.md](planing.md) (`M00.05`, `M02.02`, `M05.01`, `M10.04`), [schema_design.md](schema_design.md) (`v2.0`), [planing_final_for_thuan.md](planing_final_for_thuan.md) (GĐ 2 & Handoff `18/12`)  
> **Đối chiếu mã nguồn thực tế:** Commit `07ed914` trên nhánh `ruby` (đã bao gồm `cfdbc10` LVL-02 và `b5292a3` chuyển cảnh walk-in/walk-out)  
> **Mục tiêu đầu ra Phase 2 (chốt tối `20/12/2026`):**
> 1. Nâng cấp hoàn chỉnh `SaveManager.cs` (3 Save Slots độc lập + mã hóa JSON `COL1:` + API cho `MainMenuUI`).
> 2. Dựng hoàn chỉnh 4 khu vực của `Assets/Project/Scenes/LVL03_EyeOfTheTempest.unity` bằng Tilemap chuẩn.
> 3. Liên thông 2 chiều `LVL02 ↔ LVL03`, liên thông Đại Bác 2 chiều `LVL03 ↔ Hub` (`QA-CAN-01`), mở lối vòng sau Boss về Hub, cập nhật `EditorBuildSettings` và bàn giao `LVL03` cho Huy làm Art Pass + thả `WindCoreBoss`.

---

## MỤC LỤC
1. [TỔNG QUAN & QUY TẮC BẮT BUỘC TRƯỚC KHI BẮT ĐẦU](#1-tổng-quan--quy-tắc-bắt-buộc-trước-khi-bắt-đầu)
2. [PHẦN A — NÂNG CẤP `SaveManager.cs` 3 SAVE SLOTS + MÃ HÓA JSON (`M02.02`)](#2-phần-a--nâng-cấp-savemanagercs-3-save-slots--mã-hóa-json-m0202)
3. [PHẦN B — KIỂM TRA SẴN TÀI NGUYÊN & PREFAB CHO `LVL-03`](#3-phần-b--kiểm-tra-sẵn-tài-nguyên--prefab-cho-lvl-03)
4. [PHẦN C — DỰNG SCENE `LVL03_EyeOfTheTempest.unity` TỪNG BƯỚC CHI TIẾT (`M10.04`)](#4-phần-c--dựng-scene-lvl03_eyeofthetempestunity-từng-bước-chi-tiết-m1004)
   - [4.1 Tạo Scene, Hierarchy chuẩn & Quy ước tọa độ](#41-tạo-scene-hierarchy-chuẩn--quy-ước-tọa-độ)
   - [4.2 Sơ đồ tổng thể toàn màn chơi `LVL-03`](#42-sơ-đồ-tổng-thể-toàn-màn-chơi-lvl-03)
   - [4.3 Khu 1 — `Room_LVL03_01_Updrafts` (Trục Gió Nâng & Phục Kích Trần)](#43-khu-1--room_lvl03_01_updrafts-trục-gió-nâng--phục-kích-trần)
   - [4.4 Khu 2 — `Room_LVL03_02_Storm` (Bão Đổi Chiều 4s & Bia Ký Ức `#02`)](#44-khu-2--room_lvl03_02_storm-bão-đổi-chiều-4s--bia-ký-ức-02)
   - [4.5 Khu 3 — `Room_LVL03_03_CannonPrep` (Gương Tự Xoay & Đại Bác Tiền Phòng Boss)](#45-khu-3--room_lvl03_03_cannonprep-gương-tự-xoay--đại-bác-tiền-phòng-boss)
   - [4.6 Khu 4 — `Room_LVL03_04_BossArena` (Đấu Trường `WindCoreBoss` & Lối Vòng Về Hub)](#46-khu-4--room_lvl03_04_bossarena-đấu-trường-windcoreboss--lối-vòng-về-hub)
5. [PHẦN D — CẤU HÌNH `EditorBuildSettings` (`M00.05`) & ĐỐI CHIẾU CỔNG LIÊN THÔNG](#5-phần-d--cấu-hình-editorbuildsettings-m0005--đối-chiếu-cổng-liên-thông)
6. [PHẦN E — KỊCH BẢN PLAYTEST NGHIỆM THU & BÀN GIAO CHO HUY](#6-phần-e--kịch-bản-playtest-nghiệm-thu--bàn-giao-cho-huy)

---

# 1. TỔNG QUAN & QUY TẮC BẮT BUỘC TRƯỚC KHI BẮT ĐẦU

### 1.1 Quy tắc chống xung đột Git (Zero-Conflict Protocol)
- **Thư mục Thuận được phép sửa trong Phase 2:**
  - `Assets/Project/Scripts/Core/SaveSystem/SaveManager.cs`
  - `Assets/Project/Scenes/LVL03_EyeOfTheTempest.unity` *(file mới tạo)*
  - `ProjectSettings/EditorBuildSettings.asset`
- **TUYỆT ĐỐI KHÔNG sửa** trong Phase 2: `Scripts/Player/`, `Scripts/Projectiles/`, `Scripts/Enemies/Bosses/`, `Art/`, hay Scene `LVL02_WhisperingCaverns.unity` (để Huy làm Art Pass không bị conflict).
- **Quy tắc kỹ thuật Unity `6000.6.6f1`:**
  - Dùng `FindAnyObjectByType<T>()` (không dùng `FindFirstObjectByType<T>()`).
  - Dùng `Rigidbody2D.linearVelocity` (không dùng `.velocity`).
  - Mọi `Room_LVL03_0X_*` đặt **`Transform Position = (0, 0, 0)`**, căn vùng Trigger bằng `BoxCollider2D.Offset` + `Size` để Local Position của object con trùng 100% World Position.

### 1.2 Thứ tự thực hiện tối ưu (không bị vướng dependency)
1. **Bước 1 (~15 phút):** Thay thế code [SaveManager.cs](../Project/Scripts/Core/SaveSystem/SaveManager.cs) → Compile sạch → Test 3 Save Slots bằng ContextMenu.
2. **Bước 2 (~10 phút):** Rà soát 4 asset nền đã có sẵn (`Cannon_LVL03_BossPrep`, `Cannon_Hub_Base`, `Fragment_02`, `GameManager.prefab`).
3. **Bước 3 (~3–4 tiếng):** Duplicate `AREA02_TheCradle_Hub.unity` thành `LVL03_EyeOfTheTempest.unity` → vẽ Tilemap & đặt Prefab lần lượt Khu 1 → Khu 2 → Khu 3 → Khu 4.
4. **Bước 4 (~10 phút):** Đăng ký `LVL03_EyeOfTheTempest.unity` vào `EditorBuildSettings`.
5. **Bước 5 (~30 phút):** Chạy đủ 8 bài test Playtest (nhất là bay Đại Bác 2 chiều `LVL03 ↔ Hub` và đi bộ 2 chiều `LVL02 ↔ LVL03`) → Commit & bàn giao Scene `LVL03` cho Huy tối `20/12`.

---

# 2. PHẦN A — NÂNG CẤP `SaveManager.cs` 3 SAVE SLOTS + MÃ HÓA JSON (`M02.02`)

### 2.1 Cần làm gì?
Nâng cấp file **`Assets/Project/Scripts/Core/SaveSystem/SaveManager.cs`** từ bản 1 slot JSON thô lên bản hoàn chỉnh theo `schema_design.md` (`2.1.2`) và `planing_final_for_thuan.md` (`4.2`):
- Hỗ trợ đầy đủ **3 Save Slots độc lập** (`save_slot_1.json`, `save_slot_2.json`, `save_slot_3.json`).
- **Mã hóa XOR + Base64 có tiền tố `COL1:`** (tương thích ngược 100%: tự đọc được cả file JSON cũ chưa mã hóa, và phát hiện được file lỗi `isCorrupted = true` không gây crash).
- Bổ sung struct `SaveSlotSummary` và các hàm `CreateNewSave`, `DeleteSlot`, `GetSlotSummary`, `GetMostRecentValidSlot` để `MainMenuUI` ở GĐ 3 gọi trực tiếp.
- Bổ sung 3 hàm `[ContextMenu]` để bạn test ngay 3 slot trên Inspector mà chưa cần `MainMenuUI`.
- **Giữ nguyên 100% chữ ký cũ** (`Instance`, `CurrentData`, `WorldState`, `OnAutosaveTriggered`, `SaveGame`, `LoadGame`, `TriggerAutosave`, `HasSaveFile`, `GetSlotFilePath`) nên không ảnh hưởng bất kỳ script nào đang gọi `SaveManager`.

### 2.2 File cần thay thế
- **Đường dẫn:** `Assets/Project/Scripts/Core/SaveSystem/SaveManager.cs`
- **Thao tác:** Mở file, xóa toàn bộ nội dung cũ, copy-paste nguyên đoạn code dưới đây và lưu (`Ctrl + S`).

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

        // ==================== CONTEXT MENU TEST NHANH (PHASE 2 QA) ====================

        [ContextMenu("Debug: Print All 3 Save Slots Summary")]
        private void DebugPrintAllSlots()
        {
            for (int i = 1; i <= 3; i++)
            {
                SaveSlotSummary s = GetSlotSummary(i);
                if (!s.exists)
                {
                    Debug.Log($"[SaveManager] Slot {i}: [TRỐNG] ({GetSlotFilePath(i)})");
                }
                else if (s.isCorrupted)
                {
                    Debug.LogWarning($"[SaveManager] Slot {i}: [FILE HỎNG] ({GetSlotFilePath(i)})");
                }
                else
                {
                    Debug.Log($"[SaveManager] Slot {i}: Mode={s.gameMode} | Scene={s.currentSceneName} | LS={s.lightShards} | Purified={s.purifiedAreasCount} | NPCs={s.rescuedNPCsCount} | Time={s.lastWriteLocal:HH:mm:ss}");
                }
            }
            Debug.Log($"[SaveManager] MostRecentValidSlot = {GetMostRecentValidSlot()}");
        }

        [ContextMenu("Debug: Test Save & Reload Slot 2 (Encrypted)")]
        private void DebugTestSlot2RoundTrip()
        {
            CreateNewSave(2, "Campaign", "LVL03_EyeOfTheTempest");
            currentData.lightShardsCount = 77;
            worldState.RegisterCannonUnlocked("CANNON_LVL03_BossPrep");
            SaveGame(2);

            GameSaveData reloaded = LoadGame(2);
            bool ok = reloaded != null && reloaded.lightShardsCount == 77 && worldState.IsCannonUnlocked("CANNON_LVL03_BossPrep");
            Debug.Log($"[SaveManager] Test Slot 2 RoundTrip: {(ok ? "PASS" : "FAIL")} | Path: {GetSlotFilePath(2)}");
        }

        [ContextMenu("Debug: Delete All 3 Save Slots")]
        private void DebugDeleteAllSlots()
        {
            for (int i = 1; i <= 3; i++) DeleteSlot(i);
        }
    }
}
```

### 2.3 Kiểm tra `SaveManager` trong Unity Inspector
1. Mở **`Assets/Project/Prefabs/Core/GameManager.prefab`** (Prefab Mode).
2. Chọn component **`SaveManager`**:
   - Tick **`Encrypt Save Files = true`**.
   - Lưu Prefab (`Ctrl + S`).
3. Bấm **Play** trên bất kỳ Scene nào có `GameManager` → chuột phải vào component `SaveManager` → chạy **`Debug: Test Save & Reload Slot 2 (Encrypted)`** rồi **`Debug: Print All 3 Save Slots Summary`**:
   - Console phải báo `PASS`.
   - Mở thử file `save_slot_2.json` theo đường dẫn in trên Console: nội dung phải bắt đầu bằng **`COL1:`** (đã mã hóa, không phải plain-text JSON).
   - Chạy **`Debug: Delete All 3 Save Slots`** để dọn sạch file test sau khi kiểm tra xong.

---

# 3. PHẦN B — KIỂM TRA SẴN TÀI NGUYÊN & PREFAB CHO `LVL-03`

Trước khi dựng Scene, xác nhận nhanh 4 điểm sau trong Unity Editor *(đã kiểm tra thực tế trên repo — tất cả đều đã sẵn sàng, chỉ kiểm tra lại cho chắc)*:

| Tài nguyên / Prefab | Đường dẫn thực tế | Kiểm tra giá trị bắt buộc |
| :--- | :--- | :--- |
| **`Cannon_LVL03_BossPrep.asset`** | `Assets/Project/ScriptableObjects/Cannons/Cannon_LVL03_BossPrep.asset` | `cannonID = "CANNON_LVL03_BossPrep"`<br>`displayName = "Đỉnh Vực Gió Hú"`<br>`sceneName = "LVL03_EyeOfTheTempest"`<br>`isHubBaseCannon = false` *(BỎ TICK)*<br>`lockedHintMessage = "Tạm chưa mở khóa"` |
| **`Cannon_Hub_Base.asset`** | `Assets/Project/ScriptableObjects/Cannons/Cannon_Hub_Base.asset` | `cannonID = "CANNON_Hub_Base"`<br>`sceneName = "AREA02_TheCradle_Hub"`<br>`isHubBaseCannon = true` *(TICK)* |
| **`Fragment_02.asset`** | `Assets/Project/ScriptableObjects/Lore/Fragment_02.asset` | `fragmentID = 2`, có tiêu đề & nội dung Lore về Mạng Lưới Đại Bác |
| **`GameManager.prefab`** | `Assets/Project/Prefabs/Core/GameManager.prefab` | `CannonNetworkManager.allStations` đã chứa `Cannon_Hub_Base` & `Cannon_LVL03_BossPrep`<br>`CodexManager.allFragments` đã chứa `Fragment_01` & `Fragment_02` |
| **`WindZone_Updraft.prefab`** | `Assets/Project/Prefabs/Environment/WindZone_Updraft.prefab` | `Zone Type = Updraft_Vertical`, `Wind Vector = (0, 1)`, `Wind Force = 12`, `Is Periodic = false`, có `Rigidbody2D (Kinematic)` |
| **`ReflectionMirror.prefab`** | `Assets/Project/Prefabs/Environment/ReflectionMirror.prefab` | Script `ReflectionMirror.cs` đã hỗ trợ `AutoRotating_Clockwise` (dùng `Time.deltaTime` nên xoay chậm 90% trong Bullet Time!) |

---

# 4. PHẦN C — DỰNG SCENE `LVL03_EyeOfTheTempest.unity` TỪNG BƯỚC CHI TIẾT (`M10.04`)

## 4.1 Tạo Scene, Hierarchy chuẩn & Quy ước tọa độ

### Bước tạo Scene nhanh (giữ nguyên toàn bộ Lighting, Camera, Tilemap Layer/Collider chuẩn)
1. Trong cửa sổ **Project** của Unity, chọn **`Assets/Project/Scenes/AREA02_TheCradle_Hub.unity`** → bấm **`Ctrl + D`** (Duplicate) → đổi tên thành **`LVL03_EyeOfTheTempest.unity`**.
2. Mở **`LVL03_EyeOfTheTempest.unity`**:
   - **Xóa sạch** mọi object con bên trong `ROOMS_and_PUZZLES`.
   - Chọn lần lượt `Grid/Tilemap_Ground`, `Grid/Tilemap_Background`, `Grid/Tilemap_OneWayPlatform` → bấm dấu `⋮` trên component **`Tilemap` → `Clear All Tiles`**.
   - Trong `CORE_and_UI`:
     - Chọn **`GlobalLight_Base`** → chỉnh `Intensity = 0.35`, `Color = #B8D4FF` *(xanh bão tối, dịu mắt nhưng vẫn thấy rõ địa hình)*.
     - **BẮT BUỘC KIỂM TRA:** Đảm bảo có **`Assets/Project/Prefabs/UI/CannonSelectCanvas.prefab`** bên trong `CORE_and_UI` (nếu bản copy từ Hub đã có thì giữ nguyên; nếu thiếu phải kéo thả vào — không có Canvas này thì bấm `[F]` vào Đại Bác sẽ không hiện bảng chọn!).
     - Có thể xóa `ForgeShopCanvas` nếu có thừa trên Hub copy (LVL-03 không có lò rèn Boran).
   - Trong `PLAYER_SPAWN`:
     - Đặt **`PlayerSpawnPoint`** tại **`(2, 1, 0)`**.
     - Đặt **`Player`** tại **`(2, 1, 0)`** *(khớp 100% với `targetSpawnPosition = (2, 1)` của cổng ra cuối `LVL02_WhisperingCaverns.unity`!)*.

### Cấu trúc Hierarchy chuẩn của `LVL03_EyeOfTheTempest.unity`
```text
LVL03_EyeOfTheTempest
├── CORE_and_UI
│   ├── Main Camera                 (Prefab)
│   ├── GlobalLight_Base            (Global Light 2D: Intensity = 0.35, Color = #B8D4FF)
│   ├── GameManager                 (Prefab — chứa SaveManager, AudioManager, CannonNetworkManager, UpgradeManager, CodexManager)
│   ├── HUDCanvas                   (Prefab)
│   ├── DialogueCanvas              (Prefab)
│   ├── PauseMenuCanvas             (Prefab)
│   ├── CannonSelectCanvas          (Prefab — BẮT BUỘC CÓ!)
│   └── EventSystem
├── PLAYER_SPAWN
│   ├── PlayerSpawnPoint            (Pos: (2, 1, 0))
│   └── Player                      (Prefab Player.prefab — Pos: (2, 1, 0))
├── ROOMS_and_PUZZLES
│   ├── Room_LVL03_01_Updrafts      (Pos: (0, 0, 0) | RoomController: roomID = "LVL03_Room1")
│   ├── Room_LVL03_02_Storm         (Pos: (0, 0, 0) | RoomController: roomID = "LVL03_Room2")
│   ├── Room_LVL03_03_CannonPrep    (Pos: (0, 0, 0) | RoomController: roomID = "LVL03_Room3_Cannon")
│   └── Room_LVL03_04_BossArena     (Pos: (0, 0, 0) | RoomController: roomID = "LVL03_Room4_Boss")
├── ParallaxBackground
│   ├── BG_Far
│   ├── BG_Mid
│   └── BG_Near
└── Grid                            (Cell Size = 1x1)
    ├── Tilemap_Background          (Sorting: Background_Parallax / Order -10)
    ├── Tilemap_Ground              (Tag: Ground, Layer: Ground = 6, TilemapCollider2D)
    └── Tilemap_OneWayPlatform      (Tag: Ground, Layer: OneWayPlatform = 8, PlatformEffector2D)
```

### Quy ước Pivot Prefab & Thông số Vật lý (đã đối chiếu trực tiếp từ `.prefab` trong repo)
- **Tile `(x, y)`** chiếm vùng `[x .. x+1, y .. y+1]`. Ví dụ vẽ sàn ở hàng `Y = 19` thì **mặt sàn đứng là `Y = 20.0`**.
- **`CheckpointAltar` / `RemotePedestal` / `LoreStele`:** đặt ở `Y = mặt_sàn + 0.5`.
- **`SealGate` / `TravelCannon`:** đặt ở **`Y = mặt_sàn`** *(pivot ở đáy! Con `LandingPoint` của `TravelCannon` tự nằm ở `(+2, +0.5)` so với gốc khẩu pháo)*.
- **`ShadowCrawler` / `ShadowSlime`:** đặt ở `Y = mặt_sàn + 0.6`.
- **`ShadowWeaver`:** đặt ngay dưới mặt trần `Y = mặt_dưới_trần - 0.5` *(dây tơ tự neo vào vị trí ban đầu, `CeilingSensor` quét dọc xuống)*.
- **`EnergyPylon` gắn tường phải hướng sang trái:** xoay **`Rotation Z = 90°`**, đặt cách mép tường trái `0.7u` (hitbox nằm ngoài tường).
- **Thông số di chuyển Player:** Nhảy thường (`Space`) cao max `2.88u` (qua bậc `2` tile), ngang max `4.3u` (qua hố `3` tile); **`Launch` (Chuột phải)** vượt mượt hố `6` tile và bậc `4–5` tile; **`WindZone_Updraft` (`Wind Force = 12`)** nâng mượt lên đỉnh cột gió.

---

## 4.2 Sơ đồ tổng thể toàn màn chơi `LVL-03`

```text
Y=34 ───────────────────────────────────────────────────────────────────────────────────┬──────────────────────────┐
                                                                                        │  KHU 4: ĐẤU TRƯỜNG BOSS  │
Y=30 ┌───────────────────┬───────────────────────────────┬──────[GIẾNG TRỜI]───────────┐│  (X: 98..138, Y: 20..34) │
     │                   │     KHU 2: BÃO ĐỔI CHIỀU 4s   │  KHU 3: TIỀN PHÒNG BOSS     ││                          │
Y=26 │  KHU 1:           │       [Hốc Lore #02 (Y=26)]   │  [Gương Tự Xoay] ► [Pylon]  ││  [Gương L]   [Gương R]   │
     │  TRỤC GIÓ NÂNG    │             ▲                 │         ▲           (Hốc)   ││        [SLOT_HUY]        │
     │  (X: -2..26)      │  [Bão 4s Trái ↔ Phải]         │  [CP3] [Đại Bác]            ││      [Bục L]  [Bục R]    │
Y=20 │         [Up3] ───►╠══════╦══════╦══════════╦══════╬═══════════════════════[Cửa]═╬╪═══════════════════[Cửa]══╣
     │   [Sàn 2] ▲ [Spit]│      ║ Vực1 ║ Đảo giữa ║ Vực2 ║                        BOSS ││                   AFTER  │
Y=14 │   (Y=14)  │       └──────╩──────╩──────────╩──────┴─────────────────────────────┘│                   BOSS   │
     │   [Up2]   │                                                                      │                     │    │
Y=7  │     ▲   [Sàn 1] [Weaver 1]                                                       │               [Portal→Hub]
     │   [Up1] (Y=7)                                                                    └──────────────────────────┘
Y=0  ╠═════┴─────────────┘
     │ [Portal←LVL02] [Spawn (2,1)] [CP1 (5,0.5)]
     X=-2            X=2          X=26                 X=66                   X=96     X=98                     X=138
```

---

## 4.3 Khu 1 — `Room_LVL03_01_Updrafts` (Trục Gió Nâng & Phục Kích Trần)
**Phạm vi:** `X: -2 → 26`, `Y: 0 → 28`  
**Ý đồ thiết kế:** Leo thẳng đứng 3 tầng theo hình chữ Z bằng 3 cột gió nâng `WindZone_Updraft` (xanh ngọc), tránh 2 `ShadowWeaver` thả dây từ trần và 1 `ShadowSpitter` bắn ngang.

### A. Vẽ Tilemap Khu 1 (dùng Rule Tile `Assets/Project/Art/Enviroment/Cavern/Tilemap/ground_auto.asset`)
- **`Tilemap_Ground`:**
  1. **Tường trái ngoài:** `X: -5..-2`, `Y: -6..30`
  2. **Sàn tầng trệt (bề mặt `Y = 0`):** `X: -2..26`, `Y: -6..-1`
  3. **Trần đỉnh Khu 1 (mặt dưới `Y = 28`):** `X: -2..26`, `Y: 28..30`
  4. **Tường ngăn phải (phần dưới — chừa lối sang Khu 2 ở `Y = 20..27`):** `X: 25..26`, `Y: 0..19`
  5. **Sàn nghỉ Tầng 1 (bên phải, bề mặt `Y = 7`):** `X: 14..24`, `Y: 6`
  6. **Sàn nghỉ Tầng 2 (bên trái, bề mặt `Y = 14`):** `X: 0..11`, `Y: 13`
  7. **Mái trần treo phụ trên Tầng 2 (chỗ bám `ShadowWeaver_02`, mặt dưới `Y = 21`):** `X: 2..9`, `Y: 21`
  8. **Bệ ra Tầng 3 (bên phải, bề mặt `Y = 20`, nối phẳng sang Khu 2):** `X: 18..26`, `Y: 19`
- **`Tilemap_OneWayPlatform`:**
  1. Nối đỉnh Cột gió 1 sang Sàn nghỉ Tầng 1: `X: 11..13`, `Y: 6` *(bề mặt `Y = 7`)*
  2. Nối đỉnh Cột gió 2 sang Sàn nghỉ Tầng 2: `X: 12..14`, `Y: 13` *(bề mặt `Y = 14`)*
  3. Nối đỉnh Cột gió 3 sang Bệ ra Tầng 3: `X: 15..17`, `Y: 19` *(bề mặt `Y = 20`)*

### B. Đặt Objects con trong `Room_LVL03_01_Updrafts` (Transform gốc `(0, 0, 0)`)

| Object / Prefab | Đường dẫn Prefab | Position `(X, Y, Z)` | Scale / Rot | Thông số Inspector chi tiết |
| :--- | :--- | :---: | :---: | :--- |
| **`Room_LVL03_01_Updrafts`** | *(Empty + `RoomController` + `BoxCollider2D`)* | `(0, 0, 0)` | `(1, 1, 1)` | `BoxCollider2D`: `Is Trigger = true`, `Offset = (12, 14)`, `Size = (28, 28)`<br>`RoomController`: `Room ID = "LVL03_Room1"`, kéo `CheckpointAltar_01` vào `Room Checkpoints` |
| **`Portal_BackToLVL02`** | `Prefabs/Environment/ScenePortalTrigger.prefab` | `(-1.5, 1.5, 0)` | Scale `(1.5, 5, 1)` | `Target Scene Name = "LVL02_WhisperingCaverns"`<br>`Target Spawn Position = (111.5, 1, 0)`<br>`Spawn Facing Direction = -1`<br>`Walk Into Portal Dir X = -1`<br>`Require Interact Key = false` |
| **`CheckpointAltar_01`** | `Prefabs/Environment/CheckpointAltar.prefab` | `(5, 0.5, 0)` | `(1, 1, 1)` | `Checkpoint ID = "CP_LVL03_01"`<br>`Hint Text = "Bước vào các cột gió xanh ngọc để bay lên cao — coi chừng nhện bóng tối ẩn trên trần!"` |
| **`WindZone_Updraft_01`** | `Prefabs/Environment/WindZone_Updraft.prefab` | `(9, 4.5, 0)` | Scale `(2.5, 9, 1)` | Giữ nguyên Prefab (`Updraft_Vertical`, `Wind Vector = (0, 1)`, `Wind Force = 12`, `Is Periodic = false`) |
| **`WindZone_Updraft_02`** | `Prefabs/Environment/WindZone_Updraft.prefab` | `(16.5, 11.5, 0)` | Scale `(2.5, 9, 1)` | Giữ nguyên Prefab (`Updraft_Vertical`, `Wind Vector = (0, 1)`, `Wind Force = 12`, `Is Periodic = false`) |
| **`WindZone_Updraft_03`** | `Prefabs/Environment/WindZone_Updraft.prefab` | `(12.5, 18.5, 0)` | Scale `(3.0, 9, 1)` | Giữ nguyên Prefab (`Updraft_Vertical`, `Wind Vector = (0, 1)`, `Wind Force = 12`, `Is Periodic = false`) |
| **`ShadowWeaver_01`** | `Prefabs/Enemies/ShadowWeaver.prefab` | `(20.5, 18.5, 0)` | `(1, 1, 1)` | Bám dưới Bệ ra Tầng 3 (`Y = 19`), phục kích Tầng 1 (`Y = 7`)! Chỉnh `Max Drop Distance = 11.0`, chỉnh con `CeilingSensor` `BoxCollider2D`: `Size = (2.8, 11.5)`, `Offset = (0, -5.75)` |
| **`ShadowWeaver_02`** | `Prefabs/Enemies/ShadowWeaver.prefab` | `(5.5, 20.5, 0)` | `(1, 1, 1)` | Bám dưới mái trần phụ (`Y = 21`), phục kích Tầng 2 (`Y = 14`)! `Max Drop Distance = 6.5`, con `CeilingSensor`: `Size = (2.8, 6.5)`, `Offset = (0, -3.25)` |
| **`ShadowSpitter_01`** | `Prefabs/Enemies/ShadowSpitter.prefab` | `(24.2, 16.0, 0)` | Scale `(-1, 1, 1)` | Gắn vách phải nhìn sang trái: `Shoot Interval = 2.5`, `Projectile Speed = 8.0`, `Detect Range = 12.0`, `Aim At Player = true` |
| **`RespawnPoint`** (×3) | `Prefabs/Respawn/RespawnPoint.prefab` | `(4, 0.5, 0)`<br>`(19, 7.5, 0)`<br>`(3, 14.5, 0)` | `(1, 1, 1)` | Lưu điểm đứng an toàn cho từng tầng |
| **`LightShardPickup`** (×3) | `Prefabs/Projectile/LightShardPickup.prefab` | `(9, 8.2, 0)`<br>`(16.5, 15.2, 0)`<br>`(12.5, 22.0, 0)` | `(1, 1, 1)` | Dẫn mắt người chơi ở đỉnh mỗi cột gió |

---

## 4.4 Khu 2 — `Room_LVL03_02_Storm` (Bão Đổi Chiều 4s & Bia Ký Ức `#02`)
**Phạm vi:** `X: 26 → 66`, `Y: 20 → 30`  
**Ý đồ thiết kế:** Hành lang gió bão đổi chiều trái ↔ phải mỗi `4.0s`. Người chơi chờ pha xuôi gió để `Launch` qua 2 vực rộng `6 tile` và vươn lên hốc trên cao đọc **`LoreStele` (`Fragment_02`)**.

### A. Vẽ Tilemap Khu 2
- **`Tilemap_Ground`:**
  1. **Bờ trái (nối liền Bệ ra Tầng 3 Khu 1, bề mặt `Y = 20`):** `X: 27..35`, `Y: 16..19`
  2. **Vực bão 1 rộng `6 tile`:** để trống `X: 36..41`
  3. **Đảo đá giữa bão (dài `11u`, bề mặt `Y = 20`):** `X: 42..52`, `Y: 16..19`
  4. **Vực bão 2 rộng `6 tile`:** để trống `X: 53..58`
  5. **Bờ phải (nối sang Khu 3, bề mặt `Y = 20`):** `X: 59..66`, `Y: 16..19`
  6. **Sàn hốc Bia Ký Ức `#02` (bề mặt `Y = 26`):** `X: 44..50`, `Y: 25`
  7. **Trần Khu 2 (mặt dưới `Y = 30`):** `X: 26..66`, `Y: 30..32`
- **`Tilemap_OneWayPlatform`:**
  1. **Bậc lên hốc Bia Ký Ức `#02` (bề mặt `Y = 24`):** `X: 41..43`, `Y: 23` *(từ đảo giữa `Y = 20` `Launch` lên `Y = 24` rồi nhảy `Space` lên `Y = 26` rất mượt!)*

### B. Đặt Objects con trong `Room_LVL03_02_Storm` (Transform gốc `(0, 0, 0)`)

| Object / Prefab | Đường dẫn Prefab | Position `(X, Y, Z)` | Scale / Rot | Thông số Inspector chi tiết |
| :--- | :--- | :---: | :---: | :--- |
| **`Room_LVL03_02_Storm`** | *(Empty + `RoomController` + `BoxCollider2D`)* | `(0, 0, 0)` | `(1, 1, 1)` | `BoxCollider2D`: `Is Trigger = true`, `Offset = (46, 25)`, `Size = (40, 10)`<br>`RoomController`: `Room ID = "LVL03_Room2"`, kéo `CheckpointAltar_02` vào `Room Checkpoints` |
| **`CheckpointAltar_02`** | `Prefabs/Environment/CheckpointAltar.prefab` | `(29, 20.5, 0)` | `(1, 1, 1)` | `Checkpoint ID = "CP_LVL03_02"`<br>`Hint Text = "Cơn bão đổi chiều mỗi 4 giây — hãy chờ pha xuôi gió để Phóng Thân qua vực và vươn tới Bia Ký Ức trên cao!"` |
| **`WindZone_ReversingStorm`** | `Prefabs/Environment/WindZone.prefab` | `(47, 25, 0)` | `(1, 1, 1)` | `BoxCollider2D Size = (36, 10)`<br>`Zone Type = Gust_Horizontal`<br>`Wind Vector = (-1, 0)`<br>`Player Push Speed = 3.5`<br>`Projectile Deflect Force = 2.0`<br>`Is Periodic = true` *(TICK)*<br>**`Blow Time = 4.0`**<br>**`Reverse Instead Of Pause = true`** *(TICK)*<br>`Start Enabled = true` |
| **`DarkAbyss_01`** | `Prefabs/Hazards/DarkAbyss.prefab` | `(38.5, 14.5, 0)` | `(1, 1, 1)` | `BoxCollider2D Size = (10, 2)` *(kéo rộng cả `Visuals` nếu cần)* |
| **`DarkAbyss_02`** | `Prefabs/Hazards/DarkAbyss.prefab` | `(55.5, 14.5, 0)` | `(1, 1, 1)` | `BoxCollider2D Size = (10, 2)` |
| **`DarkSpikes_01`** | `Prefabs/Hazards/DarkSpikes.prefab` | `(35, 20.2, 0)` | `(1, 1, 1)` | Sát mép vực 1 bên trái |
| **`DarkSpikes_02`** | `Prefabs/Hazards/DarkSpikes.prefab` | `(59, 20.2, 0)` | `(1, 1, 1)` | Sát mép vực 2 bên phải |
| **`RespawnPoint`** (×3) | `Prefabs/Respawn/RespawnPoint.prefab` | `(32, 20.5, 0)`<br>`(44, 20.5, 0)`<br>`(62, 20.5, 0)` | `(1, 1, 1)` | Lưu điểm đứng an toàn ở đầu mỗi bờ |
| **`ShadowCrawler_01`** | `Prefabs/Enemies/ShadowCrawler.prefab` | `(47, 20.6, 0)` | `(1, 1, 1)` | Tuần tra trên đảo đá giữa bão (`X: 42..52`) |
| **`ShadowWeaver_03`** | `Prefabs/Enemies/ShadowWeaver.prefab` | `(62, 29.5, 0)` | `(1, 1, 1)` | Bám trần `Y = 30` đón đầu trên bờ phải: `Max Drop Distance = 8.5`, con `CeilingSensor`: `Size = (2.8, 9.0)`, `Offset = (0, -4.5)` |
| **`LoreStele_Fragment02`** | `Prefabs/Hazards/LoreStele.prefab` | `(47, 26.5, 0)` | `(1, 1, 1)` | **`Fragment ID = 2`**<br>**`Fallback Fragment` = `Assets/Project/ScriptableObjects/Lore/Fragment_02.asset`** |
| **`LightShardPickup`** (×2) | `Prefabs/Projectile/LightShardPickup.prefab` | `(42, 24.6, 0)`<br>`(49, 26.6, 0)` | `(1, 1, 1)` | Dẫn mắt người chơi thấy lối lên Bia Ký Ức `#02` |

---

## 4.5 Khu 3 — `Room_LVL03_03_CannonPrep` (Combo Gương Tự Xoay + `RemotePedestal` Giữ `[F]` & Đại Bác Tiền Phòng Boss)
**Phạm vi:** `X: 66 → 98`, `Y: 20 → 30`  
**Ý đồ thiết kế & Toán học chống Cheese (đã kiểm chứng góc phản xạ 2 gương):**
- Người chơi đi vào sân Tiền Phòng Boss, thấy ngay **`TravelCannon`** đặt dưới **giếng trời thông lên bầu trời** (`X: 71..77` không vẽ trần để khi bắn bay vút lên trời và đáp từ trời xuống cực thoáng!). Bấm `[F]` khi chưa giải đố → hiện **`"Tạm chưa mở khóa"`**.
- Câu đố mở Đại Bác + Cửa Boss kết hợp **2 gương (2 lần nảy — chuẩn `QA-PHY-01` & `M05.01`)**:
  1. **Bước 1 — Dùng `RemotePedestal_Hold` (giữ `[F]` xoay mượt):** Người chơi đứng tại `RemotePedestal_Hold` `(80, 20.5)`, **giữ phím `[F]`** để xoay mượt **`ReflectionMirror_Steerable`** treo trên trần hốc đá `(91.0, 28.2)` về góc **`~225°`** *(pháp tuyến hướng xuống-trái, sẵn sàng đón tia sáng ngang từ trái và bẻ thẳng xuống đáy hốc)*.
  2. **Bước 2 — Dùng `ReflectionMirror_Auto` (`AutoRotating_Clockwise`) + Bullet Time:** Người chơi đứng dưới gương tự xoay quanh `(82, 21)`, giữ Chuột Trái bật **Bullet Time (`0.1x`)** (gương xoay chậm chỉ còn **`3.5°/s`**), ngắm thẳng lên **`ReflectionMirror_Auto` `(82.0, 28.2)`**. Khi gương đi qua góc **`~135°`**, đạn phản xạ **ngang `(1, 0)`** dọc theo `Y = 28.2` xuyên qua cửa sổ `Y = 27..29` → đập vào **`ReflectionMirror_Steerable` `(91.0, 28.2)`** → bẻ thẳng xuống **`(0, -1)`** đâm vào **`EnergyPylon` `(91.0, 25.4)`** đang giấu kín sau gờ đá!
- **Chống Cheese 100%:** `EnergyPylon` nằm sát đáy hốc chữ U (có sàn `Y = 24` và vách trước cao tới `Y = 27`), nên không thể bắn thẳng từ dưới lên hay bắn ngang vào được — bắt buộc phải dội qua cặp gương!
- Khi trúng `EnergyPylon`: **đồng thời** mở khóa Đại Bác (tự kích hoạt Luật Base mở luôn khẩu `CANNON_Hub_Base` ở Hub!), mở cửa vào Boss và thanh tẩy Phòng 3!
- *(Ghi chú tùy biến: Nếu bạn muốn chỉ dùng 1 gương duy nhất giữ `[F]` xoay từ từ thay vì combo 2 gương, chỉ cần bỏ `ReflectionMirror_Auto` và chuyển `ReflectionMirror_Steerable` ra vị trí `(84, 28.0)` nối với `RemotePedestal_Hold`! Tuy nhiên giữ combo 2 gương sẽ trình diễn đủ cả cơ chế **Auto-Rotating Mirror** trong GDD lẫn cơ chế **giữ `[F]` xoay mượt**!)*

### A. Vẽ Tilemap Khu 3
- **`Tilemap_Ground`:**
  1. **Sàn chính (bề mặt `Y = 20`):** `X: 67..97`, `Y: 16..19`
  2. **Trần trái (trước giếng trời):** `X: 67..70`, `Y: 30..32`
  3. **GIẾNG TRỜI ĐẠI BÁC (`X: 71..77`):** **KHÔNG VẼ TRẦN** (để trống hoàn toàn từ `Y = 20` trở lên bầu trời!)
  4. **Trần phải (phía trên cặp gương & hốc Pylon, mặt dưới `Y = 29`):** `X: 78..97`, `Y: 29..31`
  5. **Sàn hốc đá giấu `EnergyPylon`:** `X: 88..94`, `Y: 24` *(mặt trên `Y = 25`, chặn bắn từ dưới lên)*
  6. **Gờ đá chắn mặt trước hốc `EnergyPylon`:** `X: 88`, `Y: 25..26` *(đỉnh gờ `Y = 27`, chừa đúng cửa sổ cao `2u` tại `Y = 27..28`)*
  7. **Tường ngăn vào Đấu trường Boss (chừa khe cửa `Y = 20..22`):** `X: 95..97`, `Y: 23..28`

### B. Đặt Objects con trong `Room_LVL03_03_CannonPrep` (Transform gốc `(0, 0, 0)`)

| Object / Prefab | Đường dẫn Prefab | Position `(X, Y, Z)` | Scale / Rot | Thông số Inspector chi tiết |
| :--- | :--- | :---: | :---: | :--- |
| **`Room_LVL03_03_CannonPrep`** | *(Empty + `RoomController` + `BoxCollider2D`)* | `(0, 0, 0)` | `(1, 1, 1)` | `BoxCollider2D`: `Is Trigger = true`, `Offset = (82, 25)`, `Size = (32, 10)`<br>`RoomController`: `Room ID = "LVL03_Room3_Cannon"`<br>Kéo `EnergyPylon_CannonUnlock` vào `Room Pylons`<br>Kéo `CheckpointAltar_BossPrep` vào `Room Checkpoints` |
| **`CheckpointAltar_BossPrep`** | `Prefabs/Environment/CheckpointAltar.prefab` | `(68, 20.5, 0)` | `(1, 1, 1)` | `Checkpoint ID = "CP_LVL03_BossPrep"`<br>`Hint Text = "Giữ [F] tại bệ xoay để hướng gương trên hốc đá xuống Lõi Năng Lượng, rồi bật Bullet Time bắn nảy qua gương tự xoay để đánh thức Đại Bác!"` |
| **`TravelCannon_LVL03_BossPrep`** | `Prefabs/Environment/TravelCannon.prefab` | **`(73, 20.0, 0)`** | `(1, 1, 1)` | **`Station Data` = `Assets/Project/ScriptableObjects/Cannons/Cannon_LVL03_BossPrep.asset`**<br>**`Current State = Locked`**<br>*(Kiểm tra con `LandingPoint` nằm tại World `(75, 20.5, 0)`, nằm gọn trong giếng trời `X: 71..77`!)* |
| **`RemotePedestal_Hold`** | `Prefabs/Environment/RemotePedestal.prefab` | **`(80, 20.5, 0)`** | `(1, 1, 1)` | **`Linked Mirror` = kéo `ReflectionMirror_Steerable` vào đây**<br>**`Continuous Rotate On Hold = true`** *(TICK — giữ `[F]` xoay xuôi / giữ `[E]` xoay ngược!)*<br>**`Continuous Rotate Speed = 45`** *(độ/giây — dễ căn góc `225°`)*<br>`Hold Sfx Interval = 0.45` |
| **`ReflectionMirror_Auto`** | `Prefabs/Environment/ReflectionMirror.prefab` | **`(82.0, 28.2, 0)`** | `(1, 1, 1)` | **`Type = AutoRotating_Clockwise`**<br>`Current Angle = 0`<br>**`Auto Rotation Speed = 35`** *(độ/s; trong Bullet Time chỉ còn `3.5°/s`)* |
| **`ReflectionMirror_Steerable`** | `Prefabs/Environment/ReflectionMirror.prefab` | **`(91.0, 28.2, 0)`** | `(1, 1, 1)` | **`Type = Steerable_Pedestal`**<br>`Current Angle = 135` *(ban đầu lệch góc — người chơi giữ `[F]` trên `RemotePedestal_Hold` xoay tới `~225°` để bẻ tia ngang thẳng xuống Pylon!)* |
| **`Mirror_Chain`** *(×2, tùy chọn)* | `Prefabs/Environment/Mirror_Chain.prefab` | `(82.0, 28.7, 0)`<br>`(91.0, 28.7, 0)` | `(1, 1, 1)` | Dây xích treo 2 gương từ trần `Y = 29` |
| **`EnergyPylon_CannonUnlock`** | `Prefabs/Environment/EnergyPylon.prefab` | **`(91.0, 25.4, 0)`** | **Rot Z = `0°`** | Nằm sát đáy hốc hướng lên đón tia từ `ReflectionMirror_Steerable`!<br>`Is Timed = false`<br>**`Target Behaviours` (Size = `3`):**<br>1. `TravelCannon_LVL03_BossPrep` *(component `TravelCannon`)*<br>2. `SealGate_LVL03_BOSS_DOOR` *(component `SealGate`)*<br>3. `Room_LVL03_03_CannonPrep` *(component `RoomController`)* |
| **`SealGate_LVL03_BOSS_DOOR`** | `Prefabs/Environment/SealGate.prefab` | `(96, 20.0, 0)` | `(1, 1, 1)` | **`Gate ID = "GATE_LVL03_BOSS_DOOR"`**<br>`Keep Collider When Open = false` |

---

## 4.6 Khu 4 — `Room_LVL03_04_BossArena` (Đấu Trường `WindCoreBoss` & Lối Vòng Về Hub)
**Phạm vi:** `X: 98 → 140`, `Y: 20 → 34`  
**Ý đồ thiết kế:** Sân đấu rộng `28u × 14u` (đủ rộng cho `CameraZoomController.ZoomBossArena(-15%)` và di chuyển bằng Launch/Dash), gắn sẵn mọi thành phần đấu trường theo `schema_design.md` (`2.7.3`) để Huy kéo `WindCoreBoss` vào `[SLOT_HUY]_WindCoreBoss` là khớp 100%, kèm lối thoát vòng về Hub sau khi hạ Boss!

### A. Vẽ Tilemap Khu 4
- **`Tilemap_Ground`:**
  1. **Sàn đấu trường & hành lang thoát (bề mặt `Y = 20`):** `X: 98..138`, `Y: 16..19`
  2. **Trần đấu trường (cao `14u`, mặt dưới `Y = 34`):** `X: 98..138`, `Y: 34..36`
  3. **Tường ngăn sau Boss (chừa khe cửa `Y = 20..22`):** `X: 127..129`, `Y: 23..33`
  4. **Tường chặn cuối bên phải:** `X: 138..141`, `Y: 16..36`
- **`Tilemap_OneWayPlatform` (2 bục chiến đấu 2 bên đấu trường):**
  1. **Bục trái (bề mặt `Y = 24`):** `X: 103..107`, `Y: 23`
  2. **Bục phải (bề mặt `Y = 24`):** `X: 118..122`, `Y: 23`

### B. Đặt Objects con trong `Room_LVL03_04_BossArena` (Transform gốc `(0, 0, 0)`)

| Object / Prefab | Đường dẫn Prefab | Position `(X, Y, Z)` | Scale / Rot | Thông số Inspector chi tiết |
| :--- | :--- | :---: | :---: | :--- |
| **`Room_LVL03_04_BossArena`** | *(Empty + `RoomController` + `BoxCollider2D`)* | `(0, 0, 0)` | `(1, 1, 1)` | `BoxCollider2D`: `Is Trigger = true`, `Offset = (118, 27)`, `Size = (40, 14)`<br>`RoomController`: `Room ID = "LVL03_Room4_Boss"` |
| **`[SLOT_HUY]_WindCoreBoss`** | *(Empty GameObject — Placeholder cho Huy)* | **`(113, 26.0, 0)`** | `(1, 1, 1)` | Tâm đấu trường nơi Huy sẽ thả Prefab `WindCoreBoss` và nối 3 reference: `WindZone_BossVortex`, `BossMirror_Left`/`Right`, `SealGate_LVL03_AFTER_BOSS` |
| **`WindZone_BossVortex`** | `Prefabs/Environment/WindZone.prefab` | `(113, 27.0, 0)` | `(1, 1, 1)` | `BoxCollider2D Size = (26, 13)`<br>`Zone Type = Gust_Horizontal`, `Wind Vector = (-1, 0)`<br>`Player Push Speed = 3.0`, `Projectile Deflect Force = 1.5`<br>`Is Periodic = true`, `Blow Time = 4.0`, `Reverse Instead Of Pause = true`<br>**`Start Enabled = false`** *(tắt sẵn Phase 1 — Huy gọi `Activate()` khi sang Phase 2!)*<br>`Deactivate On Activate = false` |
| **`BossMirror_Left`** | `Prefabs/Environment/ReflectionMirror.prefab` | `(101.5, 29.5, 0)` | `(1, 1, 1)` | `Type = Fixed_45Deg`<br>**`Current Angle = 145`** *(bắn thẳng lên từ dưới sẽ dội chéo thẳng vào tâm Boss `(113, 26)`!)* |
| **`BossMirror_Right`** | `Prefabs/Environment/ReflectionMirror.prefab` | `(124.5, 29.5, 0)` | `(1, 1, 1)` | `Type = Fixed_45Deg`<br>**`Current Angle = 215`** *(đối xứng — bắn thẳng lên sẽ dội chéo thẳng vào tâm Boss `(113, 26)`!)* |
| **`SealGate_LVL03_AFTER_BOSS`** | `Prefabs/Environment/SealGate.prefab` | `(128, 20.0, 0)` | `(1, 1, 1)` | **`Gate ID = "GATE_LVL03_AFTER_BOSS"`**<br>`Keep Collider When Open = false`<br>*(Huy nối `WindCoreBoss` mở cửa này khi hạ Boss!)* |
| **`Portal_LoopBackToHub`** | `Prefabs/Environment/ScenePortalTrigger.prefab` | `(136.5, 21.5, 0)` | Scale `(1.5, 5, 1)` | **`Target Scene Name = "AREA02_TheCradle_Hub"`**<br>**`Target Spawn Position = (22, -1, 0)`** *(mặt sàn Hub tại khu Cổ Thụ / Đại Bác là `Y = -2.0`)*<br>`Spawn Facing Direction = -1`<br>`Walk Into Portal Dir X = 1`<br>`Require Interact Key = false` |

---

# 5. PHẦN D — CẤU HÌNH `EditorBuildSettings` (`M00.05`) & ĐỐI CHIẾU CỔNG LIÊN THÔNG

### 5.1 Cập nhật Build Settings trong Unity Editor
Mở **File → Build Profiles** *(hoặc **Build Settings**) → **Scene List***:
- **Bỏ tick** mọi Scene trong `Assets/Project/Scenes/Prototypes/`.
- Thêm **`Assets/Project/Scenes/LVL03_EyeOfTheTempest.unity`** (kéo thả từ Project vào Scene List) và sắp xếp đúng thứ tự hiện tại cho Phase 2:

| Index | Tick | Scene Path | Ghi chú |
| :---: | :---: | :--- | :--- |
| — | ☐ *(Bỏ tick)* | `Assets/Project/Scenes/Prototypes/Huy.unity` | Prototype — không đưa vào Build |
| `0` | ☑ | `Assets/Project/Scenes/LVL01_AwakeningHollow.unity` | *(Ở GĐ 3 sẽ chèn `MainMenu.unity` lên Index `0`)* |
| `1` | ☑ | `Assets/Project/Scenes/AREA02_TheCradle_Hub.unity` | Hub Cổ Thụ (chứa `CANNON_Hub_Base`) |
| `2` | ☑ | `Assets/Project/Scenes/LVL02_WhisperingCaverns.unity` | Hẻm Núi Thì Thầm |
| `3` | ☑ | **`Assets/Project/Scenes/LVL03_EyeOfTheTempest.unity`** | **Đỉnh Gió Gầm (mới thêm ở Phase 2)** |

### 5.2 Bảng đối chiếu toàn bộ cổng & điểm bay liên thông (0 lệch tọa độ!)

| Tuyến di chuyển | Từ Scene / Vị trí | Đến Scene | Tọa độ đích | Hướng mặt |
| :--- | :--- | :--- | :---: | :---: |
| **`LVL02 → LVL03`** | `LVL02` cuối Phòng 4 `(113.5, 1.5)` *(đã cấu hình sẵn)* | `LVL03_EyeOfTheTempest` | `(2, 1, 0)` | `+1` (Phải) |
| **`LVL03 → LVL02`** | `LVL03` đầu Khu 1 `(-1.5, 1.5)` | `LVL02_WhisperingCaverns` | `(111.5, 1, 0)` | `-1` (Trái, cách cổng ra `113.5` và qua `SealGate` `109.5`) |
| **`LVL03 → Hub` (Vòng lặp)** | `LVL03` cuối Khu 4 `(136.5, 21.5)` | `AREA02_TheCradle_Hub` | `(22, -1, 0)` | `-1` (Trái, cạnh Cổ Thụ & Đại Bác Base) |
| **Đại Bác `LVL03 → Hub`** | `TravelCannon_LVL03_BossPrep` `(73, 20)` | `AREA02_TheCradle_Hub` | `LandingPoint` của `CANNON_Hub_Base` (`X ≈ 21, Y ≈ -1.5`) | Tự đáp từ trời |
| **Đại Bác `Hub → LVL03`** | `TravelCannon` Base `(19, -1.98)` | `LVL03_EyeOfTheTempest` | `LandingPoint` của `CANNON_LVL03_BossPrep` (`(75, 20.5)`) | Tự đáp từ trời qua giếng trời! |

---

# 6. PHẦN E — KỊCH BẢN PLAYTEST NGHIỆM THU & BÀN GIAO CHO HUY

### 6.1 Checklist Playtest 8 bước (BẮT BUỘC PASS 8/8 TRƯỚC KHI COMMIT)
*(Mẹo test nhanh kỹ năng `Launch`: trong Play Mode, chọn `GameManager` → chuột phải vào component `UpgradeManager` → chọn **`Debug: Unlock Mobility Only`** để mở ngay `Ability_Launch` mà không cần đi từ Hub!)*

- [ ] **Test 1 — `SaveManager` 3 Slots & Mã hóa (`M02.02`):** Chạy ContextMenu `Debug: Test Save & Reload Slot 2 (Encrypted)` → Console báo `PASS`, file đĩa bắt đầu bằng `COL1:`; xóa sạch slot test sau đó.
- [ ] **Test 2 — Cổng 2 chiều `LVL02 ↔ LVL03`:** Chạy từ cuối Phòng 4 `LVL02` bước vào cổng → Fade mượt + tự bước ra tại `(2, 1)` ở `LVL03`. Đi ngược lại sang trái vào `Portal_BackToLVL02` → đáp mượt tại `(111.5, 1)` ở `LVL02` mà không bị tự kẹt/bật lại `LVL03`.
- [ ] **Test 3 — Khu 1 (Trục Gió Nâng & Quái):** Leo mượt từ `Y = 0` → `Y = 7` → `Y = 14` → `Y = 20` bằng 3 cột `WindZone_Updraft`; 2 `ShadowWeaver` thả dây đúng tầm khi đi qua bên dưới và tự thu dây về trần sau 5s nếu bỏ đi; `ShadowSpitter` bắn gai 8 u/s và bị tiêu diệt bởi 1 viên đạn ánh sáng.
- [ ] **Test 4 — Khu 2 (Bão Đổi Chiều 4s & Lore `#02`):** Đứng trong `WindZone_ReversingStorm` thấy vệt gió + icon HUD tự đổi chiều mỗi đúng 4 giây; chờ pha xuôi gió `Launch` qua mượt 2 vực `6 tile`; lên hốc `Y = 26` bấm `[F]` vào `LoreStele_Fragment02` → hiện thoại `Mảnh Ký Ức #02`, mở khóa Codex và dịu đèn bia đá.
- [ ] **Test 5 — Khu 3 (Trạng thái Khóa Đại Bác — `QA-CAN-01` Phần 1):** Trước khi bắn Pylon, đi tới `TravelCannon_LVL03_BossPrep` bấm `[F]` → hiện đúng thông báo **`"Tạm chưa mở khóa"`**.
- [ ] **Test 6 — Khu 3 (Combo `RemotePedestal` giữ `[F]` + Gương Tự Xoay mở Đại Bác + Cửa Boss):** Giữ `[F]` tại `RemotePedestal_Hold` để xoay mượt `ReflectionMirror_Steerable` về góc `~225°` (thả `[F]` dừng ngay!), sau đó giữ Chuột Trái bật Bullet Time ngắm lên `ReflectionMirror_Auto` (`3.5°/s`) → bắn nảy 2 gương trúng `EnergyPylon_CannonUnlock` → `SealGate_LVL03_BOSS_DOOR` trượt mở, Phòng 3 thanh tẩy (+5 LS), và `TravelCannon_LVL03_BossPrep` sáng lên chuyển `Unlocked_Active`.
- [ ] **Test 7 — Bay Đại Bác 2 chiều `LVL03 ↔ Hub` (`QA-CAN-01` Phần 2):**
  - Bấm `[F]` vào `TravelCannon_LVL03_BossPrep` → mở `CannonSelectUI` hiện đích **`Cội Nguồn Ánh Sáng`** (nhờ Luật Base tự mở!) + nút **`Exit`**.
  - Bấm chọn **`Cội Nguồn Ánh Sáng`** → chạy đủ chuỗi: xoay nòng → hút Tinh linh → tụ lực rung → bắn vút qua giếng trời → load `AREA02_TheCradle_Hub` → đáp từ trên trời xuống cạnh khẩu Base → trả lại điều khiển mượt mà!
  - Tại Hub, bấm `[F]` vào khẩu Base → thấy đích **`Đỉnh Vực Gió Hú`** → bấm bay ngược lên lại `LVL03`, đáp đúng xuống `(75, 20.5)` qua giếng trời!
- [ ] **Test 8 — Khu 4 (Đấu trường Boss & Lối vòng về Hub):** Bắn thử lên `BossMirror_Left` và `BossMirror_Right` thấy đạn dội chéo qua tâm `[SLOT_HUY]_WindCoreBoss` `(113, 26)`; chuột phải vào `SealGate_LVL03_AFTER_BOSS` → `Test: Open Gate` → đi qua `Portal_LoopBackToHub` về đúng bãi đất `(22, -1)` ở Hub. Console **0 lỗi đỏ (Exception/NullReference)**.

### 6.2 Commit & Bàn giao cho Huy tối `20/12/2026`
1. Kiểm tra `git status` — chỉ commit các file thuộc Phase 2 của Thuận (`SaveManager.cs`, `LVL03_EyeOfTheTempest.unity`, `EditorBuildSettings.asset`, và `guiding_lv03.md`).
2. Commit & Push lên nhánh `ruby`:
   ```bash
   git add Assets/Project/Scripts/Core/SaveSystem/SaveManager.cs Assets/Project/Scenes/LVL03_EyeOfTheTempest.unity Assets/Project/Scenes/LVL03_EyeOfTheTempest.unity.meta ProjectSettings/EditorBuildSettings.asset Assets/GDD/guiding_lv03.md
   git commit -m "feat: build LVL03_EyeOfTheTempest (4 rooms + auto-rotating mirror + cannon), upgrade SaveManager to 3 encrypted slots"
   git push origin ruby
   ```
3. **Tin nhắn bàn giao mẫu gửi Huy:**
   > *"Huy ơi, mình đã hoàn thiện và đẩy `LVL03_EyeOfTheTempest.unity` + `SaveManager` 3 slots lên nhánh `ruby` rồi nhé! Scene `LVL03` đã dựng đủ 4 phòng (Trục gió nâng, Bão 4s + Lore #02, Tiền phòng Boss Gương tự xoay + Đại Bác liên thông 2 chiều với Hub, và Đấu trường Boss rộng 28×14). Trong `Room_LVL03_04_BossArena` mình đã chừa sẵn placeholder `[SLOT_HUY]_WindCoreBoss` tại `(113, 26, 0)` cùng `WindZone_BossVortex` (tắt sẵn Phase 1), 2 gương `BossMirror_Left`/`Right` và `SealGate_LVL03_AFTER_BOSS` để Huy nối vào `WindCoreBoss` và làm Art Pass nha!"*
