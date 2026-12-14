using UnityEngine;

namespace BaranovichiGTA
{
    public enum NPCRole { Civil, Police, Medic, Fire, Military, OPG }
    public enum HarassAction { None, WindingUpSpit, WindingUpPee, Peeing }

    /// <summary>
    /// Умный NPC Барановичей в Unity: ходит строго по тротуарам вдоль RoadSegments,
    /// переходит дорогу на перекрёстках, уступает машинам и следует за игроком (ОПГ / ППС).
    /// </summary>
    public class BaranovichiNPC : MonoBehaviour
    {
        public NPCRole role = NPCRole.Civil;
        public float health = 100f;
        public float walkSpeed = 2.1f;
        public bool isHostile = false;
        public bool isTalking = false;
        public CarPhysicsController boardedCar = null;
        public int seatIndex = -1;

        private Transform player;
        private DanilController playerCtrl;
        private PoliceSystem police;
        private HumanLocomotionAnimator anim;
        private Animation legacyAnim;
        private float hitCooldown = 0f;
        private int segIndex = -1;
        private float segT = 0.5f;
        private int walkDir = 1;
        private int sidewalkSide = 1;
        private float repickTimer = 0f;

        private HarassAction harassState = HarassAction.None;
        private float harassTimer = 0f;
        private float harassCooldown = 0f;
        private Vector3 harassAimPos = Vector3.zero;
        private GameObject harassEffectObj = null;

        private void Start()
        {
            var pGo = GameObject.Find("DanilMelnik");
            if (pGo != null)
            {
                player = pGo.transform;
                playerCtrl = pGo.GetComponent<DanilController>();
                police = pGo.GetComponent<PoliceSystem>();
            }
            anim = GetComponent<HumanLocomotionAnimator>();
            legacyAnim = GetComponentInChildren<Animation>();
            if (legacyAnim != null)
            {
                if (legacyAnim.GetClip("Walk") != null) legacyAnim.Play("Walk");
                else if (legacyAnim.clip != null) legacyAnim.Play(legacyAnim.clip.name);
            }
            walkDir = Random.value < 0.5f ? 1 : -1;
            sidewalkSide = Random.value < 0.5f ? 1 : -1;
            harassCooldown = Random.Range(5f, 16f);
            PickNearestSegment();
        }

        public void RelocateTo(Vector3 pos)
        {
            transform.position = pos;
            PickNearestSegment();
        }

        public void SetBoardedCar(CarPhysicsController car, int seat)
        {
            boardedCar = car;
            seatIndex = seat;
            isHostile = false;
            ClearHarassEffect();
            harassState = HarassAction.None;
            var col = GetComponent<Collider>();
            if (col != null) col.enabled = false;
            var vis = transform.Find("Visual");
            if (vis != null) vis.gameObject.SetActive(false);
        }

        public void ExitCarTo(Vector3 dropPos, bool hijacked)
        {
            boardedCar = null;
            seatIndex = -1;
            transform.position = dropPos;
            transform.rotation = Quaternion.identity;
            var col = GetComponent<Collider>();
            if (col != null) col.enabled = true;
            var vis = transform.Find("Visual");
            if (vis != null) vis.gameObject.SetActive(true);
            PickNearestSegment();
            if (hijacked)
            {
                isHostile = role == NPCRole.Police || Random.value < 0.65f;
                hitCooldown = 0.85f;
            }
        }

        private void PickNearestSegment()
        {
            var segs = BaranovichiCityLoader.RoadSegments;
            if (segs.Count == 0) return;
            float bestD = float.MaxValue;
            int bestIdx = -1;
            Vector3 p = transform.position;
            for (int i = 0; i < segs.Count; i++)
            {
                Vector3 mid = (segs[i].a + segs[i].b) * 0.5f;
                float d = (mid.x - p.x) * (mid.x - p.x) + (mid.z - p.z) * (mid.z - p.z);
                if (d < bestD) { bestD = d; bestIdx = i; }
            }
            segIndex = bestIdx;
            if (segIndex >= 0)
            {
                var s = segs[segIndex];
                Vector3 ab = s.b - s.a;
                float l2 = ab.x * ab.x + ab.z * ab.z;
                segT = l2 > 0.01f ? Mathf.Clamp01(Vector3.Dot(p - s.a, ab) / l2) : 0.5f;
            }
        }

