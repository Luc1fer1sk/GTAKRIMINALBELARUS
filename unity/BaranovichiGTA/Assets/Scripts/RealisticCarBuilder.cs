using UnityEngine;

namespace BaranovichiGTA
{
    public enum VehicleKind { Sedan, SUV, Van, Police, Ambulance, Fire, Bike, Scooter }

    /// <summary>
    /// Создаёт реалистичные автомобили Барановичей (седан, кроссовер/SUV, маршрутка, ППС, 103, МЧС)
    /// с реальной подвеской WheelCollider, колёсными арками, хромом, выхлопом,
    /// разнообразным металлик-окрасом и проработанным салоном внутри.
    /// </summary>
    public static class RealisticCarBuilder
    {
        public static readonly Color[] DiversePaints = {
            new Color(0.58f, 0.08f, 0.11f), // Вишнёвый металлик
            new Color(0.08f, 0.20f, 0.48f), // Тёмно-синий металлик
            new Color(0.09f, 0.34f, 0.19f), // Изумрудный
            new Color(0.07f, 0.08f, 0.10f), // Чёрный бумер
            new Color(0.76f, 0.78f, 0.80f), // Белый перламутр
            new Color(0.50f, 0.53f, 0.57f), // Серебристый
            new Color(0.22f, 0.24f, 0.27f), // Мокрый асфальт
            new Color(0.62f, 0.44f, 0.14f), // Бронзовый
            new Color(0.12f, 0.40f, 0.66f), // Кобальт
            new Color(0.68f, 0.28f, 0.07f), // Медный
            new Color(0.28f, 0.10f, 0.26f), // Баклажан
            new Color(0.07f, 0.36f, 0.38f), // Бирюзовый
            new Color(0.15f, 0.26f, 0.13f), // Хвойный
            new Color(0.38f, 0.35f, 0.31f), // Шампань
        };

