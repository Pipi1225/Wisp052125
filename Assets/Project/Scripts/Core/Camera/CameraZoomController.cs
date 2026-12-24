using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using CradleOfLight.Environment.Puzzles;

namespace CradleOfLight.Core.CameraSystem
{
    /// <summary>
    /// Controls dynamic zoom for the 2D Orthographic camera:
    /// zooms in +10% (baseOrthoSize * 0.9f) during Bullet Time / NPC dialogue,
    /// zooms out -15% (baseOrthoSize * 1.15f) inside Boss arenas,
    /// and automatically zooms to fit the full room while RadiantBloom is flaring.
    /// </summary>
    public class CameraZoomController : MonoBehaviour
    {
        public static CameraZoomController Instance { get; private set; }

        [Header("Camera & Base Size")]
        [SerializeField] private UnityEngine.Camera cam;
        [SerializeField, Min(0.5f)] private float baseOrthoSize = 5.0f;
        [SerializeField] private bool useCurrentOrthoAsBaseOnAwake = false;

        [Header("Dynamic Zoom Multipliers")]
        [SerializeField] private float bulletTimeMultiplier = 0.9f;  // Zoom in +10%
        [SerializeField] private float bossArenaMultiplier = 1.15f;  // Zoom out -15%
        [SerializeField, Min(0.1f)] private float zoomSmoothSpeed = 6.0f;

        [Header("Radiant Bloom Room Overview")]
        [SerializeField] private bool enableRadiantBloomRoomOverview = true;
        [SerializeField] private bool centerCameraOnRoomDuringBloom = true;
        [SerializeField] private bool keepFullRoomOnBulletTime = true;
        [SerializeField, Min(0f)] private float roomOverviewPadding = 0.5f;
        [SerializeField, Min(0.1f)] private float roomOverviewZoomSpeed = 3.5f;
        [SerializeField, Min(0.05f)] private float roomOverviewPanSmoothTime = 0.25f;
        [SerializeField, Min(0f)] private float roomExitMargin = 1.5f;

        private struct BloomBinding
        {
            public RadiantBloom Bloom;
            public BoxCollider2D RoomCollider;
            public Action<BloomState> Handler;
        }

        private readonly List<BloomBinding> bloomBindings = new List<BloomBinding>();

        private CameraFollow2D cachedFollow;
        private RadiantBloom activeOverviewBloom;
        private BoxCollider2D activeOverviewRoomCollider;

        private bool isBulletTimeZoomed;
        private bool isBossArenaZoomed;
        private bool isBossRoomOverviewActive;
        private BoxCollider2D activeBossRoomCollider;
        private bool centerBossRoomOverview = true;
        private bool isRoomOverviewActive;
        private float roomOverviewOrthoSize;
        private float targetOrthoSize;

        public float BaseOrthoSize => baseOrthoSize;
        public float TargetOrthoSize => targetOrthoSize;
        public bool IsRoomOverviewActive => isRoomOverviewActive || isBossRoomOverviewActive;

        private void Awake()
        {
            Instance = this;
            if (cam == null) cam = GetComponent<UnityEngine.Camera>();
            if (cam == null) cam = UnityEngine.Camera.main;
            cachedFollow = GetComponent<CameraFollow2D>();

            if (useCurrentOrthoAsBaseOnAwake && cam != null)
            {
                baseOrthoSize = cam.orthographicSize;
            }

            targetOrthoSize = baseOrthoSize;
            if (cam != null)
            {
                cam.orthographicSize = baseOrthoSize;
            }
        }

        private void Start()
        {
            if (GameManager.Instance != null)
            {
                GameManager.Instance.OnBulletTimeChanged += ZoomBulletTime;
            }

            SceneManager.sceneLoaded += HandleSceneLoaded;
            RefreshRadiantBloomBindings();
        }

