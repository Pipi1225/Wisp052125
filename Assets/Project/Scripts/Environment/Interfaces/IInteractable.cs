namespace CradleOfLight.Environment.Interfaces
{
    public interface IInteractable
    {
        /// <summary>Label shown on UI (e.g. "[F] Turn Crank", "[F] Use Cannon", "Hold [F] Rescue")</summary>
        string InteractionPrompt { get; }

        /// <summary>0f = instant tap [F]; >0f = hold [F] (e.g. 2.0f for ShadowCage)</summary>
        float HoldDuration { get; }

        void Interact();
        void Highlight(bool state);
    }
}