        public static GameObject BuildCar(string name, VehicleKind kind, Color paint, Vector3 pos, Quaternion rot)
        {
            if (kind == VehicleKind.Bike || kind == VehicleKind.Scooter)
                return BuildTwoWheeler(name, kind, paint, pos, rot);

            var root = new GameObject(name);
            root.transform.SetPositionAndRotation(pos, rot);

            Color bodyCol = kind == VehicleKind.Police ? new Color(0.86f, 0.88f, 0.90f)
                : kind == VehicleKind.Ambulance ? new Color(0.88f, 0.89f, 0.90f)
                : kind == VehicleKind.Fire ? new Color(0.68f, 0.09f, 0.09f)
                : kind == VehicleKind.Van ? new Color(0.84f, 0.65f, 0.10f)
                : paint;

            var bodyMat = MakeLit(bodyCol, 0.90f, 0.60f);
            var darkMat = MakeLit(new Color(0.09f, 0.10f, 0.11f), 0.28f, 0.12f);
            var chromeMat = MakeLit(new Color(0.80f, 0.83f, 0.86f), 0.94f, 0.92f);
            var glassMat = MakeGlassMat();
            var headMat = MakeEmissiveMat(new Color(1.0f, 0.96f, 0.82f), 1.4f);
            var tailMat = MakeEmissiveMat(new Color(0.88f, 0.08f, 0.08f), 1.3f);

            bool isSuv = kind == VehicleKind.SUV;
            bool isVan = kind == VehicleKind.Van || kind == VehicleKind.Ambulance || kind == VehicleKind.Fire;
            float bodyW = isVan ? 1.92f : isSuv ? 1.86f : 1.78f;
            float bodyL = kind == VehicleKind.Fire ? 5.2f : isVan ? 4.65f : 4.45f;
            float zF = bodyL * 0.5f;
            float zR = -bodyL * 0.5f;

            var bodyRoot = new GameObject("BodyVisual").transform;
            bodyRoot.SetParent(root.transform, false);

            // Обтекаемый кузов: нижняя юбка, двери, передний/задний бамперы в цвет кузова + диффузор
            Part(PrimitiveType.Cube, "ChassisCore", bodyRoot, new Vector3(0f, 0.48f, 0f), new Vector3(bodyW - 0.06f, 0.36f, bodyL - 0.22f), bodyMat);
            Part(PrimitiveType.Cube, "BeltLine", bodyRoot, new Vector3(0f, 0.72f, -0.05f), new Vector3(bodyW, 0.20f, bodyL - 0.36f), bodyMat);
            Part(PrimitiveType.Cube, "FrontBumper", bodyRoot, new Vector3(0f, 0.40f, zF - 0.10f), new Vector3(bodyW - 0.04f, 0.24f, 0.22f), bodyMat);
            Part(PrimitiveType.Cube, "FrontLip", bodyRoot, new Vector3(0f, 0.25f, zF - 0.08f), new Vector3(bodyW - 0.14f, 0.08f, 0.20f), darkMat);
            Part(PrimitiveType.Cube, "RearBumper", bodyRoot, new Vector3(0f, 0.42f, zR + 0.10f), new Vector3(bodyW - 0.04f, 0.26f, 0.22f), bodyMat);
            Part(PrimitiveType.Cube, "RearDiffuser", bodyRoot, new Vector3(0f, 0.26f, zR + 0.08f), new Vector3(bodyW - 0.22f, 0.09f, 0.18f), darkMat);

            // Двойной хромированный выхлоп и дверные ручки
            Part(PrimitiveType.Cylinder, "ExhaustL", bodyRoot, new Vector3(-0.48f, 0.26f, zR - 0.01f), new Vector3(0.08f, 0.10f, 0.08f), chromeMat, Quaternion.Euler(90, 0, 0));
            Part(PrimitiveType.Cylinder, "ExhaustR", bodyRoot, new Vector3(0.48f, 0.26f, zR - 0.01f), new Vector3(0.08f, 0.10f, 0.08f), chromeMat, Quaternion.Euler(90, 0, 0));
            foreach (float sx in new[] { -bodyW * 0.505f, bodyW * 0.505f })
            {
                Part(PrimitiveType.Cube, "HandleF", bodyRoot, new Vector3(sx, 0.76f, 0.22f), new Vector3(0.03f, 0.04f, 0.16f), chromeMat);
                Part(PrimitiveType.Cube, "HandleR", bodyRoot, new Vector3(sx, 0.76f, -0.58f), new Vector3(0.03f, 0.04f, 0.16f), chromeMat);
            }

            if (!isVan)
            {
                // Покатый капот и крышка багажника
                Part(PrimitiveType.Cube, "Hood", bodyRoot, new Vector3(0f, isSuv ? 0.84f : 0.78f, 1.32f), new Vector3(bodyW - 0.14f, 0.14f, 1.48f), bodyMat, Quaternion.Euler(5f, 0f, 0f));
                Part(PrimitiveType.Cube, "Trunk", bodyRoot, new Vector3(0f, isSuv ? 0.90f : 0.82f, -1.55f), new Vector3(bodyW - 0.12f, 0.16f, isSuv ? 0.7f : 0.96f), bodyMat, Quaternion.Euler(-4f, 0f, 0f));
                Part(PrimitiveType.Cube, "Roof", bodyRoot, new Vector3(0f, isSuv ? 1.48f : 1.32f, isSuv ? -0.35f : -0.22f), new Vector3(bodyW - 0.30f, 0.08f, isSuv ? 2.15f : 1.52f), bodyMat);

                if (isSuv)
                {
                    foreach (float sx in new[] { -0.62f, 0.62f })
                        Part(PrimitiveType.Cube, "RoofRail", bodyRoot, new Vector3(sx, 1.54f, -0.35f), new Vector3(0.05f, 0.05f, 1.9f), chromeMat);
                }

                foreach (float sx in new[] { -(bodyW * 0.40f), bodyW * 0.40f })
                {
                    Part(PrimitiveType.Cube, "PillarA", bodyRoot, new Vector3(sx, isSuv ? 1.18f : 1.08f, 0.74f), new Vector3(0.06f, 0.56f, 0.08f), bodyMat, Quaternion.Euler(-38, 0, 0));
                    Part(PrimitiveType.Cube, "PillarB", bodyRoot, new Vector3(sx, isSuv ? 1.18f : 1.09f, -0.22f), new Vector3(0.06f, 0.48f, 0.08f), darkMat);
                    Part(PrimitiveType.Cube, "PillarC", bodyRoot, new Vector3(sx, isSuv ? 1.18f : 1.08f, isSuv ? -1.46f : -1.12f), new Vector3(0.08f, 0.54f, 0.12f), bodyMat, Quaternion.Euler(36, 0, 0));
                }

                Part(PrimitiveType.Cube, "Windshield", bodyRoot, new Vector3(0f, isSuv ? 1.18f : 1.08f, 0.74f), new Vector3(bodyW - 0.36f, 0.56f, 0.04f), glassMat, Quaternion.Euler(-38, 0, 0));
                Part(PrimitiveType.Cube, "RearGlass", bodyRoot, new Vector3(0f, isSuv ? 1.18f : 1.08f, isSuv ? -1.46f : -1.12f), new Vector3(bodyW - 0.36f, 0.54f, 0.04f), glassMat, Quaternion.Euler(36, 0, 0));
                Part(PrimitiveType.Cube, "SideGlassL", bodyRoot, new Vector3(-(bodyW * 0.42f), isSuv ? 1.18f : 1.09f, -0.26f), new Vector3(0.03f, 0.42f, isSuv ? 1.85f : 1.42f), glassMat);
                Part(PrimitiveType.Cube, "SideGlassR", bodyRoot, new Vector3(bodyW * 0.42f, isSuv ? 1.18f : 1.09f, -0.26f), new Vector3(0.03f, 0.42f, isSuv ? 1.85f : 1.42f), glassMat);
            }
            else
            {
                Part(PrimitiveType.Cube, "VanUpper", bodyRoot, new Vector3(0f, 1.38f, -0.18f), new Vector3(bodyW - 0.08f, 0.88f, bodyL - 0.65f), bodyMat);
                Part(PrimitiveType.Cube, "Windshield", bodyRoot, new Vector3(0f, 1.32f, zF - 0.30f), new Vector3(bodyW - 0.24f, 0.64f, 0.05f), glassMat, Quaternion.Euler(-20, 0, 0));
                Part(PrimitiveType.Cube, "SideGlass", bodyRoot, new Vector3(0f, 1.38f, -0.25f), new Vector3(bodyW + 0.01f, 0.46f, bodyL - 1.4f), glassMat);
            }

            // Хромированная решётка радиатора, фары, задние фонари, зеркала и номера BY-1
            Part(PrimitiveType.Cube, "Grille", bodyRoot, new Vector3(0f, 0.58f, zF - 0.04f), new Vector3(0.76f, 0.20f, 0.06f), darkMat);
            Part(PrimitiveType.Cube, "GrilleTrim", bodyRoot, new Vector3(0f, 0.58f, zF - 0.03f), new Vector3(0.80f, 0.23f, 0.03f), chromeMat);
            Part(PrimitiveType.Cube, "HeadL", bodyRoot, new Vector3(-0.64f, 0.62f, zF - 0.05f), new Vector3(0.34f, 0.13f, 0.08f), headMat);
            Part(PrimitiveType.Cube, "HeadR", bodyRoot, new Vector3(0.64f, 0.62f, zF - 0.05f), new Vector3(0.34f, 0.13f, 0.08f), headMat);
            Part(PrimitiveType.Cube, "TailL", bodyRoot, new Vector3(-0.62f, 0.64f, zR + 0.04f), new Vector3(0.38f, 0.13f, 0.08f), tailMat);
            Part(PrimitiveType.Cube, "TailR", bodyRoot, new Vector3(0.62f, 0.64f, zR + 0.04f), new Vector3(0.38f, 0.13f, 0.08f), tailMat);
            Part(PrimitiveType.Cube, "MirrorL", bodyRoot, new Vector3(-(bodyW * 0.5f + 0.08f), 0.92f, 0.52f), new Vector3(0.16f, 0.09f, 0.11f), bodyMat);
            Part(PrimitiveType.Cube, "MirrorR", bodyRoot, new Vector3(bodyW * 0.5f + 0.08f, 0.92f, 0.52f), new Vector3(0.16f, 0.09f, 0.11f), bodyMat);
            Part(PrimitiveType.Cube, "PlateF", bodyRoot, new Vector3(0f, 0.38f, zF + 0.02f), new Vector3(0.52f, 0.12f, 0.03f), MakeLit(Color.white, 0.3f, 0f));
            Part(PrimitiveType.Cube, "PlateR", bodyRoot, new Vector3(0f, 0.42f, zR - 0.02f), new Vector3(0.52f, 0.12f, 0.03f), MakeLit(Color.white, 0.3f, 0f));

            if (kind == VehicleKind.Police)
            {
                var pBlue = MakeLit(new Color(0.08f, 0.28f, 0.72f), 0.7f, 0.2f);
                Part(PrimitiveType.Cube, "PoliceStripe", bodyRoot, new Vector3(0f, 0.64f, 0f), new Vector3(bodyW + 0.02f, 0.18f, 3.6f), pBlue);
                Part(PrimitiveType.Cube, "SirenBlue", bodyRoot, new Vector3(-0.26f, 1.40f, -0.15f), new Vector3(0.42f, 0.11f, 0.22f), MakeEmissiveMat(new Color(0.15f, 0.50f, 1.0f), 1.8f));
                Part(PrimitiveType.Cube, "SirenRed", bodyRoot, new Vector3(0.26f, 1.40f, -0.15f), new Vector3(0.42f, 0.11f, 0.22f), MakeEmissiveMat(new Color(1.0f, 0.12f, 0.18f), 1.8f));
            }
            else if (kind == VehicleKind.Ambulance)
            {
                var aRed = MakeLit(new Color(0.84f, 0.10f, 0.12f), 0.6f, 0.1f);
                Part(PrimitiveType.Cube, "AmbStripe", bodyRoot, new Vector3(0f, 0.72f, -0.1f), new Vector3(bodyW + 0.02f, 0.18f, 4.1f), aRed);
                Part(PrimitiveType.Cylinder, "AmbBeacon", bodyRoot, new Vector3(0f, 1.90f, 1.4f), new Vector3(0.24f, 0.10f, 0.24f), MakeEmissiveMat(new Color(0.15f, 0.55f, 1.0f), 1.8f));
            }

            Transform steeringWheel = BuildInterior(bodyRoot, isVan, isSuv);

            // Физика и реальные WheelCollider-ы с подвеской
            var col = root.AddComponent<BoxCollider>();
            col.size = new Vector3(bodyW - 0.1f, isVan ? 1.45f : 1.05f, bodyL - 0.15f);
            col.center = new Vector3(0f, isVan ? 1.05f : 0.82f, 0f);
            var rb = root.AddComponent<Rigidbody>();
            rb.mass = isVan ? 2100f : isSuv ? 1750f : 1380f;

            var ctrl = root.AddComponent<CarPhysicsController>();
            BuildGTAInterior(bodyRoot, isVan, isSuv, ctrl);

            float xW = bodyW * 0.47f;
            float zW = isVan ? 1.48f : 1.34f;
            float rW = isSuv || isVan ? 0.37f : 0.34f;

            ctrl.wheelFL = CreateWheel(root.transform, new Vector3(-xW, rW, zW), rW, darkMat, chromeMat, out ctrl.meshFL);
            ctrl.wheelFR = CreateWheel(root.transform, new Vector3(xW, rW, zW), rW, darkMat, chromeMat, out ctrl.meshFR);
            ctrl.wheelRL = CreateWheel(root.transform, new Vector3(-xW, rW, -zW), rW, darkMat, chromeMat, out ctrl.meshRL);
            ctrl.wheelRR = CreateWheel(root.transform, new Vector3(xW, rW, -zW), rW, darkMat, chromeMat, out ctrl.meshRR);

            return root;
        }