        private void OnDestroy()
        {
            if (GameManager.Instance != null)
            {
                GameManager.Instance.OnBulletTimeChanged -= ZoomBulletTime;
            }

            SceneManager.sceneLoaded -= HandleSceneLoaded;
            UnbindAllRadiantBlooms();
            ClearRoomOverview();

            if (Instance == this) Instance = null;
        }

        private void LateUpdate()
        {
            if (cam == null) return;

            UpdateRoomOverviewState();

            float dt = Time.unscaledDeltaTime;
            if (dt <= 0f) return;

            float activeSmoothSpeed = (isRoomOverviewActive || isBossRoomOverviewActive) ? roomOverviewZoomSpeed : zoomSmoothSpeed;
            cam.orthographicSize = Mathf.Lerp(cam.orthographicSize, targetOrthoSize, 1f - Mathf.Exp(-activeSmoothSpeed * dt));
        }

        /// <summary>Zooms in +10% (baseOrthoSize * 0.9f) during Bullet Time or NPC dialogue.</summary>
        public void ZoomBulletTime(bool inBulletTime)
        {
            isBulletTimeZoomed = inBulletTime;
            RecalculateTargetZoom();
        }

        /// <summary>Zooms out -15% (baseOrthoSize * 1.15f) to widen visibility during Boss fights.</summary>
        public void ZoomBossArena(bool inArena)
        {
            isBossArenaZoomed = inArena;
            RecalculateTargetZoom();
        }

        /// <summary>
        /// Smoothly zooms the camera out to fit the entire Boss room collider and optionally centers on the room.
        /// Used during the Boss intro cinematic and throughout the Boss encounter.
        /// </summary>
        public void EnterBossRoomOverview(BoxCollider2D roomCollider, bool centerOnRoom = true)
        {
            if (roomCollider == null)
            {
                ZoomBossArena(true);
                return;
            }

            activeBossRoomCollider = roomCollider;
            centerBossRoomOverview = centerOnRoom;
            isBossRoomOverviewActive = true;
            roomOverviewOrthoSize = ComputeFitOrthoSize(roomCollider.bounds);
            RecalculateTargetZoom();

            if (centerOnRoom)
            {
                CameraFollow2D follow = cachedFollow != null ? cachedFollow : CameraFollow2D.Instance;
                follow?.SetFocusOverride(roomCollider.bounds.center, roomOverviewPanSmoothTime);
            }
        }

        /// <summary>Exits full-room Boss overview mode and smoothly returns the camera to follow the Player.</summary>
        public void ExitBossRoomOverview()
        {
            bool wasActive = isBossRoomOverviewActive;
            isBossRoomOverviewActive = false;
            activeBossRoomCollider = null;
            isBossArenaZoomed = false;

            if (wasActive && !isRoomOverviewActive)
            {
                CameraFollow2D follow = cachedFollow != null ? cachedFollow : CameraFollow2D.Instance;
                follow?.ClearFocusOverride();
            }

            RecalculateTargetZoom();
        }

        public void SetBaseOrthoSize(float newBaseSize, bool snapImmediately = false)
        {
            baseOrthoSize = Mathf.Max(0.5f, newBaseSize);
            RecalculateTargetZoom();

            if (snapImmediately && cam != null)
            {
                cam.orthographicSize = targetOrthoSize;
            }
        }

        /// <summary>Scans and subscribes to all RadiantBloom instances in the current scene.</summary>
        public void RefreshRadiantBloomBindings()
        {
            UnbindAllRadiantBlooms();
            if (!enableRadiantBloomRoomOverview) return;

            RadiantBloom[] blooms = FindObjectsByType<RadiantBloom>();
            for (int i = 0; i < blooms.Length; i++)
            {
                RadiantBloom bloom = blooms[i];
                if (bloom == null) continue;

                BoxCollider2D roomCol = FindRoomColliderForBloom(bloom);
                Action<BloomState> handler = state => HandleBloomStateChanged(bloom, state);
                bloom.OnBloomStateChanged += handler;
                bloomBindings.Add(new BloomBinding
                {
                    Bloom = bloom,
                    RoomCollider = roomCol,
                    Handler = handler
                });
            }
        }

