using UnityEngine;

namespace BaranovichiGTA
{
    /// <summary>
    /// Плавная процедурная анимация человека: сгибание коленей и локтей, покачивание корпуса,
    /// разворот плеч при ходьбе/беге, удар рукой (TriggerPunch) и естественное дыхание на месте.
    /// </summary>
    public class HumanLocomotionAnimator : MonoBehaviour
    {
        public Transform legL, legR, kneeL, kneeR;
        public Transform armL, armR, elbowL, elbowR;
        public Transform torso, visualRoot;
        public float currentSpeed;
        public bool isGrounded = true;

        private float phase;
        private float smoothSpeed;
        private float punchTimer;
        private float dodgeTimer;
        private float dodgeSide = 1f;

        public void TriggerPunch()
        {
            punchTimer = 0.34f;
        }

        public void TriggerDodge(float sideSign = 1f)
        {
            dodgeTimer = 0.55f;
            dodgeSide = sideSign >= 0f ? 1f : -1f;
        }

        private void Update()
        {
            smoothSpeed = Mathf.Lerp(smoothSpeed, currentSpeed, Time.deltaTime * 12f);
            if (punchTimer > 0f) punchTimer -= Time.deltaTime;
            if (dodgeTimer > 0f) dodgeTimer -= Time.deltaTime;

            bool isRunning = smoothSpeed > 5.0f;

            if (dodgeTimer > 0f)
            {
                // Перекат/уклон корпусом при увороте
                float dNorm = Mathf.Sin((dodgeTimer / 0.55f) * Mathf.PI);
                if (torso != null) torso.localRotation = Quaternion.Euler(22f * dNorm, -25f * dodgeSide * dNorm, -28f * dodgeSide * dNorm);
                if (legL != null) legL.localRotation = Quaternion.Euler(-35f * dNorm, 0f, 0f);
                if (legR != null) legR.localRotation = Quaternion.Euler(25f * dNorm, 0f, 0f);
                if (kneeL != null) kneeL.localRotation = Quaternion.Euler(55f * dNorm, 0f, 0f);
                if (kneeR != null) kneeR.localRotation = Quaternion.Euler(40f * dNorm, 0f, 0f);
                if (armL != null) armL.localRotation = Quaternion.Euler(-40f * dNorm, 0f, 22f * dNorm);
                if (armR != null) armR.localRotation = Quaternion.Euler(-40f * dNorm, 0f, -22f * dNorm);
                if (visualRoot != null) visualRoot.localPosition = new Vector3(0f, -0.18f * dNorm, 0f);
                return;
            }

            if (!isGrounded)
            {
                // Реалистичная поза в прыжке / воздухе
                if (legL != null) legL.localRotation = Quaternion.Slerp(legL.localRotation, Quaternion.Euler(-38f, 0f, 0f), Time.deltaTime * 12f);
                if (legR != null) legR.localRotation = Quaternion.Slerp(legR.localRotation, Quaternion.Euler(24f, 0f, 0f), Time.deltaTime * 12f);
                if (kneeL != null) kneeL.localRotation = Quaternion.Slerp(kneeL.localRotation, Quaternion.Euler(65f, 0f, 0f), Time.deltaTime * 12f);
                if (kneeR != null) kneeR.localRotation = Quaternion.Slerp(kneeR.localRotation, Quaternion.Euler(28f, 0f, 0f), Time.deltaTime * 12f);
                if (armL != null) armL.localRotation = Quaternion.Slerp(armL.localRotation, Quaternion.Euler(-32f, 0f, 24f), Time.deltaTime * 12f);
                if (armR != null && punchTimer <= 0f) armR.localRotation = Quaternion.Slerp(armR.localRotation, Quaternion.Euler(20f, 0f, -24f), Time.deltaTime * 12f);
                if (torso != null) torso.localRotation = Quaternion.Slerp(torso.localRotation, Quaternion.Euler(10f, 0f, 0f), Time.deltaTime * 10f);
            }
            else if (smoothSpeed > 0.25f)
            {
                float freq = isRunning ? Mathf.Clamp(smoothSpeed * 1.45f, 7.5f, 11.5f) : Mathf.Clamp(smoothSpeed * 2.1f, 4.5f, 7.2f);
                phase += Time.deltaTime * freq;
                float s = Mathf.Sin(phase);
                float c = Mathf.Cos(phase);
                float legAmp = isRunning ? 46f : Mathf.Clamp(smoothSpeed * 8.5f, 18f, 32f);
                float armAmp = isRunning ? 52f : Mathf.Clamp(smoothSpeed * 7.0f, 14f, 28f);

                // Естественное сгибание колена при переносе ноги вперёд (максимум при c > 0 для левой и c < 0 для правой)
                float kL = isRunning ? Mathf.Clamp01(c * 0.7f + 0.35f) * 72f : Mathf.Max(0f, c) * 38f;
                float kR = isRunning ? Mathf.Clamp01(-c * 0.7f + 0.35f) * 72f : Mathf.Max(0f, -c) * 38f;

                float blend = Time.deltaTime * 16f;
                if (legL != null) legL.localRotation = Quaternion.Slerp(legL.localRotation, Quaternion.Euler(s * legAmp, 0f, 0f), blend);
                if (legR != null) legR.localRotation = Quaternion.Slerp(legR.localRotation, Quaternion.Euler(-s * legAmp, 0f, 0f), blend);
                if (kneeL != null) kneeL.localRotation = Quaternion.Slerp(kneeL.localRotation, Quaternion.Euler(kL, 0f, 0f), blend);
                if (kneeR != null) kneeR.localRotation = Quaternion.Slerp(kneeR.localRotation, Quaternion.Euler(kR, 0f, 0f), blend);

                // Согнутые в локтях руки при беге, расслабленные при ходьбе
                float elbowBase = isRunning ? -82f : -16f;
                if (armL != null) armL.localRotation = Quaternion.Slerp(armL.localRotation, Quaternion.Euler(-s * armAmp, 0f, 6f), blend);
                if (elbowL != null) elbowL.localRotation = Quaternion.Slerp(elbowL.localRotation, Quaternion.Euler(elbowBase - Mathf.Max(0f, s) * 18f, 0f, 0f), blend);

                if (armR != null && punchTimer <= 0f) armR.localRotation = Quaternion.Slerp(armR.localRotation, Quaternion.Euler(s * armAmp, 0f, -6f), blend);
                if (elbowR != null && punchTimer <= 0f) elbowR.localRotation = Quaternion.Slerp(elbowR.localRotation, Quaternion.Euler(elbowBase - Mathf.Max(0f, -s) * 18f, 0f, 0f), blend);

                if (torso != null)
                {
                    float lean = isRunning ? 14f : 4f;
                    torso.localRotation = Quaternion.Slerp(torso.localRotation, Quaternion.Euler(lean, s * (isRunning ? 9f : 4.5f), -s * 2.5f), blend);
                }
                if (visualRoot != null)
                {
                    float bob = Mathf.Abs(c) * (isRunning ? 0.055f : 0.025f);
                    visualRoot.localPosition = Vector3.Lerp(visualRoot.localPosition, new Vector3(0f, bob, 0f), blend);
                }
            }
            else
            {
                // Естественное дыхание и лёгкое покачивание в покое
                phase += Time.deltaTime * 2.2f;
                float breath = Mathf.Sin(phase);
                if (legL != null) legL.localRotation = Quaternion.Slerp(legL.localRotation, Quaternion.Euler(0f, -4f, 0f), Time.deltaTime * 10f);
                if (legR != null) legR.localRotation = Quaternion.Slerp(legR.localRotation, Quaternion.Euler(0f, 4f, 0f), Time.deltaTime * 10f);
                if (kneeL != null) kneeL.localRotation = Quaternion.Slerp(kneeL.localRotation, Quaternion.Euler(3f, 0f, 0f), Time.deltaTime * 10f);
                if (kneeR != null) kneeR.localRotation = Quaternion.Slerp(kneeR.localRotation, Quaternion.Euler(3f, 0f, 0f), Time.deltaTime * 10f);
                if (armL != null) armL.localRotation = Quaternion.Slerp(armL.localRotation, Quaternion.Euler(breath * 2f, 0f, 7f), Time.deltaTime * 10f);
                if (elbowL != null) elbowL.localRotation = Quaternion.Slerp(elbowL.localRotation, Quaternion.Euler(-14f, 0f, 0f), Time.deltaTime * 10f);
                if (armR != null && punchTimer <= 0f) armR.localRotation = Quaternion.Slerp(armR.localRotation, Quaternion.Euler(-breath * 2f, 0f, -7f), Time.deltaTime * 10f);
                if (elbowR != null && punchTimer <= 0f) elbowR.localRotation = Quaternion.Slerp(elbowR.localRotation, Quaternion.Euler(-14f, 0f, 0f), Time.deltaTime * 10f);
                if (torso != null) torso.localRotation = Quaternion.Slerp(torso.localRotation, Quaternion.Euler(breath * 1.4f, 0f, 0f), Time.deltaTime * 10f);
                if (visualRoot != null) visualRoot.localPosition = new Vector3(0f, breath * 0.008f, 0f);
            }

            if (punchTimer > 0f && armR != null)
            {
                // Резкий хук/джеб с разворотом плеч и отмахом левой руки
                float p = Mathf.Sin((punchTimer / 0.34f) * Mathf.PI);
                armR.localRotation = Quaternion.Euler(-96f * p, -14f * p, -6f);
                if (elbowR != null) elbowR.localRotation = Quaternion.Euler(-18f * (1f - p), 0f, 0f);
                if (armL != null) armL.localRotation = Quaternion.Euler(24f * p, 0f, 12f);
                if (torso != null) torso.localRotation = Quaternion.Euler(10f * p, -26f * p, 0f);
            }
        }
    }