        private static GameObject BuildTwoWheeler(string name, VehicleKind kind, Color paint, Vector3 pos, Quaternion rot)
        {
            bool isScooter = kind == VehicleKind.Scooter;
            var root = new GameObject(name);
            root.transform.SetPositionAndRotation(pos, rot);

            var frameMat = MakeLit(isScooter ? new Color(0.08f, 0.72f, 0.38f) : paint, 0.85f, 0.55f);
            var darkMat = MakeLit(new Color(0.10f, 0.11f, 0.12f), 0.30f, 0.1f);
            var chromeMat = MakeLit(new Color(0.82f, 0.85f, 0.88f), 0.92f, 0.90f);

            float rW = isScooter ? 0.13f : 0.33f;
            float zW = isScooter ? 0.48f : 0.58f;
            Part(PrimitiveType.Cube, "DeckOrFrame", root.transform, new Vector3(0f, isScooter ? 0.16f : 0.56f, 0f), new Vector3(isScooter ? 0.20f : 0.06f, 0.06f, isScooter ? 0.94f : 1.02f), frameMat);
            Part(PrimitiveType.Cylinder, "Stem", root.transform, new Vector3(0f, isScooter ? 0.64f : 0.72f, zW - 0.10f), new Vector3(0.04f, isScooter ? 0.48f : 0.32f, 0.04f), chromeMat);
            Part(PrimitiveType.Cube, "Handlebar", root.transform, new Vector3(0f, isScooter ? 1.08f : 1.00f, zW - 0.10f), new Vector3(0.54f, 0.035f, 0.035f), darkMat);
            if (!isScooter) Part(PrimitiveType.Cube, "Seat", root.transform, new Vector3(0f, 0.84f, -0.22f), new Vector3(0.16f, 0.06f, 0.26f), darkMat);

            var col = root.AddComponent<BoxCollider>();
            col.size = new Vector3(0.46f, 0.96f, 1.35f);
            col.center = new Vector3(0f, 0.66f, 0f);
            var rb = root.AddComponent<Rigidbody>();
            rb.mass = isScooter ? 90f : 75f;
            rb.linearDamping = 0.15f;
            rb.constraints = RigidbodyConstraints.FreezeRotationZ | RigidbodyConstraints.FreezeRotationX;
            var ctrl = root.AddComponent<CarPhysicsController>();
            ctrl.wheelFL = CreateWheel(root.transform, new Vector3(0f, rW, zW), rW, darkMat, chromeMat, out ctrl.meshFL, 0.03f, true);
            ctrl.wheelFR = ctrl.wheelFL;
            ctrl.wheelRL = CreateWheel(root.transform, new Vector3(0f, rW, -zW), rW, darkMat, chromeMat, out ctrl.meshRL, 0.03f, true);
            ctrl.wheelRR = ctrl.wheelRL;
            ctrl.maxMotorTorque = 260f;
            ctrl.maxSpeedKmh = isScooter ? 38f : 32f;
            return root;
        }