        public bool TakeDamage(float dmg, Vector3 knockDir)
        {
            if (health <= 0f) return false;
            health -= dmg;
            transform.position += knockDir * 0.25f;
            if (health <= 0f)
            {
                health = 0f;
                ClearHarassEffect();
                harassState = HarassAction.None;
                if (anim != null) anim.currentSpeed = 0f;
                transform.rotation = Quaternion.Euler(90f, transform.eulerAngles.y, 0f);
                return true;
            }
            ClearHarassEffect();
            harassState = HarassAction.None;
            if (role == NPCRole.Civil && Random.value < 0.65f) isHostile = true;
            return false;
        }

        private void Update()
        {
            if (health <= 0f) return;
            if (boardedCar != null)
            {
                transform.position = boardedCar.transform.TransformPoint(boardedCar.GetSeatLocalPos(seatIndex));
                transform.rotation = boardedCar.transform.rotation;
                if (anim != null) anim.currentSpeed = 0f;
                return;
            }
            if (isTalking && player != null)
            {
                Vector3 look = player.position - transform.position; look.y = 0f;
                if (look.sqrMagnitude > 0.01f) transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(look), Time.deltaTime * 8f);
                if (anim != null) anim.currentSpeed = 0f;
                return;
            }
            if (hitCooldown > 0f) hitCooldown -= Time.deltaTime;
            if (harassCooldown > 0f) harassCooldown -= Time.deltaTime;

            // Полиция: при 1★ догоняет и бьёт (и сбивает с самоката/выкидывает из авто), при 2+★ стреляет из ПМ
            if (role == NPCRole.Police && police != null && police.wantedLevel > 0 && !police.isHiddenFromPolice && player != null)
            {
                float d = Vector3.Distance(transform.position, player.position);
                if (d < 85f)
                {
                    if (playerCtrl != null && playerCtrl.IsInCar && playerCtrl.CurrentCar != null && d < 3.1f && hitCooldown <= 0f)
                    {
                        if (playerCtrl.CurrentCar.IsTwoWheeler)
                        {
                            hitCooldown = 2.0f;
                            anim?.TriggerPunch();
                            playerCtrl.EjectFromVehicle("Милиционер сбил Данила с транспорта!", 9f, true);
                            return;
                        }
                        if (playerCtrl.CurrentCar.CurrentSpeedKmh < 24f)
                        {
                            hitCooldown = 2.2f;
                            anim?.TriggerPunch();
                            playerCtrl.EjectFromVehicle("Милиционер ГОВД вытащил Данила из машины!", 6f, false);
                            return;
                        }
                    }
                    if (police.wantedLevel >= 2 && d > 5.5f && d < 28f)
                    {
                        Vector3 look = (player.position - transform.position); look.y = 0f;
                        if (look.sqrMagnitude > 0.01f) transform.rotation = Quaternion.LookRotation(look);
                        if (anim != null) anim.currentSpeed = 0f;
                        if (hitCooldown <= 0f && playerCtrl != null)
                        {
                            hitCooldown = 1.45f;
                            anim?.TriggerPunch();
                            if (Random.value < 0.72f)
                            {
                                playerCtrl.lastDamageWasStreetFight = false;
                                playerCtrl.health = Mathf.Max(0f, playerCtrl.health - 11f);
                            }
                        }
                        return;
                    }
                    if (d > 2.1f)
                    {
                        MoveTowards(player.position, 5.4f);
                        if (anim != null) anim.currentSpeed = 5.4f;
                    }
                    else
                    {
                        if (anim != null) anim.currentSpeed = 0f;
                        if (hitCooldown <= 0f && playerCtrl != null)
                        {
                            hitCooldown = 1.6f;
                            anim?.TriggerPunch();
                            playerCtrl.lastDamageWasStreetFight = false;
                            playerCtrl.health = Mathf.Max(0f, playerCtrl.health - 7f);
                        }
                    }
                    return;
                }
            }