    /// <summary>
    /// Строит реалистичную, сглаженную 3D-модель человека с коленями, локтями, скульптурной головой и одеждой.
    /// </summary>
    public static class CharacterVisualBuilder
    {
        public static GameObject BuildHumanVisual(Transform parent, NPCRole role, bool isDanil = false)
        {
            var root = new GameObject("Visual");
            root.transform.SetParent(parent, false);

            Color skinCol = new Color(0.86f, 0.69f, 0.57f);
            Color topCol, pantsCol, shoeCol = new Color(0.13f, 0.13f, 0.15f), hairCol = new Color(0.20f, 0.14f, 0.10f);

            if (isDanil)
            {
                topCol = new Color(0.35f, 0.39f, 0.36f);
                pantsCol = new Color(0.29f, 0.33f, 0.31f);
                hairCol = new Color(0.24f, 0.18f, 0.14f);
            }
            else if (role == NPCRole.Police)
            {
                topCol = new Color(0.09f, 0.15f, 0.28f);
                pantsCol = new Color(0.07f, 0.11f, 0.21f);
            }
            else if (role == NPCRole.Medic)
            {
                topCol = new Color(0.88f, 0.90f, 0.92f);
                pantsCol = new Color(0.12f, 0.33f, 0.52f);
            }
            else if (role == NPCRole.Fire)
            {
                topCol = new Color(0.18f, 0.20f, 0.22f);
                pantsCol = new Color(0.14f, 0.15f, 0.17f);
            }
            else if (role == NPCRole.Military)
            {
                topCol = new Color(0.22f, 0.28f, 0.16f);
                pantsCol = new Color(0.19f, 0.24f, 0.14f);
            }
            else
            {
                Color[] tops = {
                    new Color(0.22f, 0.28f, 0.34f), new Color(0.46f, 0.19f, 0.17f),
                    new Color(0.16f, 0.38f, 0.22f), new Color(0.14f, 0.29f, 0.52f),
                    new Color(0.58f, 0.38f, 0.13f), new Color(0.30f, 0.30f, 0.34f),
                    new Color(0.12f, 0.12f, 0.14f), new Color(0.52f, 0.48f, 0.42f)
                };
                Color[] pants = {
                    new Color(0.12f, 0.16f, 0.26f), // синие джинсы
                    new Color(0.09f, 0.09f, 0.11f), // чёрные спортивки
                    new Color(0.20f, 0.21f, 0.23f), // серые штаны
                    new Color(0.24f, 0.21f, 0.16f)  // хаки/чиносы
                };
                Color[] hairs = {
                    new Color(0.18f, 0.13f, 0.10f), new Color(0.35f, 0.25f, 0.17f),
                    new Color(0.62f, 0.49f, 0.29f), new Color(0.50f, 0.50f, 0.52f)
                };
                topCol = tops[Random.Range(0, tops.Length)];
                pantsCol = pants[Random.Range(0, pants.Length)];
                hairCol = hairs[Random.Range(0, hairs.Length)];
            }

            var matSkin = MakeLitMat(skinCol, 0.24f, 0f);
            var matTop = MakeLitMat(topCol, 0.14f, 0f);
            var matTopDark = MakeLitMat(topCol * 0.80f, 0.12f, 0f);
            var matPants = MakeLitMat(pantsCol, 0.13f, 0f);
            var matShoes = MakeLitMat(shoeCol, 0.30f, 0.05f);
            var matSole = MakeLitMat(new Color(0.86f, 0.86f, 0.84f), 0.20f, 0f);
            var matHair = MakeLitMat(hairCol, 0.18f, 0f);
            var matDark = MakeLitMat(new Color(0.07f, 0.07f, 0.08f), 0.35f, 0.1f);
            var matEyeWhite = MakeLitMat(Color.white, 0.65f, 0f);

            // Таз
            CreatePart(PrimitiveType.Capsule, "Pelvis", root.transform, new Vector3(0f, 0.85f, 0f), new Vector3(0.32f, 0.12f, 0.22f), matPants, Quaternion.Euler(0, 0, 90));

            // Ноги с коленями
            var legL = CreatePivot("LegL_Pivot", root.transform, new Vector3(-0.10f, 0.84f, 0f));
            CreatePart(PrimitiveType.Capsule, "ThighL", legL.transform, new Vector3(0f, -0.19f, 0f), new Vector3(0.14f, 0.21f, 0.14f), matPants);
            var kneeL = CreatePivot("KneeL_Pivot", legL.transform, new Vector3(0f, -0.39f, 0f));
            CreatePart(PrimitiveType.Capsule, "ShinL", kneeL.transform, new Vector3(0f, -0.19f, 0f), new Vector3(0.115f, 0.20f, 0.115f), matPants);
            CreatePart(PrimitiveType.Capsule, "ShoeL", kneeL.transform, new Vector3(0f, -0.40f, 0.04f), new Vector3(0.115f, 0.13f, 0.10f), matShoes, Quaternion.Euler(90, 0, 0));
            CreatePart(PrimitiveType.Cube, "SoleL", kneeL.transform, new Vector3(0f, -0.44f, 0.04f), new Vector3(0.12f, 0.028f, 0.25f), matSole);

            var legR = CreatePivot("LegR_Pivot", root.transform, new Vector3(0.10f, 0.84f, 0f));
            CreatePart(PrimitiveType.Capsule, "ThighR", legR.transform, new Vector3(0f, -0.19f, 0f), new Vector3(0.14f, 0.21f, 0.14f), matPants);
            var kneeR = CreatePivot("KneeR_Pivot", legR.transform, new Vector3(0f, -0.39f, 0f));
            CreatePart(PrimitiveType.Capsule, "ShinR", kneeR.transform, new Vector3(0f, -0.19f, 0f), new Vector3(0.115f, 0.20f, 0.115f), matPants);
            CreatePart(PrimitiveType.Capsule, "ShoeR", kneeR.transform, new Vector3(0f, -0.40f, 0.04f), new Vector3(0.115f, 0.13f, 0.10f), matShoes, Quaternion.Euler(90, 0, 0));
            CreatePart(PrimitiveType.Cube, "SoleR", kneeR.transform, new Vector3(0f, -0.44f, 0.04f), new Vector3(0.12f, 0.028f, 0.25f), matSole);

            // Округлый анатомический торс + плечи + воротник
            var torso = CreatePivot("Torso_Pivot", root.transform, new Vector3(0f, 0.90f, 0f));
            CreatePart(PrimitiveType.Capsule, "Chest", torso.transform, new Vector3(0f, 0.24f, 0f), new Vector3(0.36f, 0.27f, 0.23f), matTop);
            CreatePart(PrimitiveType.Sphere, "ShoulderL", torso.transform, new Vector3(-0.19f, 0.41f, 0f), new Vector3(0.13f, 0.13f, 0.13f), matTop);
            CreatePart(PrimitiveType.Sphere, "ShoulderR", torso.transform, new Vector3(0.19f, 0.41f, 0f), new Vector3(0.13f, 0.13f, 0.13f), matTop);
            CreatePart(PrimitiveType.Cylinder, "Collar", torso.transform, new Vector3(0f, 0.46f, 0f), new Vector3(0.16f, 0.035f, 0.16f), matTopDark);

            if (isDanil)
            {
                CreatePart(PrimitiveType.Sphere, "Hood", torso.transform, new Vector3(0f, 0.45f, -0.09f), new Vector3(0.24f, 0.15f, 0.16f), matTopDark);
                CreatePart(PrimitiveType.Cube, "Pocket", torso.transform, new Vector3(0f, 0.14f, 0.11f), new Vector3(0.22f, 0.13f, 0.03f), matTopDark);
                var bagMat = MakeLitMat(new Color(0.14f, 0.22f, 0.34f), 0.35f, 0.05f);
                CreatePart(PrimitiveType.Cube, "BagStrap", torso.transform, new Vector3(0.05f, 0.24f, 0f), new Vector3(0.035f, 0.44f, 0.23f), bagMat, Quaternion.Euler(0, 0, 32f));
                CreatePart(PrimitiveType.Cube, "Bag", torso.transform, new Vector3(0.20f, 0.05f, -0.04f), new Vector3(0.075f, 0.19f, 0.15f), bagMat);
            }
            else if (role == NPCRole.Fire)
            {
                var stripe = MakeLitMat(new Color(0.95f, 0.45f, 0.05f), 0.5f, 0f);
                CreatePart(PrimitiveType.Cylinder, "FireStripe", torso.transform, new Vector3(0f, 0.20f, 0f), new Vector3(0.365f, 0.035f, 0.235f), stripe);
            }

            // Руки с локтями
            var armL = CreatePivot("ArmL_Pivot", torso.transform, new Vector3(-0.21f, 0.40f, 0f));
            CreatePart(PrimitiveType.Capsule, "UpperArmL", armL.transform, new Vector3(0f, -0.13f, 0f), new Vector3(0.105f, 0.14f, 0.105f), matTop);
            var elbowL = CreatePivot("ElbowL_Pivot", armL.transform, new Vector3(0f, -0.26f, 0f));
            CreatePart(PrimitiveType.Capsule, "ForeArmL", elbowL.transform, new Vector3(0f, -0.12f, 0f), new Vector3(0.09f, 0.13f, 0.09f), matTop);
            CreatePart(PrimitiveType.Sphere, "HandL", elbowL.transform, new Vector3(0f, -0.26f, 0f), new Vector3(0.08f, 0.095f, 0.07f), matSkin);
            if (isDanil) CreatePart(PrimitiveType.Cylinder, "WatchL", elbowL.transform, new Vector3(0f, -0.21f, 0f), new Vector3(0.098f, 0.022f, 0.098f), matDark);

            var armR = CreatePivot("ArmR_Pivot", torso.transform, new Vector3(0.21f, 0.40f, 0f));
            CreatePart(PrimitiveType.Capsule, "UpperArmR", armR.transform, new Vector3(0f, -0.13f, 0f), new Vector3(0.105f, 0.14f, 0.105f), matTop);
            var elbowR = CreatePivot("ElbowR_Pivot", armR.transform, new Vector3(0f, -0.26f, 0f));
            CreatePart(PrimitiveType.Capsule, "ForeArmR", elbowR.transform, new Vector3(0f, -0.12f, 0f), new Vector3(0.09f, 0.13f, 0.09f), matTop);
            CreatePart(PrimitiveType.Sphere, "HandR", elbowR.transform, new Vector3(0f, -0.26f, 0f), new Vector3(0.08f, 0.095f, 0.07f), matSkin);

            // Шея и детальная голова
            CreatePart(PrimitiveType.Cylinder, "Neck", torso.transform, new Vector3(0f, 0.51f, 0f), new Vector3(0.095f, 0.06f, 0.095f), matSkin);
            var head = CreatePivot("Head", torso.transform, new Vector3(0f, 0.66f, 0f));
            CreatePart(PrimitiveType.Sphere, "Cranium", head.transform, Vector3.zero, new Vector3(0.20f, 0.245f, 0.215f), matSkin);
            CreatePart(PrimitiveType.Sphere, "Jaw", head.transform, new Vector3(0f, -0.055f, 0.015f), new Vector3(0.155f, 0.13f, 0.165f), matSkin);
            CreatePart(PrimitiveType.Sphere, "EarL", head.transform, new Vector3(-0.10f, 0f, 0f), new Vector3(0.028f, 0.052f, 0.038f), matSkin);
            CreatePart(PrimitiveType.Sphere, "EarR", head.transform, new Vector3(0.10f, 0f, 0f), new Vector3(0.028f, 0.052f, 0.038f), matSkin);
            CreatePart(PrimitiveType.Capsule, "Nose", head.transform, new Vector3(0f, -0.01f, 0.102f), new Vector3(0.026f, 0.028f, 0.030f), matSkin);
            CreatePart(PrimitiveType.Cube, "BrowL", head.transform, new Vector3(-0.040f, 0.040f, 0.095f), new Vector3(0.040f, 0.011f, 0.018f), matHair);
            CreatePart(PrimitiveType.Cube, "BrowR", head.transform, new Vector3(0.040f, 0.040f, 0.095f), new Vector3(0.040f, 0.011f, 0.018f), matHair);
            CreatePart(PrimitiveType.Sphere, "EyeWL", head.transform, new Vector3(-0.040f, 0.018f, 0.090f), new Vector3(0.030f, 0.020f, 0.018f), matEyeWhite);
            CreatePart(PrimitiveType.Sphere, "EyeWR", head.transform, new Vector3(0.040f, 0.018f, 0.090f), new Vector3(0.030f, 0.020f, 0.018f), matEyeWhite);
            CreatePart(PrimitiveType.Sphere, "PupilL", head.transform, new Vector3(-0.040f, 0.018f, 0.098f), new Vector3(0.015f, 0.015f, 0.012f), matDark);
            CreatePart(PrimitiveType.Sphere, "PupilR", head.transform, new Vector3(0.040f, 0.018f, 0.098f), new Vector3(0.015f, 0.015f, 0.012f), matDark);
            CreatePart(PrimitiveType.Cube, "Mouth", head.transform, new Vector3(0f, -0.056f, 0.093f), new Vector3(0.052f, 0.011f, 0.016f), MakeLitMat(new Color(0.55f, 0.30f, 0.28f), 0.2f, 0f));

            if (role == NPCRole.Police)
            {
                var capMat = MakeLitMat(new Color(0.08f, 0.13f, 0.25f), 0.3f, 0.1f);
                CreatePart(PrimitiveType.Cylinder, "PoliceCap", head.transform, new Vector3(0f, 0.10f, 0f), new Vector3(0.23f, 0.045f, 0.23f), capMat);
                CreatePart(PrimitiveType.Cube, "Visor", head.transform, new Vector3(0f, 0.075f, 0.102f), new Vector3(0.17f, 0.016f, 0.085f), matDark);
            }
            else
            {
                CreatePart(PrimitiveType.Sphere, "Hair", head.transform, new Vector3(0f, 0.045f, -0.018f), new Vector3(0.212f, 0.19f, 0.22f), matHair);
            }

            var anim = parent.gameObject.GetComponent<HumanLocomotionAnimator>() ?? parent.gameObject.AddComponent<HumanLocomotionAnimator>();
            anim.legL = legL.transform; anim.legR = legR.transform;
            anim.kneeL = kneeL.transform; anim.kneeR = kneeR.transform;
            anim.armL = armL.transform; anim.armR = armR.transform;
            anim.elbowL = elbowL.transform; anim.elbowR = elbowR.transform;
            anim.torso = torso.transform;
            anim.visualRoot = root.transform;

            return root;
        }

        private static GameObject CreatePivot(string name, Transform parent, Vector3 localPos)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            return go;
        }

        private static void CreatePart(PrimitiveType type, string name, Transform parent, Vector3 pos, Vector3 scale, Material mat, Quaternion? rot = null)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            Object.DestroyImmediate(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            if (rot.HasValue) go.transform.localRotation = rot.Value;
            go.GetComponent<Renderer>().sharedMaterial = mat;
        }

        private static Material MakeLitMat(Color col, float smoothness, float metallic)
        {
            var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            var m = new Material(shader);
            m.color = col;
            m.SetFloat("_Smoothness", smoothness);
            m.SetFloat("_Metallic", metallic);
            return m;
        }
    }
}
