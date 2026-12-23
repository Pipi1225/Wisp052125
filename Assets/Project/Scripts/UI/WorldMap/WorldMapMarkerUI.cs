using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using CradleOfLight.Environment.Interactables;

namespace CradleOfLight.UI.WorldMap
{
    /// <summary>
    /// Individual landmark marker rendered on top of the World Map.
    /// Displays main icon, optional completion checkmark badge, and pulsing selection ring
    /// when acting as an interactive Travel Cannon destination.
    /// </summary>
    public class WorldMapMarkerUI : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        [SerializeField] private Image iconImage;
        [SerializeField] private Image checkBadgeImage;
        [SerializeField] private Image highlightRingImage;
        [SerializeField] private Button clickButton;

        private MapMarkerData markerData;
        private CannonStationSO cannonStation;
        private string tooltipTitle;
        private string tooltipStatus;
        private bool isPulsing = false;
        private bool isSelected = false;
        private float baseScale = 1f;

        private Action<WorldMapMarkerUI> onClicked;
        private Action<WorldMapMarkerUI> onHoverEnter;
        private Action<WorldMapMarkerUI> onHoverExit;

        public MapMarkerData Data => markerData;
        public CannonStationSO CannonStation => cannonStation;
        public string TooltipTitle => tooltipTitle;
        public string TooltipStatus => tooltipStatus;
        public RectTransform RectTransform => transform as RectTransform;

        public void InitializeRefs(Image icon, Image checkBadge, Image ring, Button button)
        {
            iconImage = icon;
            checkBadgeImage = checkBadge;
            highlightRingImage = ring;
            clickButton = button;
        }

        public void Setup(
            MapMarkerData data,
            Sprite iconSprite,
            Sprite checkSprite,
            bool showCheckBadge,
            Color iconTint,
            string title,
            string status,
            bool clickable,
            bool pulseRing,
            Color ringColor,
            CannonStationSO station,
            Action<WorldMapMarkerUI> clickCallback,
            Action<WorldMapMarkerUI> hoverEnterCallback,
            Action<WorldMapMarkerUI> hoverExitCallback)
        {
            markerData = data;
            cannonStation = station;
            tooltipTitle = title;
            tooltipStatus = status;
            isPulsing = pulseRing;
            isSelected = false;
            baseScale = clickable ? 1.15f : 1.0f;

            onClicked = clickCallback;
            onHoverEnter = hoverEnterCallback;
            onHoverExit = hoverExitCallback;

            if (iconImage != null)
            {
                iconImage.sprite = iconSprite;
                iconImage.color = iconTint;
                iconImage.preserveAspect = true;
            }

            if (checkBadgeImage != null)
            {
                checkBadgeImage.sprite = checkSprite;
                checkBadgeImage.gameObject.SetActive(showCheckBadge && checkSprite != null);
            }

            if (highlightRingImage != null)
            {
                highlightRingImage.color = ringColor;
                highlightRingImage.gameObject.SetActive(pulseRing || isSelected);
            }

            if (clickButton != null)
            {
                clickButton.interactable = clickable;
                clickButton.onClick.RemoveAllListeners();
                if (clickable)
                {
                    clickButton.onClick.AddListener(HandleClick);
                }
            }

            transform.localScale = Vector3.one * baseScale;
        }

        public void SetSelected(bool selected, Color selectedColor)
        {
            isSelected = selected;
            if (highlightRingImage != null)
            {
                if (selected)
                {
                    highlightRingImage.color = selectedColor;
                    highlightRingImage.gameObject.SetActive(true);
                }
                else
                {
                    highlightRingImage.gameObject.SetActive(isPulsing);
                }
            }
            transform.localScale = Vector3.one * (selected ? baseScale * 1.25f : baseScale);
        }

        private void Update()
        {
            if (highlightRingImage == null || !highlightRingImage.gameObject.activeSelf) return;

            if (isSelected)
            {
                float s = 1.15f + 0.12f * Mathf.Sin(Time.unscaledTime * 7f);
                highlightRingImage.rectTransform.localScale = Vector3.one * s;
            }
            else if (isPulsing)
            {
                float s = 1.0f + 0.16f * ((Mathf.Sin(Time.unscaledTime * 4.5f) + 1f) * 0.5f);
                highlightRingImage.rectTransform.localScale = Vector3.one * s;
            }
        }

        private void HandleClick()
        {
            onClicked?.Invoke(this);
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            if (!isSelected) transform.localScale = Vector3.one * (baseScale * 1.18f);
            onHoverEnter?.Invoke(this);
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            if (!isSelected) transform.localScale = Vector3.one * baseScale;
            onHoverExit?.Invoke(this);
        }
    }
}
