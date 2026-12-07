using FfhfTelemetry;
using UnityEngine;

namespace FfhfGame.Player
{
    /// <summary>
    /// Pandangan pemain: mouse look dengan sensitivitas dari Pengaturan,
    /// pitch dibatasi ±89°, kursor terkunci saat bermain dan lepas saat jeda.
    ///
    /// Yaw diputar pada badan pemain (bukan hanya kamera) supaya arah gerak dan
    /// arah pandang selalu sama — perbedaan kecil di sini bisa membuat `move`
    /// dan `rot` di log tidak sepadan.
    /// </summary>
    public class PlayerLook : MonoBehaviour
    {
        [Header("Referensi")]
        public Transform cameraTransform;

        [Header("Pengaturan saat ini (tercatat di meta)")]
        public float sensitivity = 1f;
        public bool invertY = false;

        [Header("Batas")]
        public float pitchLimit = 89f;

        public bool allowMouseInput = true;

        float _yaw;
        float _pitch;

        void Awake()
        {
            if (cameraTransform == null)
            {
                var cam = GetComponentInChildren<Camera>(true);
                if (cam != null) cameraTransform = cam.transform;
            }

            var th = TelemetrySettings.Active;
            pitchLimit = th.pitchLimit;
            sensitivity = Mathf.Clamp(SessionSensitivity(), th.mouseSensitivityMin, th.mouseSensitivityMax);
            invertY = SessionInvert();
            _yaw = transform.eulerAngles.y;
            _pitch = 0f;
            Apply();
        }

        float SessionSensitivity()
        {
            return FfhfGame.Core.SessionConfig.MouseSensitivity <= 0f
                ? 1f
                : FfhfGame.Core.SessionConfig.MouseSensitivity;
        }

        bool SessionInvert() => FfhfGame.Core.SessionConfig.InvertY;

        void Update()
        {
            if (!allowMouseInput)
            {
                Apply();
                return;
            }

            if (Cursor.lockState != CursorLockMode.Locked) return;

#if ENABLE_LEGACY_INPUT_MANAGER
            float mx = Input.GetAxisRaw("Mouse X") * sensitivity;
            float my = Input.GetAxisRaw("Mouse Y") * sensitivity;
            _yaw += mx;
            _pitch += invertY ? my : -my;
            _pitch = Mathf.Clamp(_pitch, -pitchLimit, pitchLimit);
#else
            _pitch = Mathf.Clamp(_pitch, -pitchLimit, pitchLimit);
#endif
            Apply();
        }

        void Apply()
        {
            _yaw = Mathf.Repeat(_yaw, 360f);
            // Jaga nilai yaw tetap < 359,9° supaya pembulatan dua desimal di logger
            // tidak pernah menghasilkan "360.00" (di luar kontrak [0,360)).
            if (_yaw > 359.9f) _yaw = 0f;
            transform.localRotation = Quaternion.Euler(0f, _yaw, 0f);
            if (cameraTransform != null)
                cameraTransform.localRotation = Quaternion.Euler(_pitch, 0f, 0f);
        }

        /// <summary>Dipakai respawn dan AutoPilot.</summary>
        public void SetYawPitch(float yaw, float pitch)
        {
            _yaw = Mathf.Repeat(yaw, 360f);
            _pitch = Mathf.Clamp(pitch, -pitchLimit, pitchLimit);
            Apply();
        }

        public float Yaw => _yaw;
        public float Pitch => _pitch;

        /// <summary>Putar relatif (derajat) — dipakai AutoPilot untuk meniru mouse.</summary>
        public void AddLook(float deltaYaw, float deltaPitch)
        {
            _yaw += deltaYaw;
            _pitch = Mathf.Clamp(_pitch + deltaPitch, -pitchLimit, pitchLimit);
            Apply();
        }

        public void SetSensitivity(float value)
        {
            sensitivity = Mathf.Clamp(value,
                TelemetrySettings.Active.mouseSensitivityMin,
                TelemetrySettings.Active.mouseSensitivityMax);
        }

        public void SetInvertY(bool value)
        {
            invertY = value;
        }
    }
}
