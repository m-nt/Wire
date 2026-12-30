using System;
using UnityEngine;

namespace Wire.Examples
{
    public class SoundManager : MonoBehaviour {
        [SerializeField] private WireLink healthLink;
        [SerializeField] private AudioClip clip;
        [SerializeField] private AudioSource source;
        void Awake() {
            healthLink.Observe<HealthStatus>(OnHealth);
        }

        private void OnHealth(HealthStatus status)
        {
            source.PlayOneShot(clip);
        }
    }
}