            // Враждебные NPC дают сдачи / бьются в уличной драке
            if (isHostile && player != null)
            {
                float d = Vector3.Distance(transform.position, player.position);
                if (d < 35f)
                {
                    if (d > 1.85f) { MoveTowards(player.position, 4.6f); if (anim != null) anim.currentSpeed = 4.6f; }
                    else if (hitCooldown <= 0f && playerCtrl != null)
                    {
                        hitCooldown = 1.3f;
                        anim?.TriggerPunch();
                        playerCtrl.lastDamageWasStreetFight = true;
                        playerCtrl.health = Mathf.Max(0f, playerCtrl.health - 6f);
                    }
                    return;
                }
                isHostile = false;
            }

            // Пока авторитет < 65, уличные NPC могут харкать, сцать или лезть в драку на Данила
            if (role == NPCRole.Civil && player != null && playerCtrl != null && !playerCtrl.IsInCar && playerCtrl.authority < DanilController.AuthorityRespectThreshold)
            {
                if (UpdateStreetHarassment()) return;
            }
            else if (harassState != HarassAction.None)
            {
                ClearHarassEffect();
                harassState = HarassAction.None;
            }

            // Бойцы ОПГ защищают Данила от ментов и враждебных NPC
            if (role == NPCRole.OPG && player != null)
            {
                var all = FindObjectsByType<BaranovichiNPC>();
                BaranovichiNPC targetEnemy = null;
                float bestED = 18f;
                foreach (var other in all)
                {
                    if (other == this || other.health <= 0f) continue;
                    bool isEnemy = other.isHostile || (other.role == NPCRole.Police && police != null && police.wantedLevel > 0);
                    if (!isEnemy) continue;
                    float ed = Vector3.Distance(transform.position, other.transform.position);
                    if (ed < bestED) { bestED = ed; targetEnemy = other; }
                }
                if (targetEnemy != null)
                {
                    if (bestED > 1.8f) { MoveTowards(targetEnemy.transform.position, 5.8f); if (anim != null) anim.currentSpeed = 5.8f; }
                    else if (hitCooldown <= 0f)
                    {
                        hitCooldown = 1.0f;
                        anim?.TriggerPunch();
                        targetEnemy.TakeDamage(38f, transform.forward * 3f);
                    }
                    return;
                }

                float d = Vector3.Distance(transform.position, player.position);
                if (playerCtrl != null && playerCtrl.IsInCar && playerCtrl.CurrentCar != null && !playerCtrl.CurrentCar.IsTwoWheeler && playerCtrl.CurrentCar.CurrentSpeedKmh < 18f && d < 7.5f)
                {
                    if (playerCtrl.CurrentCar.TryAddPassenger(this)) return;
                }
                if (d > 3.5f && d < 80f)
                {
                    float spd = d > 10f ? 6.2f : 3.2f;
                    MoveTowards(player.position, spd);
                    if (anim != null) anim.currentSpeed = spd;
                }
                else
                {
                    if (anim != null) anim.currentSpeed = 0f;
                }
                return;
            }

            var segs = BaranovichiCityLoader.RoadSegments;
            if (segIndex < 0 || segIndex >= segs.Count)
            {
                repickTimer -= Time.deltaTime;
                if (repickTimer <= 0f) { repickTimer = 2f; PickNearestSegment(); }
                return;
            }

            var seg = segs[segIndex];
            Vector3 dir = seg.b - seg.a;
            dir.y = 0f;
            float len = dir.magnitude;
            if (len < 1f) { PickNearestSegment(); return; }
            Vector3 u = dir / len;
            Vector3 right = new Vector3(u.z, 0f, -u.x);

            float lookT = Mathf.Clamp01(segT + walkDir * (4.5f / len));
            float sideDist = seg.width * 0.5f + 1.85f;
            Vector3 target = Vector3.Lerp(seg.a, seg.b, lookT) + right * (sidewalkSide * sideDist);
            target = EnsureOffRoad(target);
            target.y = transform.position.y;

