using UnityEngine;

namespace BaranovichiGTA
{
    /// <summary>
    /// Реалистичная физика автомобиля в Unity на базе WheelCollider + 5-ступенчатая КПП.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public class CarPhysicsController : MonoBehaviour
    {
        [Header("Wheel Colliders")]
        public WheelCollider wheelFL;
        public WheelCollider wheelFR;
        public WheelCollider wheelRL;
        public WheelCollider wheelRR;

        [Header("Engine & Steering")]
        public float maxMotorTorque = 1650f;
        public float maxBrakeTorque = 3200f;
        public float maxSteerAngle = 32f;
        public float maxSpeedKmh = 185f;
        public bool isPlayerDriving;

        public float CurrentSpeedKmh { get; private set; }
        public int CurrentGear { get; private set; } = 1;

        private Rigidbody rb;
        private readonly float[] gearThresholds = { 42f, 80f, 122f, 160f, 195f };

        private void Awake()
        {
            rb = GetComponent<Rigidbody>();
            rb.centerOfMass = new Vector3(0f, -0.35f, 0f); // низкий центр тяжести против переворачивания
        }

        private void FixedUpdate()
        {
            CurrentSpeedKmh = rb.linearVelocity.magnitude * 3.6f;

            if (!isPlayerDriving)
            {
                ApplyBrakes(400f);
                return;
            }

            float v = Input.GetAxis("Vertical");
            float h = Input.GetAxis("Horizontal");
            bool handbrake = Input.GetKey(KeyCode.Space);

            // 5-ступенчатая КПП
            CurrentGear = 1;
            for (int i = 0; i < gearThresholds.Length; i++)
            {
                if (CurrentSpeedKmh > gearThresholds[i]) CurrentGear = Mathf.Min(5, i + 2);
            }

            float steer = h * Mathf.Lerp(maxSteerAngle, maxSteerAngle * 0.45f, CurrentSpeedKmh / maxSpeedKmh);
            if (wheelFL) wheelFL.steerAngle = steer;
            if (wheelFR) wheelFR.steerAngle = steer;

            float torque = (CurrentSpeedKmh < maxSpeedKmh) ? v * maxMotorTorque : 0f;
            if (wheelRL) wheelRL.motorTorque = torque;
            if (wheelRR) wheelRR.motorTorque = torque;

            ApplyBrakes(handbrake ? maxBrakeTorque : 0f);
        }

        private void ApplyBrakes(float brake)
        {
            if (wheelFL) wheelFL.brakeTorque = brake * 0.5f;
            if (wheelFR) wheelFR.brakeTorque = brake * 0.5f;
            if (wheelRL) wheelRL.brakeTorque = brake;
            if (wheelRR) wheelRR.brakeTorque = brake;
        }
    }
}
