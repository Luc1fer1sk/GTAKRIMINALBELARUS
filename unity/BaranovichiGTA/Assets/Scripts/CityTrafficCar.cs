using UnityEngine;

namespace BaranovichiGTA
{
    /// <summary>
    /// Умный трафик авто в Unity: правостороннее движение по полосам RoadNodes,
    /// уступка на перекрёстках (помеха справа + главная дорога), объезд заторов и анти-пробка.
    /// </summary>
    public class CityTrafficCar : MonoBehaviour
    {
        public BaranovichiCityLoader.RoadNode currentNode;
        public BaranovichiCityLoader.RoadNode targetNode;
        public float laneOffset = 1.8f;
        public int edgeCode = 2;
        public float cruiseSpeed = 10.5f;
        public bool isRecklessDriver = false;

        private CarPhysicsController ctrl;
        private Rigidbody rb;
        private float yieldTimer = 0f;
        private float stuckTimer = 0f;
        private float overtakeTimer = 0f;
        private float overtakeSign = -1f;
        private float crashedTimer = 0f;
        private float pedHitCooldown = 0f;

        private void Awake()
        {
            ctrl = GetComponent<CarPhysicsController>();
            rb = GetComponent<Rigidbody>();
            isRecklessDriver = Random.value < 0.28f;
            if (isRecklessDriver) cruiseSpeed *= 1.18f;
        }

        public void OnCrashed(float duration)
        {
            crashedTimer = Mathf.Max(crashedTimer, duration);
            if (rb != null) rb.isKinematic = false;
        }