        public static void AttachWheelPhysics(GameObject carGo, bool isVan, bool isSuv, Color paint)
        {
            // Blender экспортирует Z-up, поворачиваем меш на +90 по X в систему Y-up Unity
            var meshPivot = new GameObject("FBX_MeshPivot").transform;
            meshPivot.SetParent(carGo.transform, false);
            var existing = new System.Collections.Generic.List<Transform>();
            for (int i = 0; i < carGo.transform.childCount; i++)
            {
                var ch = carGo.transform.GetChild(i);
                if (ch != meshPivot) existing.Add(ch);
            }
            foreach (var ch in existing) ch.SetParent(meshPivot, false);
            bool isExternalYUp = carGo.name.Contains("Ferrari");
            meshPivot.localRotation = isExternalYUp ? Quaternion.identity : Quaternion.Euler(90f, 0f, 0f);

            var darkMat = MakeLit(new Color(0.08f, 0.09f, 0.10f), 0.28f, 0.12f);
            var chromeMat = MakeLit(new Color(0.84f, 0.86f, 0.89f), 0.95f, 0.92f);
            var bodyMat = MakeLit(paint, 0.92f, 0.65f);
            bodyMat.mainTexture = MakeMetallicFlakeTex(paint);
            var glassMat = MakeGlassMat();
            var headMat = MakeEmissiveMat(new Color(1.0f, 0.96f, 0.82f), 1.6f);
            var tailMat = MakeEmissiveMat(new Color(0.90f, 0.08f, 0.08f), 1.4f);

            foreach (var r in carGo.GetComponentsInChildren<Renderer>())
            {
                var mats = r.sharedMaterials;
                bool changed = false;
                for (int i = 0; i < mats.Length; i++)
                {
                    if (mats[i] == null) continue;
                    string mn = mats[i].name;
                    if (mn.Contains("BodyPaint")) { mats[i] = bodyMat; changed = true; }
                    else if (mn.Contains("Glass")) { mats[i] = glassMat; changed = true; }
                    else if (mn.Contains("DarkTrim")) { mats[i] = darkMat; changed = true; }
                    else if (mn.Contains("Chrome")) { mats[i] = chromeMat; changed = true; }
                    else if (mn.Contains("Headlight")) { mats[i] = headMat; changed = true; }
                    else if (mn.Contains("Taillight")) { mats[i] = tailMat; changed = true; }
                }
                if (changed) r.sharedMaterials = mats;
            }

            float bodyW = isVan ? 1.92f : isSuv ? 1.88f : 1.80f;
            float bodyL = isVan ? 4.65f : isSuv ? 4.55f : 4.45f;
            if (carGo.GetComponent<Collider>() == null)
            {
                var col = carGo.AddComponent<BoxCollider>();
                col.size = new Vector3(bodyW - 0.1f, isVan ? 1.45f : 1.05f, bodyL - 0.15f);
                col.center = new Vector3(0f, isVan ? 1.05f : 0.82f, 0f);
            }
            if (carGo.GetComponent<Rigidbody>() == null)
            {
                var rb = carGo.AddComponent<Rigidbody>();
                rb.mass = isVan ? 2100f : isSuv ? 1750f : 1380f;
            }
            var ctrl = carGo.GetComponent<CarPhysicsController>() ?? carGo.AddComponent<CarPhysicsController>();
            BuildGTAInterior(carGo.transform, isVan, isSuv, ctrl);
            float xW = bodyW * 0.47f;
            float zW = isVan ? 1.46f : 1.34f;
            float rW = isSuv || isVan ? 0.36f : 0.33f;
            foreach (float sx in new[] { -(bodyW * 0.485f), bodyW * 0.485f })
            {
                foreach (float sz in new[] { zW, -zW })
                {
                    Part(PrimitiveType.Cube, "WheelArch", carGo.transform, new Vector3(sx, rW + 0.30f, sz), new Vector3(0.08f, 0.14f, rW * 2.15f), darkMat);
                }
            }
            var plateMat = MakeLit(new Color(0.92f, 0.93f, 0.95f), 0.3f, 0f);
            Part(PrimitiveType.Cube, "PlateF", carGo.transform, new Vector3(0f, 0.32f, bodyL * 0.5f + 0.01f), new Vector3(0.50f, 0.11f, 0.025f), plateMat);
            Part(PrimitiveType.Cube, "PlateR", carGo.transform, new Vector3(0f, 0.44f, -bodyL * 0.5f - 0.01f), new Vector3(0.50f, 0.11f, 0.025f), plateMat);

            ctrl.wheelFL = CreateWheel(carGo.transform, new Vector3(-xW, rW, zW), rW, darkMat, chromeMat, out ctrl.meshFL);
            ctrl.wheelFR = CreateWheel(carGo.transform, new Vector3(xW, rW, zW), rW, darkMat, chromeMat, out ctrl.meshFR);
            ctrl.wheelRL = CreateWheel(carGo.transform, new Vector3(-xW, rW, -zW), rW, darkMat, chromeMat, out ctrl.meshRL);
            ctrl.wheelRR = CreateWheel(carGo.transform, new Vector3(xW, rW, -zW), rW, darkMat, chromeMat, out ctrl.meshRR);
        }

