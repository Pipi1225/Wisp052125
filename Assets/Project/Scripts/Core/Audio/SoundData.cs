using UnityEngine;

namespace CradleOfLight.Core.Audio
{
    /// <summary>
    /// ScriptableObject cấu hình từng âm thanh SFX / BGM (Assets/Project/ScriptableObjects/Audio/).
    /// </summary>
    [CreateAssetMenu(fileName = "NewSoundData", menuName = "CradleOfLight/Audio/SoundData")]
    public class SoundData : ScriptableObject
    {
        public string soundID = "SFX_CrystalPing";
        public AudioClip clip;
        [Range(0f, 1f)] public float volume = 1.0f;
        [Range(0.5f, 1.5f)] public float pitch = 1.0f;
        public bool isLooping = false;
    }
}
