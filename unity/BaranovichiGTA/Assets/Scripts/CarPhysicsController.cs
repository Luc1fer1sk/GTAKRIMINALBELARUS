using UnityEngine;

namespace BaranovichiGTA
{
    /// <summary>
    /// Реалистичная физика автомобиля в Unity: WheelCollider подвеска, 5-ступенчатая КПП,
    /// синхронизация 4 колёс (вращение + поворот), ручник с заносом и вращение руля.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public class CarPhysicsController : MonoBehaviour
    {
        [Header("Wheel Colliders")]
        public WheelCollider wheelFL;
        public WheelCollider wheelFR;
        public WheelCollider wheelRL;
        public WheelCollider wheelRR;

        [Header("Wheel Visuals")]
        public Transform meshFL;
        public Transform meshFR;
        public Transform meshRL;
        public Transform meshRR;

        [Header("Interior")]
        public Transform steeringWheel;
        public TextMesh dashSpeedText;
        public Transform rpmBar;
        public Renderer rpmBarRenderer;

        [Header("Engine & Steering")]
        public float maxMotorTorque = 2400f;
        public float maxBrakeTorque = 4200f;
        public float maxSteerAngle = 34f;
        public float maxSpeedKmh = 185f;
        public bool isPlayerDriving;
        public float carHealth = 100f;

        public BaranovichiNPC npcDriver;
        public readonly System.Collections.Generic.List<BaranovichiNPC> passengers = new System.Collections.Generic.List<BaranovichiNPC>();
        public bool IsTwoWheeler => rb != null && rb.mass < 150f;
        public int MaxPassengers => IsTwoWheeler ? 0 : 3;

        private float hitNpcCooldown = 0f;
        private float deformCooldown = 0f;
        private float currentSteer = 0f;

        public float CurrentSpeedKmh { get; private set; }
        public int CurrentGear { get; private set; } = 1;

        private Rigidbody rb;
        private readonly float[] gearThresholds = { 40f, 78f, 118f, 156f, 192f };

        private void Awake()
        {
            rb = GetComponent<Rigidbody>();
            rb.centerOfMass = new Vector3(0f, rb.mass < 150f ? 0.12f : -0.45f, rb.mass < 150f ? 0f : 0.12f);
            rb.angularDamping = rb.mass < 150f ? 4.0f : 2.6f;
        }

        public Vector3 GetSeatLocalPos(int seatIdx)
        {
            switch (seatIdx)
            {
                case 0: return new Vector3(-0.36f, 0.18f, 0.05f);
                case 1: return new Vector3(0.36f, 0.18f, 0.05f);
                case 2: return new Vector3(-0.36f, 0.18f, -0.68f);
                default: return new Vector3(0.36f, 0.18f, -0.68f);
            }
        }

        public bool TryAddPassenger(BaranovichiNPC npc)
        {
            if (npc == null || IsTwoWheeler || passengers.Count >= MaxPassengers || passengers.Contains(npc)) return false;
            passengers.Add(npc);
            npc.SetBoardedCar(this, passengers.Count);
            return true;
        }

        public void EjectDriver(Vector3 ejectSide)
        {
            if (npcDriver == null) return;
            Vector3 dropPos = transform.position + ejectSide.normalized * 1.95f + Vector3.up * 0.25f;
            npcDriver.ExitCarTo(dropPos, true);
            npcDriver = null;
        }

        public void EjectAllPassengers()
        {
            for (int i = 0; i < passengers.Count; i++)
            {
                if (passengers[i] == null) continue;
                Vector3 side = (i % 2 == 0) ? transform.right : -transform.right;
                passengers[i].ExitCarTo(transform.position + side * 1.9f + Vector3.up * 0.25f, false);
            }
            passengers.Clear();
        }

        private void FixedUpdate()
        {
            if (hitNpcCooldown > 0f) hitNpcCooldown -= Time.fixedDeltaTime;
            if (deformCooldown > 0f) deformCooldown -= Time.fixedDeltaTime;

            CurrentSpeedKmh = rb.linearVelocity.magnitude * 3.6f;

            if (!isPlayerDriving)
            {
                ApplyBrakes(400f);
                return;
            }

            if (!IsTwoWheeler && CurrentSpeedKmh > 20f)
            {
                rb.AddForce(-transform.up * (CurrentSpeedKmh * 14f));
            }

            float v = Input.GetAxis("Vertical");
            float h = Input.GetAxis("Horizontal");
            bool handbrake = Input.GetKey(KeyCode.Space);
            float fwdSpeed = Vector3.Dot(rb.linearVelocity, transform.forward);
            bool brakingAgainstMotion = (fwdSpeed > 1.5f && v < -0.1f) || (fwdSpeed < -1.5f && v > 0.1f);

            CurrentGear = 1;
            for (int i = 0; i < gearThresholds.Length; i++)
            {
                if (CurrentSpeedKmh > gearThresholds[i]) CurrentGear = Mathf.Min(5, i + 2);
            }

            if (dashSpeedText != null)
            {
                string gearStr = v < -0.1f ? "R" : CurrentSpeedKmh < 1f ? "N" : $"D{CurrentGear}";
                dashSpeedText.text = $"{Mathf.RoundToInt(CurrentSpeedKmh)} км/ч  [{gearStr}]";
            }
            if (rpmBar != null)
            {
                float gearMin = CurrentGear <= 1 ? 0f : gearThresholds[CurrentGear - 2];
                float gearMax = gearThresholds[Mathf.Clamp(CurrentGear - 1, 0, gearThresholds.Length - 1)];
                float rpmNorm = Mathf.Clamp01(0.15f + (CurrentSpeedKmh - gearMin) / Mathf.Max(15f, gearMax - gearMin) * 0.85f);
                rpmBar.localScale = new Vector3(0.28f * rpmNorm, 0.025f, 0.02f);
                if (rpmBarRenderer != null)
                {
                    rpmBarRenderer.material.color = rpmNorm > 0.85f ? Color.red : rpmNorm > 0.6f ? Color.yellow : new Color(0.2f, 0.9f, 0.4f);
                }
            }

            float speedT = Mathf.Clamp01(CurrentSpeedKmh / 145f);
            float targetSteer = h * Mathf.Lerp(IsTwoWheeler ? 22f : maxSteerAngle, IsTwoWheeler ? 11f : 6.5f, speedT);
            currentSteer = Mathf.MoveTowards(currentSteer, targetSteer, Time.fixedDeltaTime * 115f);
            if (steeringWheel != null)
            {
                steeringWheel.localRotation = Quaternion.Euler(24f, 0f, -h * 75f);
            }

            if (wheelFL != null && wheelFR != null && wheelRL != null && wheelRR != null)
            {
                wheelFL.steerAngle = currentSteer;
                wheelFR.steerAngle = currentSteer;

                // Сбалансированная тяга (55% перед, 45% зад), без резкого срыва задней оси
                float torque = (!brakingAgainstMotion && CurrentSpeedKmh < maxSpeedKmh) ? v * maxMotorTorque : 0f;
                wheelFL.motorTorque = torque * 0.55f;
                wheelFR.motorTorque = torque * 0.55f;
                wheelRL.motorTorque = torque * 0.45f;
                wheelRR.motorTorque = torque * 0.45f;

                // Стабильное боковое сцепление задней оси (занос только по ручнику Space)
                var sfL = wheelRL.sidewaysFriction;
                var sfR = wheelRR.sidewaysFriction;
                sfL.stiffness = handbrake ? 0.50f : 1.95f;
                sfR.stiffness = handbrake ? 0.50f : 1.95f;
                wheelRL.sidewaysFriction = sfL;
                wheelRR.sidewaysFriction = sfR;

                // Стабилизатор курса (ESP): не даёт машине закручиваться волчком на скорости и кочках
                if (!handbrake)
                {
                    Vector3 av = rb.angularVelocity;
                    float maxYaw = IsTwoWheeler ? 2.2f : 1.85f;
                    if (Mathf.Abs(h) < 0.15f) av.y *= 0.84f;
                    else av.y = Mathf.Clamp(av.y, -maxYaw, maxYaw);
                    rb.angularVelocity = av;
                }

                ApplyBrakes(handbrake ? maxBrakeTorque : brakingAgainstMotion ? maxBrakeTorque * 1.35f : 0f);

                SyncWheel(wheelFL, meshFL);
                SyncWheel(wheelFR, meshFR);
                SyncWheel(wheelRL, meshRL);
                SyncWheel(wheelRR, meshRR);
            }
        }

        private static void SyncWheel(WheelCollider wc, Transform mesh)
        {
            if (wc == null || mesh == null) return;
            wc.GetWorldPose(out Vector3 pos, out Quaternion rot);
            mesh.SetPositionAndRotation(pos, rot);
        }

        private void ApplyBrakes(float brake)
        {
            if (wheelFL) wheelFL.brakeTorque = brake * 0.5f;
            if (wheelFR) wheelFR.brakeTorque = brake * 0.5f;
            if (wheelRL) wheelRL.brakeTorque = brake;
            if (wheelRR) wheelRR.brakeTorque = brake;
        }

        private void OnCollisionEnter(Collision collision)
        {
            float impact = collision.relativeVelocity.magnitude;
            if (impact < 2.2f && CurrentSpeedKmh < 10f) return;
            if (isPlayerDriving && impact > 3.0f) BaranovichiAudioSystem.Instance?.PlayCrash(impact / 16f);

            // 1. Сбитие человека (работает на любой заметной скорости)
            var npc = collision.collider.GetComponentInParent<BaranovichiNPC>();
            if (npc != null && npc.health > 0f && hitNpcCooldown <= 0f)
            {
                hitNpcCooldown = 0.25f;
                float spdFactor = Mathf.Max(CurrentSpeedKmh, impact * 3.6f);
                Vector3 knock = (npc.transform.position - transform.position).normalized * Mathf.Clamp(spdFactor * 0.14f, 1.4f, 5.5f) + Vector3.up * 0.45f;
                npc.TakeDamage(Mathf.Clamp(spdFactor * 2.4f, 25f, 120f), knock);
                if (isPlayerDriving)
                {
                    var pol = FindAnyObjectByType<PoliceSystem>();
                    pol?.AddWanted(npc.role == NPCRole.Police ? 2 : 1, this);
                }
                return;
            }

            // 2. Удар в другую машину трафика — выводим её из kinematic, чтобы она отлетала физически
            var otherTraffic = collision.collider.GetComponentInParent<CityTrafficCar>();
            if (otherTraffic != null && impact > 2.8f)
            {
                otherTraffic.OnCrashed(3.2f);
                var otherRb = otherTraffic.GetComponent<Rigidbody>();
                if (otherRb != null && collision.contactCount > 0)
                {
                    Vector3 pushDir = (otherTraffic.transform.position - transform.position).normalized;
                    otherRb.AddForceAtPosition(pushDir * (impact * otherRb.mass * 0.42f), collision.contacts[0].point, ForceMode.Impulse);
                }
            }

            // 3. Деформация кузова и урон при столкновении
            if (!IsTwoWheeler && impact > 5.2f && deformCooldown <= 0f && collision.contactCount > 0)
            {
                deformCooldown = 0.35f;
                carHealth = Mathf.Max(0f, carHealth - impact * 2.1f);
                var cp = collision.contacts[0];
                DeformBodyAt(cp.point, cp.normal, Mathf.Clamp((impact - 4.5f) * 0.018f, 0.04f, 0.18f));
                if (isPlayerDriving && impact > 11f)
                {
                    var p = FindAnyObjectByType<DanilController>();
                    if (p != null) p.health = Mathf.Max(1f, p.health - (impact - 10f) * 1.1f);
                    var pol = FindAnyObjectByType<PoliceSystem>();
                    pol?.ShowBanner($"ДТП! Кузов помят (Состояние авто: {Mathf.RoundToInt(carHealth)}%)", 2.2f);
                }
            }
        }

        private void DeformBodyAt(Vector3 worldPoint, Vector3 worldNormal, float strength)
        {
            var filters = GetComponentsInChildren<MeshFilter>();
            foreach (var mf in filters)
            {
                if (mf == null || mf.sharedMesh == null || !mf.sharedMesh.isReadable) continue;
                string n = mf.gameObject.name;
                if (n.Contains("Wheel") || n.Contains("Rim") || n.Contains("Tire") || n.Contains("GTA_") || n.Contains("Glass")) continue;

                Mesh mesh = mf.mesh;
                Vector3[] verts = mesh.vertices;
                Vector3 localHit = mf.transform.InverseTransformPoint(worldPoint);
                Vector3 localPush = mf.transform.InverseTransformDirection(worldNormal).normalized * strength;
                bool modified = false;
                float radiusSq = 0.90f * 0.90f;

                for (int i = 0; i < verts.Length; i++)
                {
                    float d2 = (verts[i] - localHit).sqrMagnitude;
                    if (d2 < radiusSq)
                    {
                        float falloff = 1f - Mathf.Sqrt(d2) / 0.90f;
                        verts[i] += localPush * falloff;
                        modified = true;
                    }
                }
                if (modified)
                {
                    mesh.vertices = verts;
                    mesh.RecalculateNormals();
                    mesh.RecalculateBounds();
                }
            }
        }
    }
}