        /// <summary>Exits room overview mode and returns the camera to follow the Wisp.</summary>
        public void ClearRoomOverview()
        {
            bool wasActive = isRoomOverviewActive;
            isRoomOverviewActive = false;
            activeOverviewBloom = null;
            activeOverviewRoomCollider = null;

            if (wasActive)
            {
                CameraFollow2D follow = cachedFollow != null ? cachedFollow : CameraFollow2D.Instance;
                follow?.ClearFocusOverride();
                RecalculateTargetZoom();
            }
        }

        private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            ExitBossRoomOverview();
            ClearRoomOverview();
            RefreshRadiantBloomBindings();
        }

        private void UnbindAllRadiantBlooms()
        {
            for (int i = 0; i < bloomBindings.Count; i++)
            {
                if (bloomBindings[i].Bloom != null)
                {
                    bloomBindings[i].Bloom.OnBloomStateChanged -= bloomBindings[i].Handler;
                }
            }
            bloomBindings.Clear();
        }

        private void HandleBloomStateChanged(RadiantBloom bloom, BloomState newState)
        {
            if (!enableRadiantBloomRoomOverview || bloom == null) return;

            if (newState == BloomState.FlareActive)
            {
                BoxCollider2D roomCollider = GetRoomColliderForBloom(bloom);
                if (roomCollider == null) return;

                if (IsPlayerInsideBounds(roomCollider.bounds, roomExitMargin))
                {
                    ActivateRoomOverview(bloom, roomCollider);
                }
            }
            else if (bloom == activeOverviewBloom)
            {
                ClearRoomOverview();
            }
        }

        private void ActivateRoomOverview(RadiantBloom bloom, BoxCollider2D roomCollider)
        {
            activeOverviewBloom = bloom;
            activeOverviewRoomCollider = roomCollider;
            isRoomOverviewActive = true;
            roomOverviewOrthoSize = ComputeFitOrthoSize(roomCollider.bounds);
            RecalculateTargetZoom();

            if (centerCameraOnRoomDuringBloom)
            {
                CameraFollow2D follow = cachedFollow != null ? cachedFollow : CameraFollow2D.Instance;
                follow?.SetFocusOverride(roomCollider.bounds.center, roomOverviewPanSmoothTime);
            }
        }

        private void UpdateRoomOverviewState()
        {
            if (isBossRoomOverviewActive)
            {
                if (activeBossRoomCollider == null)
                {
                    ExitBossRoomOverview();
                }
                else
                {
                    roomOverviewOrthoSize = ComputeFitOrthoSize(activeBossRoomCollider.bounds);
                    RecalculateTargetZoom();

                    if (centerBossRoomOverview)
                    {
                        CameraFollow2D follow = cachedFollow != null ? cachedFollow : CameraFollow2D.Instance;
                        follow?.SetFocusOverride(activeBossRoomCollider.bounds.center, roomOverviewPanSmoothTime);
                    }
                    return;
                }
            }

            if (!enableRadiantBloomRoomOverview)
            {
                if (isRoomOverviewActive) ClearRoomOverview();
                return;
            }

            if (isRoomOverviewActive)
            {
                if (activeOverviewBloom == null ||
                    activeOverviewRoomCollider == null ||
                    activeOverviewBloom.State != BloomState.FlareActive ||
                    !IsPlayerInsideBounds(activeOverviewRoomCollider.bounds, roomExitMargin))
                {
                    ClearRoomOverview();
                }
                else
                {
                    roomOverviewOrthoSize = ComputeFitOrthoSize(activeOverviewRoomCollider.bounds);
                    RecalculateTargetZoom();

                    if (centerCameraOnRoomDuringBloom)
                    {
                        CameraFollow2D follow = cachedFollow != null ? cachedFollow : CameraFollow2D.Instance;
                        follow?.SetFocusOverride(activeOverviewRoomCollider.bounds.center, roomOverviewPanSmoothTime);
                    }
                    return;
                }
            }

            // If the player re-enters the room while Radiant Bloom is still active -> automatically zoom back out
            for (int i = 0; i < bloomBindings.Count; i++)
            {
                RadiantBloom bloom = bloomBindings[i].Bloom;
                if (bloom == null || bloom.State != BloomState.FlareActive) continue;

                BoxCollider2D roomCollider = bloomBindings[i].RoomCollider;
                if (roomCollider == null)
                {
                    roomCollider = FindRoomColliderForBloom(bloom);
                    if (roomCollider == null) continue;

                    BloomBinding updated = bloomBindings[i];
                    updated.RoomCollider = roomCollider;
                    bloomBindings[i] = updated;
                }

                // Use margin = 0 on re-entry (hysteresis with roomExitMargin on exit) to prevent jitter at doorways
                if (IsPlayerInsideBounds(roomCollider.bounds, 0f))
                {
                    ActivateRoomOverview(bloom, roomCollider);
                    return;
                }
            }
        }

