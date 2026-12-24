using UnityEngine;
using UnityEngine.UI;

namespace Nurmadog
{
    /// <summary>Volume slider wired to the AudioManager.</summary>
    public class VolumeSetting : MonoBehaviour
    {
        [SerializeField] private Slider slider;

        private void Start()
        {
            if (slider == null) return;
            slider.value = PlayerProfile.Volume;
            slider.onValueChanged.AddListener(OnChanged);
            OnChanged(slider.value);
        }

        private void OnChanged(float v)
        {
            PlayerProfile.Volume = v;
            PlayerProfile.Save();
            if (AudioManager.Instance != null) AudioManager.Instance.SetMasterVolume(v);
        }
    }
}