        private static WheelCollider CreateWheel(Transform parent, Vector3 localPos, float radius, Material tireMat, Material rimMat, out Transform visualWheel, float halfWidth = 0.13f, bool isTwoWheeler = false)
        {
            var wcGo = new GameObject("WC");
            wcGo.transform.SetParent(parent, false);
            wcGo.transform.localPosition = localPos + Vector3.up * (isTwoWheeler ? 0.03f : 0.08f);
            var wc = wcGo.AddComponent<WheelCollider>();
            wc.radius = radius;
            wc.mass = isTwoWheeler ? 12f : 20f;
            wc.suspensionDistance = isTwoWheeler ? 0.07f : 0.22f;
            wc.suspensionSpring = isTwoWheeler
                ? new JointSpring { spring = 1800f, damper = 280f, targetPosition = 0.50f }
                : new JointSpring { spring = 28000f, damper = 3800f, targetPosition = 0.45f };
            var fwd = wc.forwardFriction; fwd.stiffness = 1.4f; wc.forwardFriction = fwd;
            var side = wc.sidewaysFriction; side.stiffness = 1.55f; wc.sidewaysFriction = side;

            var vis = new GameObject("WheelMesh").transform;
            vis.SetParent(parent, false);
            vis.localPosition = localPos;
            Part(PrimitiveType.Cylinder, "Tire", vis, Vector3.zero, new Vector3(radius * 2f, halfWidth, radius * 2f), tireMat, Quaternion.Euler(0, 0, 90));
            Part(PrimitiveType.Cylinder, "RimInner", vis, Vector3.zero, new Vector3(radius * 1.28f, halfWidth + 0.004f, radius * 1.28f), tireMat, Quaternion.Euler(0, 0, 90));
            Part(PrimitiveType.Cylinder, "RimHub", vis, Vector3.zero, new Vector3(radius * 0.42f, halfWidth + 0.012f, radius * 0.42f), rimMat, Quaternion.Euler(0, 0, 90));
            for (int s = 0; s < 5; s++)
            {
                Part(PrimitiveType.Cube, $"Spoke_{s}", vis, Vector3.zero, new Vector3(halfWidth * 2f + 0.018f, radius * 1.22f, radius * 0.14f), rimMat, Quaternion.Euler(s * 36f, 0f, 0f));
            }
            visualWheel = vis;
            return wc;
        }

