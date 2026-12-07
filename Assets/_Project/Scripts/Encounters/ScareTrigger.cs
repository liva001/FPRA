using System.Collections;
using FfhfTelemetry;
using UnityEngine;

namespace FfhfGame.Encounters
{
    /// <summary>
    /// Satu SCARE per encounter pada offset waktu tetap (§2.2), bukan acak.
    /// Bunyi dibuat prosedural supaya tidak ada aset pihak ketiga (§3).
    /// </summary>
    public class ScareTrigger : MonoBehaviour
    {
        public string kind = "visual";
        public Light flashLight;
        public AudioSource audioSource;
        public GameObject scareProp;
        public float propSeconds = 0.35f;
        public float flashPeak = 6f;

        bool _fired;
        float _baseIntensity;
        float _seed = 12345f;

        void Awake()
        {
            if (flashLight != null) _baseIntensity = flashLight.intensity;
            if (scareProp != null) scareProp.SetActive(false);
            if (audioSource == null) audioSource = GetComponent<AudioSource>();
        }

        public void ResetForEncounter()
        {
            _fired = false;
            if (scareProp != null) scareProp.SetActive(false);
            if (flashLight != null) flashLight.intensity = _baseIntensity;
        }

        public void FireOnce()
        {
            if (_fired) return;
            _fired = true;

            Telemetry.Event("SCARE", TelemetryState.CurrentEncounter, new JD().S("kind", kind));

            if (flashLight != null) StartCoroutine(FlashRoutine());
            if (scareProp != null) StartCoroutine(PropRoutine());
            PlayNoise();
        }

        IEnumerator FlashRoutine()
        {
            float peak = _baseIntensity + flashPeak;
            flashLight.intensity = peak;
            yield return new WaitForSecondsRealtime(0.12f);
            flashLight.intensity = _baseIntensity;
        }

        IEnumerator PropRoutine()
        {
            scareProp.SetActive(true);
            yield return new WaitForSecondsRealtime(propSeconds);
            scareProp.SetActive(false);
        }

        void PlayNoise()
        {
            if (audioSource == null) return;

            const int sampleRate = 44100;
            const float seconds = 0.35f;
            int count = Mathf.CeilToInt(sampleRate * seconds);
            var samples = new float[count];
            float value = _seed;
            for (int i = 0; i < count; i++)
            {
                value = Mathf.Repeat(value * 1.618034f + 0.3f, 1f);
                float noise = value * 2f - 1f;
                float env = 1f - (float)i / count;
                samples[i] = noise * env * env * 0.6f;
            }
            var clip = AudioClip.Create("scare_noise", count, 1, sampleRate, false);
            clip.SetData(samples, 0);
            audioSource.PlayOneShot(clip, 0.8f);
        }
    }
}
