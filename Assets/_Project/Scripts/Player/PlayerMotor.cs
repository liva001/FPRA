using FfhfTelemetry;
using UnityEngine;

namespace FfhfGame.Player
{
    /// <summary>
    /// Gerak pemain: jalan 2,8 m/s, lari 4,2 m/s (Shift), tanpa stamina.
    /// Tanpa stamina karena setiap keputusan tambahan (kapan berhenti, kapan menabung
    /// tenaga) mengaburkan makna "flight" yang diukur.
    ///
    /// Rigidbody + kapsul (bukan CharacterController) sesuai §7.3: rotasi dibekukan,
    /// friksi nol supaya pemain tidak menempel di dinding, dan gerak diterapkan di
    /// FixedUpdate agar tidak menembus dinding.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    [RequireComponent(typeof(CapsuleCollider))]
    public class PlayerMotor : MonoBehaviour
    {
        [Header("Kecepatan (nilai desain §7.3)")]
        public float walkSpeed = 2.8f;
        public float runSpeed = 4.2f;
        public KeyCode runKey = KeyCode.LeftShift;

        [Header("Mode eksternal (AutoPilot QA)")]
        public bool externalInputEnabled = false;
        public Vector2 ExternalMove = Vector2.zero;
        public bool ExternalRun = false;

        public float CurrentInputMagnitude { get; private set; }
        public bool IsRunning { get; private set; }

        Rigidbody _rb;
        CapsuleCollider _capsule;
        float _inputMagnitude;

        void Awake()
        {
            _rb = GetComponent<Rigidbody>();
            _rb.freezeRotation = true;
            _rb.useGravity = true;
            _rb.interpolation = RigidbodyInterpolation.Interpolate;
            _rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;

            _capsule = GetComponent<CapsuleCollider>();
            _capsule.height = 1.8f;
            _capsule.radius = 0.3f;
            _capsule.center = new Vector3(0f, 0.9f, 0f);

            var noFriction = new PhysicMaterial("PlayerNoFriction")
            {
                dynamicFriction = 0f,
                staticFriction = 0f,
                frictionCombine = PhysicMaterialCombine.Minimum,
                bounciness = 0f,
                bounceCombine = PhysicMaterialCombine.Minimum
            };
            _capsule.material = noFriction;

            var th = TelemetrySettings.Active;
            walkSpeed = th.walkSpeed;
            runSpeed = th.runSpeed;
        }

        void Update()
        {
            Vector2 input = Vector2.zero;
            bool run = false;

            if (externalInputEnabled)
            {
                input = ExternalMove;
                run = ExternalRun;
            }
            else
            {
#if ENABLE_LEGACY_INPUT_MANAGER
                input = new Vector2(Input.GetAxisRaw("Horizontal"), Input.GetAxisRaw("Vertical"));
                if (input.sqrMagnitude > 1f) input.Normalize();
                run = Input.GetKey(runKey);
#else
                input = Vector2.zero;
#endif
            }

            _inputMagnitude = Mathf.Clamp01(input.magnitude);
            CurrentInputMagnitude = _inputMagnitude;
            IsRunning = run && _inputMagnitude > 0.1f;
        }

        void FixedUpdate()
        {
            float speed = IsRunning ? runSpeed : walkSpeed;
            Vector3 desired = Vector3.zero;

            if (_inputMagnitude > 0.001f)
            {
                Vector3 dir = new Vector3(ExternalMoveOrInput().x, 0f, ExternalMoveOrInput().y);
                dir = transform.TransformDirection(dir.normalized);
                desired = dir * (speed * _inputMagnitude);
            }

            Vector3 velocity = _rb.velocity;
            velocity.x = desired.x;
            velocity.z = desired.z;
            _rb.velocity = velocity;
        }

        Vector2 ExternalMoveOrInput()
        {
            // Input mentah disimpan agar arah gerak selalu mengikuti pandangan.
            if (externalInputEnabled) return ExternalMove;
#if ENABLE_LEGACY_INPUT_MANAGER
            Vector2 input = new Vector2(Input.GetAxisRaw("Horizontal"), Input.GetAxisRaw("Vertical"));
            if (input.sqrMagnitude > 1f) input.Normalize();
            return input;
#else
            return Vector2.zero;
#endif
        }

        /// <summary>AutoPilot memakai ini untuk menggerakkan pemain secara deterministik.</summary>
        public void SetExternalInput(Vector2 input, bool run)
        {
            externalInputEnabled = true;
            ExternalMove = Vector2.ClampMagnitude(input, 1f);
            ExternalRun = run;
        }

        public void ResetMotionState()
        {
            if (_rb != null) _rb.velocity = Vector3.zero;
            ExternalMove = Vector2.zero;
            _inputMagnitude = 0f;
        }
    }
}