        private static Transform BuildInterior(Transform parent, bool isVan, bool isSuv)
        {
            return null;
        }

        public static void BuildGTAInterior(Transform parent, bool isVan, bool isSuv, CarPhysicsController ctrl)
        {
            var dashMat = MakeLit(new Color(0.09f, 0.10f, 0.12f), 0.35f, 0.08f);
            var seatMat = MakeLit(new Color(0.15f, 0.16f, 0.19f), 0.22f, 0f);
            var chromeMat = MakeLit(new Color(0.82f, 0.85f, 0.88f), 0.92f, 0.9f);
            var screenMat = MakeEmissiveMat(new Color(0.08f, 0.28f, 0.45f), 1.1f);

            float yOff = isVan ? 0.20f : isSuv ? 0.08f : 0f;
            float zDash = isVan ? 1.38f : 0.58f;

            // Торпедо, козырёк приборки и дефлекторы
            Part(PrimitiveType.Cube, "GTA_Dash", parent, new Vector3(0f, 0.74f + yOff, zDash), new Vector3(1.44f, 0.24f, 0.40f), dashMat);
            Part(PrimitiveType.Cube, "GTA_HoodCluster", parent, new Vector3(-0.36f, 0.89f + yOff, zDash - 0.10f), new Vector3(0.42f, 0.12f, 0.22f), dashMat);
            Part(PrimitiveType.Cube, "GTA_Console", parent, new Vector3(0f, 0.54f + yOff, zDash - 0.50f), new Vector3(0.24f, 0.22f, 0.90f), dashMat);
            // Рычаг КПП с хромом
            Part(PrimitiveType.Cylinder, "GTA_Shifter", parent, new Vector3(0f, 0.69f + yOff, zDash - 0.35f), new Vector3(0.03f, 0.09f, 0.03f), chromeMat, Quaternion.Euler(10f, 0f, 0f));
            Part(PrimitiveType.Sphere, "GTA_ShiftKnob", parent, new Vector3(0f, 0.78f + yOff, zDash - 0.33f), new Vector3(0.06f, 0.06f, 0.06f), dashMat);
            // Салонное зеркало заднего вида
            Part(PrimitiveType.Cube, "GTA_RearMirror", parent, new Vector3(0f, 1.24f + yOff, zDash - 0.06f), new Vector3(0.24f, 0.06f, 0.03f), dashMat);

            // Живая цифровая приборка (скорость, передача, шкала RPM)
            var txtGo = new GameObject("GTA_DashSpeedText");
            txtGo.transform.SetParent(parent, false);
            txtGo.transform.localPosition = new Vector3(-0.36f, 0.87f + yOff, zDash - 0.21f);
            txtGo.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
            var tm = txtGo.AddComponent<TextMesh>();
            tm.text = "0 км/ч  [N]";
            tm.fontSize = 28;
            tm.characterSize = 0.012f;
            tm.anchor = TextAnchor.MiddleCenter;
            tm.color = new Color(0.45f, 0.90f, 1.0f);
            ctrl.dashSpeedText = tm;

            var rpmGo = Part(PrimitiveType.Cube, "GTA_RpmBar", parent, new Vector3(-0.36f, 0.82f + yOff, zDash - 0.21f), new Vector3(0.28f, 0.025f, 0.02f), MakeEmissiveMat(new Color(0.2f, 0.9f, 0.4f), 1.4f));
            ctrl.rpmBar = rpmGo.transform;
            ctrl.rpmBarRenderer = rpmGo.GetComponent<Renderer>();

            // Экран мультимедиа (Навигация / Барановичи FM)
            Part(PrimitiveType.Cube, "GTA_MediaScreen", parent, new Vector3(0f, 0.83f + yOff, zDash - 0.20f), new Vector3(0.26f, 0.15f, 0.03f), screenMat);
            var navGo = new GameObject("GTA_MediaText");
            navGo.transform.SetParent(parent, false);
            navGo.transform.localPosition = new Vector3(0f, 0.83f + yOff, zDash - 0.22f);
            navGo.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
            var navTm = navGo.AddComponent<TextMesh>();
            navTm.text = "БАРАНОВИЧИ FM\nGPS • 4G";
            navTm.fontSize = 22;
            navTm.characterSize = 0.009f;
            navTm.anchor = TextAnchor.MiddleCenter;
            navTm.alignment = TextAlignment.Center;
            navTm.color = Color.white;

            // 3-спицевый спортивный руль с хромированной эмблемой
            var swPivot = new GameObject("GTA_SteeringWheel").transform;
            swPivot.SetParent(parent, false);
            swPivot.localPosition = new Vector3(-0.36f, 0.83f + yOff, zDash - 0.30f);
            swPivot.localRotation = Quaternion.Euler(24f, 0f, 0f);
            Part(PrimitiveType.Cylinder, "SW_Rim", swPivot, Vector3.zero, new Vector3(0.32f, 0.022f, 0.32f), dashMat, Quaternion.Euler(90, 0, 0));
            Part(PrimitiveType.Cube, "SW_SpokesH", swPivot, Vector3.zero, new Vector3(0.28f, 0.035f, 0.028f), chromeMat);
            Part(PrimitiveType.Cube, "SW_SpokeV", swPivot, new Vector3(0f, -0.07f, 0f), new Vector3(0.035f, 0.14f, 0.028f), chromeMat);
            Part(PrimitiveType.Cylinder, "SW_Logo", swPivot, new Vector3(0f, 0f, -0.015f), new Vector3(0.08f, 0.01f, 0.08f), chromeMat, Quaternion.Euler(90, 0, 0));
            ctrl.steeringWheel = swPivot;

            // Спортивные сиденья с боковой поддержкой
            float zSeat = zDash - 0.58f;
            foreach (float sx in new[] { -0.36f, 0.36f })
            {
                Part(PrimitiveType.Cube, "GTA_SeatBase", parent, new Vector3(sx, 0.52f + yOff, zSeat), new Vector3(0.46f, 0.16f, 0.48f), seatMat);
                Part(PrimitiveType.Cube, "GTA_SeatBack", parent, new Vector3(sx, 0.78f + yOff, zSeat - 0.20f), new Vector3(0.44f, 0.48f, 0.12f), seatMat, Quaternion.Euler(-12, 0, 0));
                Part(PrimitiveType.Cube, "GTA_Headrest", parent, new Vector3(sx, 1.09f + yOff, zSeat - 0.25f), new Vector3(0.20f, 0.14f, 0.09f), seatMat);
            }
        }

