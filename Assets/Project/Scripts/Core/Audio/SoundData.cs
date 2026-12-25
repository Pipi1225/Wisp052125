using UnityEngine;

namespace CradleOfLight.Core.Audio
{
    /// <summary>
    /// ScriptableObject configuring individual SFX / BGM clips (Assets/Project/ScriptableObjects/Audio/).
    /// </summary>
    [CreateAssetMenu(fileName = "NewSoundData", menuName = "Cradle of Light/Audio/SoundData")]
    public class SoundData : ScriptableObject
    {
        public string soundID = "SFX_CrystalPing";
        public AudioClip clip;
        [Range(0f, 1f)] public float volume = 1.0f;
        [Range(0.5f, 1.5f)] public float pitch = 1.0f;
        public bool isLooping = false;

        [Header("Trim SFX (Leave 0 to play full clip)")]
        [Min(0f)] public float startTime = 0f;
        [Min(0f)] public float maxDuration = 0f;
        [Min(0f)] public float fadeOutDuration = 0.15f;
    }
}