            // Пропускаем едущие рядом машины
            if (Physics.SphereCast(transform.position + Vector3.up * 0.8f, 0.55f, transform.forward, out RaycastHit hit, 3.2f))
            {
                if (hit.collider.GetComponentInParent<CarPhysicsController>() != null)
                {
                    if (anim != null) anim.currentSpeed = 0f;
                    return;
                }
            }

            MoveTowards(target, walkSpeed);
            if (anim != null) anim.currentSpeed = walkSpeed;

            segT = Mathf.Clamp01(Vector3.Dot(transform.position - seg.a, dir) / (len * len));
            if ((walkDir > 0 && segT >= 0.90f) || (walkDir < 0 && segT <= 0.10f))
            {
                // Переходим на следующий соединённый сегмент тротуара вместо хождения туда-сюда
                Vector3 endPt = walkDir > 0 ? seg.b : seg.a;
                int nextIdx = -1;
                float bestD = 26f;
                for (int i = 0; i < segs.Count; i++)
                {
                    if (i == segIndex) continue;
                    float da = Vector3.Distance(endPt, segs[i].a);
                    float db = Vector3.Distance(endPt, segs[i].b);
                    float md = Mathf.Min(da, db);
                    if (md < bestD) { bestD = md; nextIdx = i; }
                }
                if (nextIdx >= 0)
                {
                    segIndex = nextIdx;
                    var ns = segs[nextIdx];
                    bool fromA = Vector3.Distance(endPt, ns.a) <= Vector3.Distance(endPt, ns.b);
                    segT = fromA ? 0.12f : 0.88f;
                    walkDir = fromA ? 1 : -1;
                }
                else
                {
                    walkDir *= -1;
                }
            }
        }

        public static Vector3 EnsureOffRoad(Vector3 pos)
        {
            var segs = BaranovichiCityLoader.RoadSegments;
            for (int i = 0; i < segs.Count; i++)
            {
                var s = segs[i];
                Vector3 ab = s.b - s.a;
                ab.y = 0f;
                float l2 = ab.sqrMagnitude;
                if (l2 < 1f) continue;
                float t = Mathf.Clamp01(Vector3.Dot(new Vector3(pos.x - s.a.x, 0f, pos.z - s.a.z), ab) / l2);
                Vector3 closest = s.a + ab * t;
                Vector3 diff = new Vector3(pos.x - closest.x, 0f, pos.z - closest.z);
                float minDist = s.width * 0.5f + 1.25f;
                float d = diff.magnitude;
                if (d < minDist)
                {
                    Vector3 pushDir = d > 0.05f ? diff / d : new Vector3(ab.z, 0f, -ab.x).normalized;
                    pos.x = closest.x + pushDir.x * minDist;
                    pos.z = closest.z + pushDir.z * minDist;
                }
            }
            return pos;
        }