        private bool IsPlayerInsideBounds(Bounds roomBounds, float margin)
        {
            CameraFollow2D follow = cachedFollow != null ? cachedFollow : CameraFollow2D.Instance;
            Transform player = follow != null ? follow.TargetPlayer : null;
            if (player == null) return true;

            Vector3 p = player.position;
            return p.x >= roomBounds.min.x - margin &&
                   p.x <= roomBounds.max.x + margin &&
                   p.y >= roomBounds.min.y - margin &&
                   p.y <= roomBounds.max.y + margin;
        }

        private BoxCollider2D GetRoomColliderForBloom(RadiantBloom bloom)
        {
            for (int i = 0; i < bloomBindings.Count; i++)
            {
                if (bloomBindings[i].Bloom == bloom && bloomBindings[i].RoomCollider != null)
                {
                    return bloomBindings[i].RoomCollider;
                }
            }

            return FindRoomColliderForBloom(bloom);
        }

        private BoxCollider2D FindRoomColliderForBloom(RadiantBloom bloom)
        {
            RoomController parentRoom = bloom.GetComponentInParent<RoomController>();
            if (parentRoom != null && parentRoom.TryGetComponent<BoxCollider2D>(out var parentCol))
            {
                return parentCol;
            }

            Vector3 bloomPos = bloom.transform.position;
            RoomController[] rooms = FindObjectsByType<RoomController>();
            for (int i = 0; i < rooms.Length; i++)
            {
                if (rooms[i] == null || !rooms[i].TryGetComponent<BoxCollider2D>(out var col)) continue;
                Bounds b = col.bounds;
                if (bloomPos.x >= b.min.x && bloomPos.x <= b.max.x &&
                    bloomPos.y >= b.min.y && bloomPos.y <= b.max.y)
                {
                    return col;
                }
            }

            return null;
        }

        private float ComputeFitOrthoSize(Bounds roomBounds)
        {
            float aspect = (cam != null && cam.aspect > 0.01f) ? cam.aspect : (16f / 9f);
            float halfHeight = roomBounds.extents.y;
            float halfHeightForWidth = roomBounds.extents.x / aspect;
            float fitSize = Mathf.Max(halfHeight, halfHeightForWidth) + roomOverviewPadding;
            return Mathf.Max(baseOrthoSize, fitSize);
        }

        private void RecalculateTargetZoom()
        {
            if (isRoomOverviewActive || isBossRoomOverviewActive)
            {
                float overviewTarget = roomOverviewOrthoSize;
                if (!keepFullRoomOnBulletTime && isBulletTimeZoomed)
                {
                    overviewTarget *= bulletTimeMultiplier;
                }

                targetOrthoSize = overviewTarget;
                return;
            }

            float mult = 1.0f;
            if (isBossArenaZoomed) mult *= bossArenaMultiplier;
            if (isBulletTimeZoomed) mult *= bulletTimeMultiplier;

            targetOrthoSize = baseOrthoSize * mult;
        }
    }
}
