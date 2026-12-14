using UnityEngine;
using UnityEngine.AI;

namespace BaranovichiGTA
{
    public enum NPCRole { Civil, Police, Medic, Fire, Military, OPG }

    /// <summary>
    /// Умный NPC на NavMeshAgent в Unity: патрулирование, уклонение от машин, преследование милицией и поддержка ОПГ.
    /// </summary>
    [RequireComponent(typeof(NavMeshAgent))]
    public class BaranovichiNPC : MonoBehaviour
    {
        public NPCRole role = NPCRole.Civil;
        public float wanderRadius = 45f;
        public float chaseRange = 75f;
        public float health = 100f;

        private NavMeshAgent agent;
        private Transform player;
        private float timer;

        private void Awake()
        {
            agent = GetComponent<NavMeshAgent>();
            var pGo = GameObject.Find("DanilMelnik");
            if (pGo != null) player = pGo.transform;
        }

        private void Update()
        {
            if (health <= 0 || !agent.isOnNavMesh) return;

            if (role == NPCRole.OPG && player != null)
            {
                float d = Vector3.Distance(transform.position, player.position);
                if (d > 4f && d < 80f)
                {
                    agent.speed = d > 10f ? 6.5f : 3.4f;
                    agent.SetDestination(player.position);
                }
                return;
            }

            timer -= Time.deltaTime;
            if (timer <= 0f || agent.remainingDistance < 1.5f)
            {
                timer = Random.Range(3f, 8f);
                Vector3 randDir = Random.insideUnitSphere * wanderRadius + transform.position;
                if (NavMesh.SamplePosition(randDir, out NavMeshHit hit, wanderRadius, NavMesh.AllAreas))
                {
                    agent.speed = 2.0f;
                    agent.SetDestination(hit.position);
                }
            }
        }
    }
}
