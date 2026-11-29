namespace CradleOfLight.Environment.Interfaces
{
    public interface IInteractable
    {
        /// <summary>Nhãn hiển thị trên UI (VD: "[F] Vặn cần xoay", "[F] Use Cannon", "Giữ [F] Giải cứu")</summary>
        string InteractionPrompt { get; }

        /// <summary>0f = bấm [F] ăn ngay; >0f = nhấn giữ [F] (VD: 2.0f cho ShadowCage)</summary>
        float HoldDuration { get; }

        void Interact();
        void Highlight(bool state);
    }
}