        private void MoveTowards(Vector3 target, float speed)
        {
            Vector3 diff = target - transform.position;
            diff.y = 0f;
            if (diff.sqrMagnitude < 0.04f) return;
            Vector3 moveDir = diff.normalized;
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(moveDir), Time.deltaTime * 8f);
            Vector3 nextPos = transform.position + moveDir * (speed * Time.deltaTime);
            nextPos.y = BaranovichiCityLoader.SampleTerrainHeight(nextPos.x, nextPos.z) + 0.16f;
            transform.position = nextPos;
        }

        private bool UpdateStreetHarassment()
        {
            float d = Vector3.Distance(transform.position, player.position);

            if (harassState == HarassAction.None)
            {
                if (harassCooldown > 0f || d > 6.5f) return false;
                if (Random.value > 0.32f)
                {
                    harassCooldown = 4f;
                    return false;
                }

                float roll = Random.value;
                if (roll < 0.28f)
                {
                    // Лезет в драку (в драке авторитет теряется только при проигрыше)
                    isHostile = true;
                    hitCooldown = 0.7f;
                    harassCooldown = 16f;
                    police?.ShowBanner("Местный полез в драку! Не проиграй!", 2.5f);
                    return true;
                }

                harassAimPos = player.position;
                if (roll < 0.65f || d > 2.8f)
                {
                    harassState = HarassAction.WindingUpSpit;
                    harassTimer = 1.25f;
                    playerCtrl.SetHarassWarning("⚠ На тебя набирают харчок! Жми [V] или [Space], чтобы увернуться!", 1.4f);
                }
                else
                {
                    harassState = HarassAction.WindingUpPee;
                    harassTimer = 1.35f;
                    playerCtrl.SetHarassWarning("⚠ Гопник хочет нассать на тебя! Отбеги или жми [V]!", 1.5f);
                }
                return true;
            }

            Vector3 look = player.position - transform.position;
            look.y = 0f;
            if (look.sqrMagnitude > 0.01f)
            {
                transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(look), Time.deltaTime * 10f);
            }
            if (anim != null) anim.currentSpeed = 0f;
            harassTimer -= Time.deltaTime;

            if (harassState == HarassAction.WindingUpSpit)
            {
                if (harassTimer > 0f) return true;

                SpawnSpitProjectile(harassAimPos);
                bool dodged = playerCtrl.IsDodgingOrEvading || Vector3.Distance(player.position, harassAimPos) > 2.0f || d > 8.5f;
                if (!dodged)
                {
                    playerCtrl.ChangeAuthority(-5, "На тебя харкнули! (-5 авторитета)");
                }
                else
                {
                    police?.ShowBanner("Увернулся от харчка!", 1.8f);
                }
                harassState = HarassAction.None;
                harassCooldown = 18f;
                return true;
            }

            if (harassState == HarassAction.WindingUpPee)
            {
                if (harassTimer > 0f) return true;
                harassState = HarassAction.Peeing;
                harassTimer = 1.25f;
                SpawnPeeStream();
                return true;
            }

            if (harassState == HarassAction.Peeing)
            {
                if (harassTimer > 0f) return true;

                ClearHarassEffect();
                bool dodged = playerCtrl.IsDodgingOrEvading || d > 2.45f;
                if (!dodged)
                {
                    playerCtrl.ChangeAuthority(-5, "На тебя нассали! (-5 авторитета)");
                }
                else
                {
                    police?.ShowBanner("Увернулся! Не дал себя обоссать!", 2.0f);
                }
                harassState = HarassAction.None;
                harassCooldown = 22f;
                return true;
            }

            return false;
        }

        private void SpawnSpitProjectile(Vector3 aimPos)
        {
            var spit = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            spit.name = "NPC_Spit";
            var col = spit.GetComponent<Collider>();
            if (col != null) Destroy(col);
            spit.transform.position = transform.position + Vector3.up * 1.55f + transform.forward * 0.35f;
            spit.transform.localScale = Vector3.one * 0.14f;
            var mr = spit.GetComponent<Renderer>();
            if (mr != null)
            {
                mr.material = new Material(Shader.Find("Standard"));
                mr.material.color = new Color(0.75f, 0.92f, 0.55f);
            }
            var rb = spit.AddComponent<Rigidbody>();
            rb.useGravity = true;
            Vector3 vel = (aimPos + Vector3.up * 1.1f - spit.transform.position).normalized * 11f;
            rb.linearVelocity = vel;
            Destroy(spit, 0.65f);
        }

        private void SpawnPeeStream()
        {
            ClearHarassEffect();
            var stream = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            stream.name = "NPC_PeeStream";
            var col = stream.GetComponent<Collider>();
            if (col != null) Destroy(col);
            stream.transform.SetParent(transform, false);
            stream.transform.localPosition = new Vector3(0f, 0.72f, 0.75f);
            stream.transform.localRotation = Quaternion.Euler(108f, 0f, 0f);
            stream.transform.localScale = new Vector3(0.055f, 0.65f, 0.055f);
            var mr = stream.GetComponent<Renderer>();
            if (mr != null)
            {
                mr.material = new Material(Shader.Find("Standard"));
                mr.material.color = new Color(0.96f, 0.86f, 0.18f);
            }
            harassEffectObj = stream;
        }

        private void ClearHarassEffect()
        {
            if (harassEffectObj != null)
            {
                Destroy(harassEffectObj);
                harassEffectObj = null;
            }
        }
    }
}
