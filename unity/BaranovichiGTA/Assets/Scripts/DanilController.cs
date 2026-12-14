using UnityEngine;

namespace BaranovichiGTA
{
    public enum WeaponSlot { Fists = 1, Bat = 2, PistolPM = 3 }

    /// <summary>
    /// Контроллер Данила Мельника в Unity:
    /// ходьба/бег/прыжок, камера, посадка в авто (F), салон (C),
    /// оружие (1 Кулаки, 2 Бита, 3 ПМ + R перезарядка) и современный HUD с розыском.
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public class DanilController : MonoBehaviour
    {
        public float walkSpeed = 3.5f;
        public float runSpeed = 7.8f;
        public float jumpForce = 6.2f;
        public float gravity = -18f;
        public Transform cameraTransform;

        public float health = 100f;
        public int moneyBYN = 350;
        public int authority = 15; // Авторитет в городе (0..100, от 65+ уважают)
        public const int AuthorityRespectThreshold = 65;
        public const int MaxAuthority = 100;
        public WeaponSlot activeWeapon = WeaponSlot.Fists;
        public int pistolAmmo = 8;
        public int pistolReserve = 48;

        public bool lastDamageWasStreetFight = false;
        public string activeHarassWarning = "";
        public float harassWarningTimer = 0f;
        public bool IsInCar => currentCar != null;
        public CarPhysicsController CurrentCar => currentCar;
        public bool IsDodgingOrEvading => dodgeTimer > 0f || (cc != null && !cc.isGrounded);

        private float dodgeTimer = 0f;
        private float dodgeCooldown = 0f;
        private Vector3 dodgeDir = Vector3.zero;

        private CharacterController cc;
        private HumanLocomotionAnimator anim;
        private Animation legacyAnim;
        private PoliceSystem police;
        private UnityPhoneAndDialog phoneUI;
        private Vector3 velocity;
        private CarPhysicsController currentCar;
        private bool cockpitCam = false;
        private float cockpitLookYaw = 0f;
        private float cockpitLookPitch = 6f;
        private float camYaw = 0f;
        private float camPitch = 16f;
        private float attackCooldown = 0f;

        private GameObject batMesh;
        private GameObject pistolMesh;
        private GameObject muzzleFlash;
        private float flashTimer = 0f;

        private void Awake()
        {
            cc = GetComponent<CharacterController>();
            var oldVis = transform.Find("Visual");
            if (oldVis != null) Destroy(oldVis.gameObject);
            CharacterVisualBuilder.BuildHumanVisual(transform, NPCRole.Civil, true);
            anim = GetComponent<HumanLocomotionAnimator>();
            legacyAnim = GetComponentInChildren<Animation>();
            police = GetComponent<PoliceSystem>() ?? gameObject.AddComponent<PoliceSystem>();
            phoneUI = GetComponent<UnityPhoneAndDialog>() ?? gameObject.AddComponent<UnityPhoneAndDialog>();
            if (cameraTransform == null && Camera.main != null) cameraTransform = Camera.main.transform;
            BuildWeaponModels();
            SelectWeapon(WeaponSlot.Fists);
            SnapToTerrain();
        }

        private void Start()
        {
            SnapToTerrain();
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }

        private void SnapToTerrain()
        {
            float gy = BaranovichiCityLoader.SampleTerrainHeight(transform.position.x, transform.position.z);
            if (cc != null) cc.enabled = false;
            transform.position = new Vector3(transform.position.x, gy + 0.55f, transform.position.z);
            velocity = Vector3.zero;
            if (cc != null) cc.enabled = true;
        }

        private void BuildWeaponModels()
        {
            var handR = transform.Find("Visual/Torso_Pivot/ArmR_Pivot/ElbowR_Pivot/HandR");
            if (handR == null)
            {
                // Для скелетных Mixamo-моделей (Soldier/Xbot/Michelle) отключаем лишние сферы и ставим оружие в правую руку
                foreach (var mf in GetComponentsInChildren<MeshFilter>())
                {
                    if (mf.gameObject.name.ToLower().Contains("sphere") || mf.gameObject.name.ToLower().Contains("ico"))
                        mf.gameObject.SetActive(false);
                }
                foreach (var t in GetComponentsInChildren<Transform>())
                {
                    if (t.name.Contains("RightHand") || t.name.Contains("mixamorigRightHand")) { handR = t; break; }
                }
            }
            Transform holder = handR != null ? handR : transform;
            float sMult = handR != null && handR.name.Contains("Hand") && handR.name.Contains("Right") ? 0.08f : 1f;

            var woodMat = new Material(Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard")) { color = new Color(0.62f, 0.42f, 0.22f) };
            var gunMat = new Material(Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard")) { color = new Color(0.12f, 0.13f, 0.15f) };
            gunMat.SetFloat("_Metallic", 0.7f);

            batMesh = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            Destroy(batMesh.GetComponent<Collider>());
            batMesh.name = "Weapon_Bat";
            batMesh.transform.SetParent(holder, false);
            batMesh.transform.localPosition = new Vector3(0f, -0.1f, 0.35f);
            batMesh.transform.localRotation = Quaternion.Euler(75f, 0f, 0f);
            batMesh.transform.localScale = new Vector3(0.45f, 4.2f, 0.45f);
            batMesh.GetComponent<Renderer>().sharedMaterial = woodMat;

            pistolMesh = new GameObject("Weapon_PM");
            pistolMesh.transform.SetParent(holder, false);
            pistolMesh.transform.localPosition = new Vector3(0f, 0.05f, 0.65f);
            var slide = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Destroy(slide.GetComponent<Collider>());
            slide.transform.SetParent(pistolMesh.transform, false);
            slide.transform.localScale = new Vector3(0.45f, 0.55f, 2.1f);
            slide.GetComponent<Renderer>().sharedMaterial = gunMat;

            var grip = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Destroy(grip.GetComponent<Collider>());
            grip.transform.SetParent(pistolMesh.transform, false);
            grip.transform.localPosition = new Vector3(0f, -0.55f, -0.55f);
            grip.transform.localRotation = Quaternion.Euler(15f, 0f, 0f);
            grip.transform.localScale = new Vector3(0.42f, 1.0f, 0.65f);
            grip.GetComponent<Renderer>().sharedMaterial = gunMat;

            muzzleFlash = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Destroy(muzzleFlash.GetComponent<Collider>());
            muzzleFlash.transform.SetParent(pistolMesh.transform, false);
            muzzleFlash.transform.localPosition = new Vector3(0f, 0f, 1.3f);
            muzzleFlash.transform.localScale = new Vector3(0.75f, 0.75f, 0.75f);
            var fMat = new Material(Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard")) { color = new Color(1f, 0.85f, 0.2f) };
            fMat.EnableKeyword("_EMISSION");
            fMat.SetColor("_EmissionColor", new Color(1f, 0.8f, 0.1f) * 3f);
            muzzleFlash.GetComponent<Renderer>().sharedMaterial = fMat;
            muzzleFlash.SetActive(false);
        }

        private void SelectWeapon(WeaponSlot slot)
        {
            activeWeapon = slot;
            if (batMesh != null) batMesh.SetActive(slot == WeaponSlot.Bat);
            if (pistolMesh != null) pistolMesh.SetActive(slot == WeaponSlot.PistolPM);
        }

        public static float MouseSensitivity = 1.0f;
        private bool cutsceneLocked = false;
        private string lastDistrictName = "";
        private int lastStreetSegIdx = -1;
        private float streetNotifyCooldown = 0f;
        private float streetCheckTimer = 0f;
        private string gtaDistrictPopup = "";
        private float gtaDistrictPopupTimer = 0f;

        public void SetCutsceneLock(bool locked)
        {
            cutsceneLocked = locked;
            if (cc != null) cc.enabled = !locked;
            if (anim != null) anim.currentSpeed = 0f;
        }

        private void LateUpdate()
        {
            if (cameraTransform == null || cutsceneLocked) return;
            var menu = PsychWardAndMenuSystem.Instance;
            bool menuOpen = menu != null && (menu.mainMenuOpen || menu.pauseOpen || menu.settingsOpen);
            bool uiOpen = menuOpen || (phoneUI != null && (phoneUI.phoneOpen || phoneUI.dialogOpen || phoneUI.bigMapOpen));
            if (!uiOpen)
            {
                if (Input.GetMouseButtonDown(0) && Cursor.lockState != CursorLockMode.Locked)
                {
                    Cursor.lockState = CursorLockMode.Locked;
                    Cursor.visible = false;
                }
                float mx = Input.GetAxis("Mouse X") * 3.4f * MouseSensitivity;
                float my = Input.GetAxis("Mouse Y") * 2.5f * MouseSensitivity;
                if (Input.GetKey(KeyCode.LeftArrow)) mx -= 140f * Time.deltaTime;
                if (Input.GetKey(KeyCode.RightArrow)) mx += 140f * Time.deltaTime;
                if (Input.GetKey(KeyCode.UpArrow)) my += 90f * Time.deltaTime;
                if (Input.GetKey(KeyCode.DownArrow)) my -= 90f * Time.deltaTime;
                camYaw += mx;
                camPitch = Mathf.Clamp(camPitch - my, -15f, 65f);
            }
            Transform focus = currentCar != null ? currentCar.transform : transform;
            if (currentCar != null && cockpitCam)
            {
                if (!uiOpen)
                {
                    cockpitLookYaw = Mathf.Clamp(cockpitLookYaw + Input.GetAxis("Mouse X") * 3.0f, -95f, 95f);
                    cockpitLookPitch = Mathf.Clamp(cockpitLookPitch - Input.GetAxis("Mouse Y") * 2.2f, -22f, 35f);
                }
                cameraTransform.position = currentCar.transform.TransformPoint(new Vector3(-0.36f, 1.14f, -0.14f));
                cameraTransform.rotation = currentCar.transform.rotation * Quaternion.Euler(cockpitLookPitch, cockpitLookYaw, 0f);
                return;
            }
            float dist = currentCar != null ? 8.5f : 5.0f;
            float h = currentCar != null ? 1.8f : 1.55f;
            Quaternion rot = Quaternion.Euler(camPitch, camYaw, 0f);
            Vector3 targetPos = focus.position + Vector3.up * h;
            cameraTransform.position = targetPos - rot * Vector3.forward * dist;
            cameraTransform.LookAt(targetPos);
        }

        private void Update()
        {
            var menu = PsychWardAndMenuSystem.Instance;
            if (cutsceneLocked || (menu != null && (menu.mainMenuOpen || menu.pauseOpen || menu.settingsOpen))) return;
            if (attackCooldown > 0f) attackCooldown -= Time.deltaTime;
            if (dodgeTimer > 0f) dodgeTimer -= Time.deltaTime;
            if (dodgeCooldown > 0f) dodgeCooldown -= Time.deltaTime;
            if (harassWarningTimer > 0f)
            {
                harassWarningTimer -= Time.deltaTime;
                if (harassWarningTimer <= 0f) activeHarassWarning = "";
            }
            if (flashTimer > 0f)
            {
                flashTimer -= Time.deltaTime;
                if (flashTimer <= 0f && muzzleFlash != null) muzzleFlash.SetActive(false);
            }

            if (health <= 0f)
            {
                health = 100f;
                if (police != null) police.wantedLevel = 0;
                if (cc != null) cc.enabled = false;
                transform.position = new Vector3(-104f, BaranovichiCityLoader.SampleTerrainHeight(-104f, 20f) + 0.8f, 20f);
                if (cc != null) cc.enabled = true;
                if (lastDamageWasStreetFight)
                {
                    lastDamageWasStreetFight = false;
                    ChangeAuthority(-5, "Проиграл в уличной драке (-5 авторитета)! Данил очнулся в больнице");
                }
                else
                {
                    police?.ShowBanner("Данил очнулся в Барановичской больнице (100 HP)", 4f);
                }
            }

            float minGroundY = BaranovichiCityLoader.SampleTerrainHeight(transform.position.x, transform.position.z);
            if (currentCar == null && transform.position.y < minGroundY - 1.2f)
            {
                if (cc != null) cc.enabled = false;
                transform.position = new Vector3(transform.position.x, minGroundY + 1.0f, transform.position.z);
                velocity = Vector3.zero;
                if (cc != null) cc.enabled = true;
            }

            if (Input.GetKeyDown(KeyCode.F)) ToggleCar();
            UpdateDistrictAndStreetBanner();
            if (Input.GetKeyDown(KeyCode.G) && currentCar != null && !currentCar.IsTwoWheeler)
            {
                BoardNearestNPC();
            }
            if (Input.GetKeyDown(KeyCode.C) && currentCar != null)
            {
                cockpitCam = !cockpitCam;
                var vis = transform.Find("Visual");
                if (vis != null) vis.gameObject.SetActive(!cockpitCam);
            }

            if (currentCar != null)
            {
                var crb = currentCar.GetComponent<Rigidbody>();
                bool isTwoWheeler = crb != null && crb.mass < 150f;
                var vis = transform.Find("Visual");
                if (vis != null) vis.gameObject.SetActive(isTwoWheeler && !cockpitCam);
                transform.position = currentCar.transform.TransformPoint(isTwoWheeler ? new Vector3(0f, 0.20f, -0.10f) : new Vector3(-0.36f, 0.05f, -0.22f));
                transform.rotation = currentCar.transform.rotation;
                if (anim != null) anim.currentSpeed = 0f;
                return;
            }

            if (Input.GetKeyDown(KeyCode.Alpha1)) SelectWeapon(WeaponSlot.Fists);
            if (Input.GetKeyDown(KeyCode.Alpha2)) SelectWeapon(WeaponSlot.Bat);
            if (Input.GetKeyDown(KeyCode.Alpha3)) SelectWeapon(WeaponSlot.PistolPM);
            if (Input.GetKeyDown(KeyCode.R) && activeWeapon == WeaponSlot.PistolPM && pistolAmmo < 8 && pistolReserve > 0)
            {
                int need = Mathf.Min(8 - pistolAmmo, pistolReserve);
                pistolAmmo += need;
                pistolReserve -= need;
                police?.ShowBanner("ПМ перезаряжен!", 1.8f);
            }

            if (Input.GetMouseButtonDown(0) && attackCooldown <= 0f && (phoneUI == null || (!phoneUI.phoneOpen && !phoneUI.dialogOpen)))
            {
                PerformAttack();
            }

            float h = Input.GetAxis("Horizontal");
            float v = Input.GetAxis("Vertical");
            Vector3 move = Vector3.zero;

            if (Mathf.Abs(h) > 0.05f || Mathf.Abs(v) > 0.05f)
            {
                Vector3 fwd = cameraTransform != null ? cameraTransform.forward : Vector3.forward;
                Vector3 right = cameraTransform != null ? cameraTransform.right : Vector3.right;
                fwd.y = 0; right.y = 0;
                fwd.Normalize(); right.Normalize();

                move = (fwd * v + right * h).normalized;
                transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(move), Time.deltaTime * 12f);
            }

            if ((Input.GetKeyDown(KeyCode.V) || Input.GetKeyDown(KeyCode.LeftControl)) && dodgeCooldown <= 0f && cc.isGrounded)
            {
                dodgeTimer = 0.65f;
                dodgeCooldown = 1.05f;
                Vector3 side = cameraTransform != null ? cameraTransform.right : transform.right;
                side.y = 0f; side.Normalize();
                dodgeDir = (Mathf.Abs(h) > 0.1f ? side * Mathf.Sign(h) : -transform.forward + side * (Random.value < 0.5f ? 0.8f : -0.8f)).normalized;
                velocity.y = 2.6f;
                anim?.TriggerDodge(Mathf.Abs(h) > 0.1f ? h : 1f);
            }

            float spd = Input.GetKey(KeyCode.LeftShift) ? runSpeed : walkSpeed;
            float moveSpd = move.sqrMagnitude > 0.01f ? spd : 0f;
            if (anim != null)
            {
                anim.currentSpeed = moveSpd;
                anim.isGrounded = cc.isGrounded;
            }
            if (legacyAnim != null)
            {
                string clip = moveSpd > 5f && legacyAnim.GetClip("Run") != null ? "Run"
                    : moveSpd > 0.1f && legacyAnim.GetClip("Walk") != null ? "Walk"
                    : legacyAnim.GetClip("Idle") != null ? "Idle" : null;
                if (clip != null && !legacyAnim.IsPlaying(clip)) legacyAnim.CrossFade(clip, 0.15f);
            }
            if (cc.isGrounded && velocity.y < 0) velocity.y = -2f;
            if (cc.isGrounded && Input.GetKeyDown(KeyCode.Space)) velocity.y = jumpForce;
            velocity.y += gravity * Time.deltaTime;

            Vector3 horizMove = dodgeTimer > 0f ? dodgeDir * (runSpeed * 1.45f) : move * spd;
            cc.Move((horizMove + velocity) * Time.deltaTime);
        }

        public void ChangeAuthority(int delta, string bannerMsg = null)
        {
            int prev = authority;
            authority = Mathf.Clamp(authority + delta, 0, MaxAuthority);
            if (prev < AuthorityRespectThreshold && authority >= AuthorityRespectThreshold)
            {
                police?.ShowBanner($"АВТОРИТЕТ {authority}/100! Теперь тебя уважают на районе!", 4.5f);
            }
            else if (!string.IsNullOrEmpty(bannerMsg))
            {
                police?.ShowBanner(bannerMsg, 3.2f);
            }
        }

        public void SetHarassWarning(string msg, float duration = 1.4f)
        {
            activeHarassWarning = msg;
            harassWarningTimer = Mathf.Max(harassWarningTimer, duration);
        }

        private void PerformAttack()
        {
            if (activeWeapon == WeaponSlot.PistolPM)
            {
                if (pistolAmmo <= 0)
                {
                    police?.ShowBanner("Нет патронов! Нажми R для перезарядки", 2f);
                    return;
                }
                pistolAmmo--;
                attackCooldown = 0.28f;
                BaranovichiAudioSystem.Instance?.PlayPistol();
                if (muzzleFlash != null) { muzzleFlash.SetActive(true); flashTimer = 0.06f; }

                Vector3 origin = transform.position + Vector3.up * 1.35f;
                Vector3 dir = cameraTransform != null ? new Vector3(cameraTransform.forward.x, cameraTransform.forward.y * 0.4f, cameraTransform.forward.z).normalized : transform.forward;
                transform.rotation = Quaternion.LookRotation(new Vector3(dir.x, 0f, dir.z));

                if (Physics.Raycast(origin, dir, out RaycastHit hit, 55f))
                {
                    var npc = hit.collider.GetComponentInParent<BaranovichiNPC>();
                    if (npc != null)
                    {
                        bool wasHostile = npc.isHostile;
                        bool killed = npc.TakeDamage(65f, dir * 4f);
                        if (killed)
                        {
                            moneyBYN += Random.Range(20, 55);
                            if (wasHostile || npc.role == NPCRole.OPG) ChangeAuthority(5, "Авторитет +5 за победу!");
                        }
                        police?.AddWanted(npc.role == NPCRole.Police ? 2 : 1, currentCar);
                    }
                    else
                    {
                        var rb = hit.collider.GetComponentInParent<Rigidbody>();
                        if (rb != null && !rb.isKinematic) rb.AddForce(dir * 250f, ForceMode.Impulse);
                        police?.AddWanted(1, currentCar);
                    }
                }
                return;
            }

            // Ближний бой: Кулаки / Бита
            attackCooldown = 0.42f;
            anim?.TriggerPunch();
            BaranovichiAudioSystem.Instance?.PlayPunch();
            float dmg = activeWeapon == WeaponSlot.Bat ? 48f : 22f;
            var npcs = FindObjectsByType<BaranovichiNPC>();
            foreach (var n in npcs)
            {
                if (n.health <= 0f) continue;
                Vector3 toN = n.transform.position - transform.position;
                if (toN.magnitude < 2.7f && Vector3.Dot(transform.forward, toN.normalized) > 0.2f)
                {
                    bool wasHostile = n.isHostile;
                    bool killed = n.TakeDamage(dmg, transform.forward * 3.5f);
                    if (killed)
                    {
                        moneyBYN += Random.Range(15, 45);
                        ChangeAuthority(wasHostile ? 8 : 4, wasHostile ? "Победа в уличной драке! (+8 авторитета)" : "Авторитет +4!");
                    }
                    police?.AddWanted(n.role == NPCRole.Police ? 2 : 1, currentCar);
                    break;
                }
            }
        }

        private void ToggleCar()
        {
            if (currentCar != null)
            {
                Vector3[] exits = {
                    currentCar.transform.position - currentCar.transform.right * 1.9f,
                    currentCar.transform.position + currentCar.transform.right * 1.9f,
                    currentCar.transform.position - currentCar.transform.forward * 2.6f,
                    currentCar.transform.position + Vector3.up * 1.6f
                };
                Vector3 safePos = exits[3];
                foreach (var ex in exits)
                {
                    if (!Physics.CheckSphere(ex + Vector3.up * 0.9f, 0.38f)) { safePos = ex + Vector3.up * 0.25f; break; }
                }
                currentCar.EjectAllPassengers();
                currentCar.isPlayerDriving = false;
                currentCar = null;
                cockpitCam = false;
                var vis = transform.Find("Visual");
                if (vis != null) vis.gameObject.SetActive(true);
                transform.position = safePos;
                cc.enabled = true;
                return;
            }

            var cars = FindObjectsByType<CarPhysicsController>();
            CarPhysicsController best = null;
            float bestDist = 5.5f;
            foreach (var c in cars)
            {
                float d = Vector3.Distance(transform.position, c.transform.position);
                if (d < bestDist) { bestDist = d; best = c; }
            }
            if (best != null)
            {
                if (best.npcDriver != null)
                {
                    best.EjectDriver(-best.transform.right);
                    police?.AddWanted(1, best);
                    police?.ShowBanner("Данил выкинул водителя из машины! (+1 ★)", 2.8f);
                }
                currentCar = best;
                police?.NotifyCarChanged(currentCar);
                var rb = currentCar.GetComponent<Rigidbody>();
                if (rb != null) rb.isKinematic = false;
                currentCar.isPlayerDriving = true;
                cc.enabled = false;
                var crb2 = currentCar.GetComponent<Rigidbody>();
                bool isTwoWheeler = crb2 != null && crb2.mass < 150f;
                var vis = transform.Find("Visual");
                if (vis != null) vis.gameObject.SetActive(isTwoWheeler && !cockpitCam);
            }
        }

        public void EjectFromVehicle(string reason, float dmg = 6f, bool knockDown = false)
        {
            if (currentCar == null) return;
            Vector3 away = (transform.position - currentCar.transform.position).normalized;
            ToggleCar();
            health = Mathf.Max(0f, health - dmg);
            if (knockDown && cc != null && cc.enabled)
            {
                cc.Move((away.sqrMagnitude > 0.01f ? away : transform.right) * 1.4f);
            }
            police?.ShowBanner(reason, 3.2f);
        }

        private void BoardNearestNPC()
        {
            if (currentCar == null || currentCar.passengers.Count >= currentCar.MaxPassengers)
            {
                police?.ShowBanner("В машине нет свободных мест!", 2f);
                return;
            }
            var npcs = FindObjectsByType<BaranovichiNPC>();
            BaranovichiNPC best = null;
            float bestD = 7.5f;
            foreach (var n in npcs)
            {
                if (n.health <= 0f || n.boardedCar != null || n.role == NPCRole.Police) continue;
                float d = Vector3.Distance(transform.position, n.transform.position);
                if (d < bestD) { bestD = d; best = n; }
            }
            if (best != null && currentCar.TryAddPassenger(best))
            {
                police?.ShowBanner($"Пассажир сел в авто ({1 + currentCar.passengers.Count}/{1 + currentCar.MaxPassengers})", 2.2f);
            }
        }

        public static string GetDistrictName(Vector3 p)
        {
            if (p.z > 950f && p.x < 450f) return "Северный";
            if (p.z > 850f && p.x >= 450f) return "Текстильный";
            if (p.z < -1500f && p.x < 1000f) return "Южный";
            if (p.x > 2200f && p.z < -800f) return "Боровки";
            if (p.x > 1100f && p.z < -400f) return "Военный городок";
            if (p.x > 350f && p.z >= -400f && p.z <= 850f) return "Полесский (Вокзал)";
            if (p.x < -350f && p.z < -250f) return "Западный (Больница)";
            return "Центр";
        }

        private void UpdateDistrictAndStreetBanner()
        {
            if (gtaDistrictPopupTimer > 0f) gtaDistrictPopupTimer -= Time.deltaTime;
            if (streetNotifyCooldown > 0f) streetNotifyCooldown -= Time.deltaTime;

            string curDistrict = GetDistrictName(transform.position);
            if (string.IsNullOrEmpty(lastDistrictName))
            {
                lastDistrictName = curDistrict;
            }
            else if (curDistrict != lastDistrictName)
            {
                lastDistrictName = curDistrict;
                gtaDistrictPopup = $"МИКРОРАЙОН: {curDistrict.ToUpper()}";
                gtaDistrictPopupTimer = 3.8f;
            }

            streetCheckTimer -= Time.deltaTime;
            if (streetCheckTimer <= 0f)
            {
                streetCheckTimer = 1.0f;
                var segs = BaranovichiCityLoader.RoadSegments;
                int bestIdx = -1;
                float bestD = 18f;
                for (int i = 0; i < segs.Count; i++)
                {
                    if (segs[i].code > 2) continue;
                    Vector3 mid = (segs[i].a + segs[i].b) * 0.5f;
                    float d = Vector2.Distance(new Vector2(transform.position.x, transform.position.z), new Vector2(mid.x, mid.z));
                    if (d < bestD) { bestD = d; bestIdx = i; }
                }
                if (bestIdx >= 0 && bestIdx != lastStreetSegIdx && lastStreetSegIdx >= 0 && streetNotifyCooldown <= 0f)
                {
                    if (segs[bestIdx].code != segs[lastStreetSegIdx].code || Vector3.Distance((segs[bestIdx].a + segs[bestIdx].b) * 0.5f, (segs[lastStreetSegIdx].a + segs[lastStreetSegIdx].b) * 0.5f) > 55f)
                    {
                        streetNotifyCooldown = 9f;
                        string roadKind = segs[bestIdx].code == 0 ? "Магистраль / Проспект" : segs[bestIdx].code == 1 ? "Главная улица" : "Жилая улица";
                        gtaDistrictPopup = $"{curDistrict} • {roadKind}";
                        gtaDistrictPopupTimer = 2.6f;
                    }
                }
                if (bestIdx >= 0) lastStreetSegIdx = bestIdx;
            }
        }

        public string GetWeaponLabel() => activeWeapon == WeaponSlot.Fists ? "Кулаки" : activeWeapon == WeaponSlot.Bat ? "Бита" : $"ПМ ({pistolAmmo}/{pistolReserve})";

        private void OnGUI()
        {
            if (GTAModernUI.Instance == null)
            {
                string wName = GetWeaponLabel();
                string authColor = authority >= AuthorityRespectThreshold ? "#8bc34a" : "#ff9800";
                string authTitle = authority >= AuthorityRespectThreshold ? "Уважаемый" : "Без авторитета (<65)";
                string timeStr = WeatherAndTimeSystem.Instance != null ? $" • {WeatherAndTimeSystem.Instance.GetFormattedTime()} ({WeatherAndTimeSystem.Instance.GetWeatherName()})" : "";
                GUI.Box(new Rect(14, 14, 415, 108), "");
                GUI.Label(new Rect(24, 20, 395, 22), $"<b>{GetDistrictName(transform.position)}{timeStr}</b> | HP: {Mathf.RoundToInt(health)} | {moneyBYN} BYN");
                GUI.Label(new Rect(24, 42, 350, 22), $"<color={authColor}><b>Авторитет: {authority}/{MaxAuthority}</b></color> ({authTitle})");
                GUI.Label(new Rect(24, 64, 350, 22), $"Оружие [1-3]: <b>{wName}</b> | ЛКМ — удар | V — уворот");
                GUI.Label(new Rect(24, 86, 350, 22), currentCar != null
                    ? $"Скорость: {Mathf.RoundToInt(currentCar.CurrentSpeedKmh)} км/ч | Места: {1 + currentCar.passengers.Count}/{1 + currentCar.MaxPassengers} | G — посадить | F — выйти"
                    : "P/Tab — телефон | E — диалог | F — авто | ПКМ — камера");
            }

            if (!string.IsNullOrEmpty(activeHarassWarning) && harassWarningTimer > 0f)
            {
                GUI.Box(new Rect(Screen.width * 0.5f - 250, Screen.height - 135, 500, 38), "");
                GUI.Label(new Rect(Screen.width * 0.5f - 238, Screen.height - 127, 476, 26), $"<color=#ffeb3b><b>{activeHarassWarning}</b></color>");
            }

            if (GTAModernUI.Instance == null && police != null && police.wantedLevel > 0)
            {
                GUI.Box(new Rect(Screen.width - 260, 14, 246, police.isHiddenFromPolice ? 66 : 42), "");
                string stars = new string('★', police.wantedLevel);
                GUI.Label(new Rect(Screen.width - 248, 22, 225, 22), $"<color=#ff5252><b>РОЗЫСК ГОВД: {stars}</b></color>");
                if (police.isHiddenFromPolice)
                {
                    GUI.Label(new Rect(Screen.width - 248, 46, 225, 22), $"<color=#8bc34a>Скрываемся во дворах: {Mathf.RoundToInt(police.escapeProgress * 100)}%</color>");
                }
            }

            if (police != null && police.bannerTimer > 0f)
            {
                GUI.Box(new Rect(Screen.width * 0.5f - 230, 18, 460, 34), "");
                GUI.Label(new Rect(Screen.width * 0.5f - 218, 25, 436, 24), $"<b>{police.statusBanner}</b>");
            }

            if (gtaDistrictPopupTimer > 0f && !string.IsNullOrEmpty(gtaDistrictPopup))
            {
                GUI.Box(new Rect(Screen.width - 370, Screen.height - 86, 350, 44), "");
                GUI.Label(new Rect(Screen.width - 356, Screen.height - 76, 326, 28), $"<size=14><color=#ffeb3b><b>{gtaDistrictPopup}</b></color></size>");
            }
        }
    }
}