        private void Update()
        {
            if (ctrl != null && ctrl.isPlayerDriving) return;
            if (crashedTimer > 0f)
            {
                crashedTimer -= Time.deltaTime;
                if (crashedTimer <= 0f && rb != null) rb.isKinematic = true;
                return;
            }
            if (currentNode == null || targetNode == null) return;

            Vector3 seg = targetNode.pos - currentNode.pos;
            seg.y = 0f;
            float len = seg.magnitude;
            if (len < 1f) { AdvanceNode(); return; }
            Vector3 u = seg / len;
            Vector3 right = new Vector3(u.z, 0f, -u.x);

            float proj = Vector3.Dot(transform.position - currentNode.pos, u);
            float look = Mathf.Min(len, Mathf.Max(0f, proj) + 9f);
            if (overtakeTimer > 0f) overtakeTimer -= Time.deltaTime;
            float activeLane = laneOffset + (overtakeTimer > 0f ? overtakeSign * 2.1f : 0f);
            Vector3 goal = currentNode.pos + u * look + right * activeLane;
            goal.y = transform.position.y;

            bool mustStop = false;
            bool blockedByCar = false;

            // Проверка препятствий строго в своей полосе (игнорируем встречку и тротуар)
            if (Physics.SphereCast(transform.position + Vector3.up * 0.8f, 0.65f, transform.forward, out RaycastHit hit, 7.2f))
            {
                if (hit.collider.gameObject != gameObject && hit.collider.transform.root != transform)
                {
                    var otherCar = hit.collider.GetComponentInParent<CarPhysicsController>();
                    if (otherCar != null)
                    {
                        Vector3 rel = otherCar.transform.position - transform.position;
                        float lat = Mathf.Abs(Vector3.Dot(transform.right, rel));
                        float sameDir = Vector3.Dot(transform.forward, otherCar.transform.forward);
                        if (lat < 1.45f && (sameDir > -0.35f || rel.magnitude < 3.8f))
                        {
                            mustStop = true;
                            blockedByCar = true;
                        }
                    }
                    else
                    {
                        var hitNpc = hit.collider.GetComponentInParent<BaranovichiNPC>();
                        if (hitNpc != null)
                        {
                            // Лихачи (~28%) не тормозят перед пешеходами и даже могут слегка вильнуть в их сторону
                            if (!isRecklessDriver) mustStop = true;
                            else goal = Vector3.Lerp(goal, hitNpc.transform.position, 0.45f);
                        }
                    }
                }
            }

            // Светофор на перекрёстке
            if (!mustStop && proj >= len - 13f && proj < len - 4.5f && TrafficLightsAndNightSystem.IsRedLightAtNode(targetNode.pos, transform.forward))
            {
                mustStop = true;
            }

            // Приоритет на перекрёстке: если уже выехал на перекрёсток — не тормозим, освобождаем проезд
            if (!mustStop && proj >= len - 14f && proj < len - 5.5f && targetNode.edges.Count >= 3)
            {
                bool shouldYield = false;
                var allCars = FindObjectsByType<CityTrafficCar>();
                foreach (var other in allCars)
                {
                    if (other == this || other == null) continue;
                    if (Vector3.Distance(other.transform.position, targetNode.pos) > 15f) continue;
                    float sameAxis = Mathf.Abs(Vector3.Dot(transform.forward, other.transform.forward));
                    if (sameAxis > 0.78f) continue;
                    bool onRight = Vector3.Dot(transform.right, other.transform.position - transform.position) > 1.2f;
                    if (other.edgeCode < edgeCode || (other.edgeCode == edgeCode && onRight))
                    {
                        shouldYield = true;
                        break;
                    }
                }
                if (shouldYield)
                {
                    yieldTimer += Time.deltaTime;
                    if (yieldTimer < 2.0f) mustStop = true;
                    else yieldTimer = 0f;
                }
                else yieldTimer = 0f;
            }
            else
            {
                yieldTimer = 0f;
            }

            // Анти-пробка: объезд застрявшего авто через 1.8 сек, сброс затора через 4.2 сек
            if (mustStop)
            {
                stuckTimer += Time.deltaTime;
                if (blockedByCar && stuckTimer > 1.8f && overtakeTimer <= 0f)
                {
                    overtakeSign = laneOffset > 0.5f ? -1f : 1f;
                    overtakeTimer = 2.4f;
                    mustStop = false;
                    stuckTimer = 0f;
                }
                else if (stuckTimer > 4.2f)
                {
                    mustStop = false;
                    stuckTimer = 0f;
                }
            }
            else
            {
                stuckTimer = 0f;
            }

            if (pedHitCooldown > 0f) pedHitCooldown -= Time.deltaTime;
            if (!mustStop)
            {
                float spd = overtakeTimer > 0f ? cruiseSpeed * 1.15f : cruiseSpeed;
                Vector3 nextPos = transform.position + transform.forward * (spd * Time.deltaTime);
                float tSeg = Mathf.Clamp01(proj / Mathf.Max(1f, len));
                float bridgeY = Mathf.Lerp(currentNode.pos.y, targetNode.pos.y, tSeg) + 0.14f;
                float terrainY = BaranovichiCityLoader.SampleTerrainHeight(nextPos.x, nextPos.z) + 0.14f;
                bool onBridge = bridgeY > terrainY + 0.35f;
                nextPos.y = onBridge ? bridgeY : terrainY;
                transform.position = nextPos;

                // Реальное сбитие пешеходов и игрока трафик-машиной (т.к. kinematic RB не вызывает OnCollisionEnter на статичных коллайдерах)
                if (spd > 3.5f && pedHitCooldown <= 0f)
                {
                    var hits = Physics.OverlapSphere(transform.position + transform.forward * 1.35f + Vector3.up * 0.8f, 1.35f);
                    for (int h = 0; h < hits.Length; h++)
                    {
                        var col = hits[h];
                        if (col.transform.root == transform) continue;
                        var npc = col.GetComponentInParent<BaranovichiNPC>();
                        if (npc != null && npc.health > 0f && npc.boardedCar == null)
                        {
                            pedHitCooldown = 0.45f;
                            npc.TakeDamage(Random.Range(55f, 110f), transform.forward * 4.5f + Vector3.up * 0.5f);
                            break;
                        }
                        var danil = col.GetComponentInParent<DanilController>();
                        if (danil != null && !danil.IsInCar)
                        {
                            pedHitCooldown = 0.9f;
                            danil.health = Mathf.Max(0f, danil.health - 16f);
                            BaranovichiAudioSystem.Instance?.PlayCrash(0.6f);
                            break;
                        }
                    }
                }

                Vector3 toGoal = goal - transform.position;
                toGoal.y = 0f;
                if (toGoal.sqrMagnitude > 0.1f)
                {
                    Vector3 fwdFlat = toGoal.normalized;
                    float slopeY;
                    if (onBridge)
                    {
                        slopeY = (targetNode.pos.y - currentNode.pos.y) / Mathf.Max(1f, len);
                    }
                    else
                    {
                        float hFront = BaranovichiCityLoader.SampleTerrainHeight(nextPos.x + fwdFlat.x * 1.8f, nextPos.z + fwdFlat.z * 1.8f);
                        float hBack = BaranovichiCityLoader.SampleTerrainHeight(nextPos.x - fwdFlat.x * 1.8f, nextPos.z - fwdFlat.z * 1.8f);
                        slopeY = (hFront - hBack) / 3.6f;
                    }
                    Vector3 slopeFwd = new Vector3(fwdFlat.x, slopeY, fwdFlat.z).normalized;
                    Quaternion want = Quaternion.LookRotation(slopeFwd, Vector3.up);
                    transform.rotation = Quaternion.Slerp(transform.rotation, want, Time.deltaTime * 5.5f);
                }

                // Вращение колёс трафика пропорционально скорости
                if (ctrl != null)
                {
                    float spin = (spd / 0.34f) * Mathf.Rad2Deg * Time.deltaTime;
                    if (ctrl.meshFL != null) ctrl.meshFL.Rotate(spin, 0f, 0f, Space.Self);
                    if (ctrl.meshFR != null) ctrl.meshFR.Rotate(spin, 0f, 0f, Space.Self);
                    if (ctrl.meshRL != null) ctrl.meshRL.Rotate(spin, 0f, 0f, Space.Self);
                    if (ctrl.meshRR != null) ctrl.meshRR.Rotate(spin, 0f, 0f, Space.Self);
                }
            }

            if (proj >= len - 4f) AdvanceNode();
        }

        private void AdvanceNode()
        {
            if (targetNode.edges.Count == 0) return;
            var prev = currentNode;
            currentNode = targetNode;
            var edge = currentNode.edges[Random.Range(0, currentNode.edges.Count)];
            if (currentNode.edges.Count > 1 && edge.to == prev)
            {
                edge = currentNode.edges[(currentNode.edges.IndexOf(edge) + 1) % currentNode.edges.Count];
            }
            targetNode = edge.to;
            edgeCode = edge.code;
            laneOffset = edge.width < 5.5f ? 0f : edge.width < 11.5f ? edge.width * 0.24f : edge.width * 0.35f;
        }
    }
}
