using UnityEngine;

namespace BaranovichiGTA
{
    /// <summary>
    /// Реалистичная система розыска ГОВД Барановичей:
    /// - 1..5 звёзд розыска
    /// - Проверка прямой видимости (Line of Sight сквозь здания)
    /// - Скрытие во дворах/за домами (таймер 14 сек; смена машины ускоряет сброс в 2 раза!)
    /// </summary>
    public class PoliceSystem : MonoBehaviour
    {
        public int wantedLevel = 0;
        public bool isHiddenFromPolice = false;
        public float escapeProgress = 0f;
        public string statusBanner = "";
        public float bannerTimer = 0f;

        private float checkTimer = 0f;
        private float escapeTimer = 0f;
        private readonly float escapeDuration = 14f;
        private CarPhysicsController lastCrimeCar;
        private bool swappedCarWhileHidden = false;
        private Transform player;

        private void Start()
        {
            var pGo = GameObject.Find("DanilMelnik");
            if (pGo != null) player = pGo.transform;
        }

        public void AddWanted(int stars, CarPhysicsController currentCar = null)
        {
            int prev = wantedLevel;
            wantedLevel = Mathf.Clamp(wantedLevel + stars, 0, 5);
            isHiddenFromPolice = false;
            escapeTimer = 0f;
            escapeProgress = 0f;
            swappedCarWhileHidden = false;
            if (currentCar != null) lastCrimeCar = currentCar;
            if (prev == 0 && wantedLevel > 0) ShowBanner("РОЗЫСК ГОВД! Спрячься во дворах или смени машину!");
        }

        public void NotifyCarChanged(CarPhysicsController newCar)
        {
            if (wantedLevel > 0 && isHiddenFromPolice && newCar != lastCrimeCar)
            {
                swappedCarWhileHidden = true;
                ShowBanner("Машина сменена вне поля зрения — розыск спадает в 2 раза быстрее!");
            }
        }

        public void ShowBanner(string msg, float sec = 3.5f)
        {
            statusBanner = msg;
            bannerTimer = sec;
        }

        private void Update()
        {
            if (bannerTimer > 0f) bannerTimer -= Time.deltaTime;
            if (wantedLevel <= 0 || player == null)
            {
                isHiddenFromPolice = false;
                escapeTimer = 0f;
                escapeProgress = 0f;
                return;
            }

            checkTimer -= Time.deltaTime;
            if (checkTimer <= 0f)
            {
                checkTimer = 0.25f;
                bool spotted = false;
                Vector3 pEye = player.position + Vector3.up * 1.4f;
                var npcs = FindObjectsByType<BaranovichiNPC>();
                foreach (var n in npcs)
                {
                    if (n.role != NPCRole.Police || n.health <= 0f) continue;
                    float d = Vector3.Distance(n.transform.position, player.position);
                    if (d > 85f) continue;
                    if (d < 14f) { spotted = true; break; }
                    Vector3 cEye = n.transform.position + Vector3.up * 1.5f;
                    if (!Physics.Linecast(cEye, pEye, out RaycastHit hit) || hit.transform.root == player)
                    {
                        spotted = true;
                        break;
                    }
                }
                isHiddenFromPolice = !spotted;
            }

            if (isHiddenFromPolice)
            {
                float mult = swappedCarWhileHidden ? 2.0f : 1.0f;
                escapeTimer += Time.deltaTime * mult;
                escapeProgress = Mathf.Clamp01(escapeTimer / escapeDuration);
                if (escapeTimer >= escapeDuration)
                {
                    wantedLevel = 0;
                    isHiddenFromPolice = false;
                    escapeTimer = 0f;
                    escapeProgress = 0f;
                    swappedCarWhileHidden = false;
                    ShowBanner("Вы оторвались и скрылись от милиции ГОВД!", 4f);
                }
            }
            else
            {
                escapeTimer = Mathf.Max(0f, escapeTimer - Time.deltaTime * 1.5f);
                escapeProgress = Mathf.Clamp01(escapeTimer / escapeDuration);
            }
        }
    }
}
