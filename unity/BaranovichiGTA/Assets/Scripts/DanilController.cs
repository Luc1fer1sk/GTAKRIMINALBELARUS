using UnityEngine;

namespace BaranovichiGTA
{
    /// <summary>
    /// Контроллер главного героя (Данил Мельник) в Unity: ходьба, бег, прыжок, посадка в машину (F).
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public class DanilController : MonoBehaviour
    {
        public float walkSpeed = 3.5f;
        public float runSpeed = 7.8f;
        public float jumpForce = 6.2f;
        public float gravity = -18f;
        public Transform cameraTransform;

        private CharacterController cc;
        private Vector3 velocity;
        private CarPhysicsController currentCar;

        private void Awake()
        {
            cc = GetComponent<CharacterController>();
        }

        private void Update()
        {
            if (Input.GetKeyDown(KeyCode.F))
            {
                ToggleCar();
            }

            if (currentCar != null)
            {
                transform.position = currentCar.transform.position - currentCar.transform.right * 1.8f;
                return;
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

            float spd = Input.GetKey(KeyCode.LeftShift) ? runSpeed : walkSpeed;
            if (cc.isGrounded && velocity.y < 0) velocity.y = -2f;
            if (cc.isGrounded && Input.GetKeyDown(KeyCode.Space)) velocity.y = jumpForce;
            velocity.y += gravity * Time.deltaTime;

            cc.Move((move * spd + velocity) * Time.deltaTime);
        }

        private void ToggleCar()
        {
            if (currentCar != null)
            {
                currentCar.isPlayerDriving = false;
                currentCar = null;
                cc.enabled = true;
                return;
            }

            var cars = FindObjectsByType<CarPhysicsController>(FindObjectsSortMode.None);
            CarPhysicsController best = null;
            float bestDist = 4.5f;
            foreach (var c in cars)
            {
                float d = Vector3.Distance(transform.position, c.transform.position);
                if (d < bestDist) { bestDist = d; best = c; }
            }
            if (best != null)
            {
                currentCar = best;
                currentCar.isPlayerDriving = true;
                cc.enabled = false;
            }
        }
    }
}