        private static GameObject Part(PrimitiveType type, string name, Transform parent, Vector3 pos, Vector3 scale, Material mat, Quaternion? rot = null)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            Object.Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            if (rot.HasValue) go.transform.localRotation = rot.Value;
            go.GetComponent<Renderer>().sharedMaterial = mat;
            return go;
        }

        private static Material MakeLit(Color col, float smoothness, float metallic)
        {
            var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            var m = new Material(shader);
            col.a = 1f;
            m.color = col;
            m.SetFloat("_Smoothness", smoothness);
            m.SetFloat("_Metallic", metallic);
            return m;
        }

        private static Material MakeGlassMat()
        {
            var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            var m = new Material(shader);
            m.color = new Color(0.08f, 0.15f, 0.22f, 0.50f);
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", 0f);
            m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_ZWrite", 0f);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.renderQueue = 3000;
            m.SetFloat("_Smoothness", 0.95f);
            m.SetFloat("_Metallic", 0.2f);
            return m;
        }

        private static Material MakeEmissiveMat(Color col, float intensity)
        {
            var m = MakeLit(col, 0.8f, 0f);
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", col * intensity);
            return m;
        }

        private static Texture2D MakeMetallicFlakeTex(Color baseCol)
        {
            var tex = new Texture2D(128, 128, TextureFormat.RGBA32, true);
            tex.wrapMode = TextureWrapMode.Repeat;
            var pixels = new Color[128 * 128];
            for (int y = 0; y < 128; y++)
            {
                for (int x = 0; x < 128; x++)
                {
                    float n = Mathf.PerlinNoise(x * 0.25f, y * 0.25f) * 0.06f;
                    float flake = ((x * 73 + y * 151) % 29 == 0) ? 0.04f : 0f;
                    float v = Mathf.Clamp01(0.93f + n + flake);
                    pixels[y * 128 + x] = new Color(v, v, v, 1f);
                }
            }
            tex.SetPixels(pixels);
            tex.Apply();
            return tex;
        }
    }
}
