using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

public static class RacingCarBuilder
{
    const string Folder = "Assets/RacingCar/Generated";
    const float Radius = 0.38f;
    const float Width = 0.32f;
    const int IgnoreRaycastLayer = 2;

    const float HalfRoad = 8f;
    const float Spacing = 4f;
    const float WallThickness = 1f;
    const float WallHeight = 1.6f;
    const float WallGap = 0.5f;
    const int CheckpointCount = 8;
    const int SamplesPerSegment = 40;
    const int InnerGap = 9;
    const int OuterGap = 9;


    static readonly Vector3[] Control =
    {
        P(0, 0), P(0, 120), P(0, 240), P(35, 320), P(110, 365), P(200, 350), P(265, 290), P(270, 210),
        P(215, 150), P(160, 100), P(165, 30), P(230, -30), P(245, -110), P(215, -175), P(150, -190),
        P(100, -140), P(50, -90), P(15, -45)
    };

    static Vector3 P(float x, float z) { return new Vector3(x, 0f, z); }

    enum Style { Roadster, Rally, GT }

    class CarSpec
    {
        public string name, description;
        public Color paint;
        public Style style;
        public float mass, enginePower, maxDriveForce, brakeForce, drag, nitrousForce;
        public float maxSteer, highSpeedSteer, antiRoll, downforce, centerOfMassY;
        public float spring, damper, maxLength, minLength;
        public float frontFriction, rearFriction, frontSideGrip, rearSideGrip, handbrakeGrip;
        public float steerFadeKmh = 200f;
        public bool frontDriven, rearDriven;
    }

    static readonly CarSpec[] Specs =
    {
        new CarSpec
        {
            name = "Drifter", style = Style.Roadster, paint = new Color(0.85f, 0.08f, 0.08f),
            description = "Rear-wheel drive with a loose tail. Composed in normal corners; pull the handbrake or stab the throttle to swing it out.",
            mass = 1200f, enginePower = 128000f, maxDriveForce = 5800f, brakeForce = 14000f, drag = 1.0f, nitrousForce = 1800f,
            maxSteer = 30f, highSpeedSteer = 8f, steerFadeKmh = 90f, antiRoll = 8000f, downforce = 2.0f, centerOfMassY = -0.15f,
            spring = 30000f, damper = 4000f, maxLength = 0.40f, minLength = 0.10f,
            frontFriction = 1.3f, rearFriction = 1.25f, frontSideGrip = 0.5f, rearSideGrip = 0.5f, handbrakeGrip = 0.2f,
            frontDriven = false, rearDriven = true
        },
        new CarSpec
        {
            name = "Rally Raider", style = Style.Rally, paint = new Color(1f, 0.5f, 0.05f),
            description = "All-wheel drive with huge grip and soft long-travel suspension. Slower, but it sticks to the road and shrugs off bumps.",
            mass = 1300f, enginePower = 95000f, maxDriveForce = 8000f, brakeForce = 14000f, drag = 1.3f, nitrousForce = 1600f,
            maxSteer = 34f, highSpeedSteer = 12f, antiRoll = 7000f, downforce = 2.0f, centerOfMassY = -0.20f,
            spring = 24000f, damper = 4400f, maxLength = 0.50f, minLength = 0.10f,
            frontFriction = 1.7f, rearFriction = 1.7f, frontSideGrip = 0.6f, rearSideGrip = 0.6f, handbrakeGrip = 0.5f,
            frontDriven = true, rearDriven = true
        },
        new CarSpec
        {
            name = "Bullet GT", style = Style.GT, paint = new Color(0.1f, 0.45f, 1f),
            description = "The fastest car: low drag, strong downforce and a big engine. Needs long braking zones and a steady hand.",
            mass = 1000f, enginePower = 215000f, maxDriveForce = 6000f, brakeForce = 16000f, drag = 0.55f, nitrousForce = 2200f,
            maxSteer = 26f, highSpeedSteer = 6f, antiRoll = 12000f, downforce = 4.0f, centerOfMassY = -0.15f,
            spring = 38000f, damper = 5200f, maxLength = 0.30f, minLength = 0.10f,
            frontFriction = 1.3f, rearFriction = 1.25f, frontSideGrip = 0.5f, rearSideGrip = 0.5f, handbrakeGrip = 0.35f,
            frontDriven = false, rearDriven = true
        },
    };

    class TrackMaterials
    {
        public Material grass, road, wallRed, wallWhite, finishStrip, finishBanner, checkpoint, post, obstacle;
        public PhysicsMaterial wallPhysics;
    }

    [MenuItem("Tools/Build Racing Car")]
    public static void Build()
    {
        if (EditorApplication.isPlaying)
        {
            Debug.LogWarning("Exit Play mode first.");
            return;
        }

        Directory.CreateDirectory(Folder + "/Cars");
        AssetDatabase.Refresh();

        Material tread = MakeMaterial("Tread", Color.white, SaveTexture("WheelTread", 128, 128, TreadPixel));
        Material side = MakeMaterial("WheelSide", Color.white, SaveTexture("WheelSide", 512, 512, SidePixel));
        Material dark = MakeMaterial("CarDark", new Color(0.08f, 0.09f, 0.11f), null);
        Material yellow = MakeMaterial("CarYellow", new Color(1f, 0.8f, 0.1f), null);

        Texture2D checker = SaveTexture("Checker", 128, 128, CheckerPixel);
        TrackMaterials tm = new TrackMaterials();
        tm.grass = MakeMaterial("Grass", Color.white, SaveTexture("GrassTex", 256, 256, GrassPixel));
        tm.road = MakeMaterial("Asphalt", Color.white, SaveTexture("AsphaltTex", 256, 256, AsphaltPixel));
        if (tm.road.HasProperty("_Cull")) tm.road.SetFloat("_Cull", 0f);          // visible from both sides, just in case
        tm.wallRed = MakeMaterial("WallRed", new Color(0.85f, 0.1f, 0.1f), null);
        tm.wallWhite = MakeMaterial("WallWhite", new Color(0.92f, 0.92f, 0.92f), null);
        tm.finishStrip = MakeMaterial("FinishStrip", Color.white, checker);
        tm.finishStrip.mainTextureScale = new Vector2(HalfRoad, 1.5f);
        tm.finishBanner = MakeMaterial("FinishBanner", Color.white, checker);
        tm.finishBanner.mainTextureScale = new Vector2(10f, 1f);
        tm.checkpoint = MakeMaterial("CheckpointBanner", new Color(0.2f, 0.8f, 1f), null);
        tm.post = MakeMaterial("GatePost", new Color(0.9f, 0.9f, 0.9f), null);
        tm.obstacle = MakeMaterial("Obstacle", new Color(0.95f, 0.65f, 0.1f), null);
        tm.wallPhysics = MakeSlidingMaterial("WallPhysics");
        PhysicsMaterial carPhysics = MakeSlidingMaterial("CarBodyPhysics");
        Material ghost = MakeGhostMaterial();
        foreach (Material m in new[] { tm.finishStrip, tm.finishBanner }) EditorUtility.SetDirty(m);

        Mesh wheelMesh = MakeWheelMesh();
        AssetDatabase.CreateAsset(wheelMesh, Folder + "/WheelMesh.asset");

        GameObject[] prefabs = new GameObject[Specs.Length];
        for (int i = 0; i < Specs.Length; i++)
        {
            Material paint = MakeMaterial("CarPaint_" + Specs[i].name.Replace(" ", ""), Specs[i].paint, null);
            prefabs[i] = BuildCarPrefab(Specs[i], wheelMesh, tread, side, paint, dark, yellow, carPhysics);
        }

        foreach (string old in new[] { "RaycastRacingCar", "TestTrack", "Track", "RaceManager", "StartPoint", "FinishLine" })
            DestroyIfExists(old);

        TrackData track = BuildTrack(tm);

        FollowCamera follow;
        Camera camera = SetupCameraAndLight(out follow);
        BuildRaceManager(prefabs, track, ghost, camera, follow);

        AssetDatabase.SaveAssets();
        EditorSceneManager.MarkSceneDirty(track.gameObject.scene);
        Selection.activeGameObject = GameObject.Find("RaceManager");
        Debug.Log("Racing game built. Save the scene, press Play and pick a car.");
    }

    [MenuItem("Tools/Racing Car/Clear Leaderboard and Ghost")]
    public static void ClearSavedData()
    {
        Leaderboard.Clear();
        GhostStore.Clear();
        Debug.Log("Leaderboard and ghost cleared.");
    }


    static GameObject BuildCarPrefab(CarSpec spec, Mesh wheelMesh, Material tread, Material side,
                                     Material paint, Material dark, Material yellow, PhysicsMaterial bodyPhysics)
    {
        GameObject car = new GameObject(spec.name);

        Rigidbody body = car.AddComponent<Rigidbody>();
        body.mass = spec.mass;
        body.linearDamping = 0f;
        body.angularDamping = 0.05f;
        body.interpolation = RigidbodyInterpolation.Interpolate;
        body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;

        BoxCollider box = car.AddComponent<BoxCollider>();
        box.center = new Vector3(0f, 0.25f, 0f);
        box.size = new Vector3(2.2f, 0.45f, 3.8f);
        box.sharedMaterial = bodyPhysics;

        Transform t = car.transform;
        Part(t, "Chassis", new Vector3(0f, 0.22f, 0f), new Vector3(1.45f, 0.35f, 3.6f), paint);
        Part(t, "Nose", new Vector3(0f, 0.13f, 2.05f), new Vector3(1.1f, 0.16f, 0.55f), paint);
        Part(t, "FrontSplitter", new Vector3(0f, 0.04f, 2.3f), new Vector3(1.8f, 0.07f, 0.35f), dark);

        switch (spec.style)
        {
            case Style.Roadster:
                Part(t, "Cockpit", new Vector3(0f, 0.58f, -0.35f), new Vector3(1.05f, 0.4f, 1.35f), dark);
                Part(t, "Spoiler", new Vector3(0f, 0.82f, -1.8f), new Vector3(1.8f, 0.07f, 0.4f), dark);
                Part(t, "SpoilerPostL", new Vector3(-0.55f, 0.6f, -1.75f), new Vector3(0.08f, 0.45f, 0.15f), dark);
                Part(t, "SpoilerPostR", new Vector3(0.55f, 0.6f, -1.75f), new Vector3(0.08f, 0.45f, 0.15f), dark);
                break;

            case Style.Rally:
                Part(t, "Cockpit", new Vector3(0f, 0.68f, -0.2f), new Vector3(1.2f, 0.6f, 1.7f), dark);
                Part(t, "RoofLights", new Vector3(0f, 1.04f, 0.1f), new Vector3(1.0f, 0.1f, 0.25f), yellow);
                Part(t, "Spoiler", new Vector3(0f, 0.9f, -1.8f), new Vector3(1.5f, 0.07f, 0.35f), dark);
                Part(t, "SpoilerPostL", new Vector3(-0.5f, 0.65f, -1.75f), new Vector3(0.08f, 0.55f, 0.15f), dark);
                Part(t, "SpoilerPostR", new Vector3(0.5f, 0.65f, -1.75f), new Vector3(0.08f, 0.55f, 0.15f), dark);
                break;

            case Style.GT:
                Part(t, "Cockpit", new Vector3(0f, 0.5f, -0.2f), new Vector3(0.9f, 0.28f, 1.2f), dark);
                Part(t, "Stripe", new Vector3(0f, 0.405f, 0.3f), new Vector3(0.3f, 0.02f, 3.0f), yellow);
                Part(t, "Wing", new Vector3(0f, 1.0f, -1.85f), new Vector3(2.0f, 0.08f, 0.5f), dark);
                Part(t, "WingPostL", new Vector3(-0.7f, 0.7f, -1.8f), new Vector3(0.08f, 0.65f, 0.15f), dark);
                Part(t, "WingPostR", new Vector3(0.7f, 0.7f, -1.8f), new Vector3(0.08f, 0.65f, 0.15f), dark);
                break;
        }

        RaycastCarController controller = car.AddComponent<RaycastCarController>();
        controller.enginePower = spec.enginePower;
        controller.maxDriveForce = spec.maxDriveForce;
        controller.brakeForce = spec.brakeForce;
        controller.dragCoefficient = spec.drag;
        controller.nitrousForce = spec.nitrousForce;
        controller.maxSteerAngle = spec.maxSteer;
        controller.highSpeedSteerAngle = spec.highSpeedSteer;
        controller.steerFadeSpeedKmh = spec.steerFadeKmh;
        controller.antiRollStrength = spec.antiRoll;
        controller.downforce = spec.downforce;
        controller.centerOfMass = new Vector3(0f, spec.centerOfMassY, 0f);

        string[] names = { "Wheel_FL", "Wheel_FR", "Wheel_RL", "Wheel_RR" };
        for (int i = 0; i < 4; i++)
        {
            bool front = i < 2;
            float x = i % 2 == 0 ? -0.95f : 0.95f;
            float z = front ? 1.35f : -1.35f;

            GameObject mount = new GameObject(names[i]);
            mount.transform.SetParent(t, false);
            mount.transform.localPosition = new Vector3(x, 0.1f, z);

            GameObject visual = new GameObject("Visual");
            visual.transform.SetParent(mount.transform, false);
            visual.transform.localPosition = Vector3.down * spec.maxLength;
            visual.AddComponent<MeshFilter>().sharedMesh = wheelMesh;
            visual.AddComponent<MeshRenderer>().sharedMaterials = new[] { tread, side };

            RaycastWheel wheel = mount.AddComponent<RaycastWheel>();
            wheel.visual = visual.transform;
            wheel.radius = Radius;
            wheel.steers = front;
            wheel.driven = front ? spec.frontDriven : spec.rearDriven;
            wheel.handbrakeWheel = !front;
            wheel.springStrength = spec.spring;
            wheel.damperStrength = spec.damper;
            wheel.maxLength = spec.maxLength;
            wheel.minLength = spec.minLength;
            wheel.friction = front ? spec.frontFriction : spec.rearFriction;
            wheel.sideGrip = front ? spec.frontSideGrip : spec.rearSideGrip;
            wheel.handbrakeGrip = spec.handbrakeGrip;
            controller.wheels[i] = wheel;
        }

        CarProfile profile = car.AddComponent<CarProfile>();
        profile.displayName = spec.name;
        profile.description = spec.description;
        profile.accent = spec.paint;

        foreach (Transform child in car.GetComponentsInChildren<Transform>())
            child.gameObject.layer = IgnoreRaycastLayer;

        string path = $"{Folder}/Cars/{spec.name.Replace(" ", "")}.prefab";
        GameObject prefab = PrefabUtility.SaveAsPrefabAsset(car, path);
        Object.DestroyImmediate(car);
        return prefab;
    }

    static void Part(Transform parent, string name, Vector3 position, Vector3 size, Material material)
    {
        GameObject part = GameObject.CreatePrimitive(PrimitiveType.Cube);
        part.name = name;
        Object.DestroyImmediate(part.GetComponent<Collider>());
        part.transform.SetParent(parent, false);
        part.transform.localPosition = position;
        part.transform.localScale = size;
        part.GetComponent<Renderer>().sharedMaterial = material;
    }

    static Mesh MakeWheelMesh()
    {
        const int segments = 48;
        var vertices = new List<Vector3>();
        var normals = new List<Vector3>();
        var uvs = new List<Vector2>();
        var tread = new List<int>();
        var sides = new List<int>();
        float half = Width * 0.5f;

        for (int i = 0; i <= segments; i++)
        {
            float a = i * Mathf.PI * 2f / segments;
            Vector3 n = new Vector3(0f, Mathf.Cos(a), Mathf.Sin(a));
            for (int s = 0; s < 2; s++)
            {
                vertices.Add(n * Radius + Vector3.right * (s == 0 ? -half : half));
                normals.Add(n);
                uvs.Add(new Vector2(i * 10f / segments, s));
            }
        }
        for (int i = 0; i < segments; i++)
        {
            int v = i * 2;
            Triangle(tread, vertices, v, v + 1, v + 2, normals[v]);
            Triangle(tread, vertices, v + 1, v + 3, v + 2, normals[v + 1]);
        }

        for (int s = -1; s <= 1; s += 2)
        {
            int center = vertices.Count;
            vertices.Add(Vector3.right * (s * half));
            normals.Add(Vector3.right * s);
            uvs.Add(new Vector2(0.5f, 0.5f));

            for (int i = 0; i <= segments; i++)
            {
                float a = i * Mathf.PI * 2f / segments;
                float y = Mathf.Cos(a), z = Mathf.Sin(a);
                vertices.Add(new Vector3(s * half, y * Radius, z * Radius));
                normals.Add(Vector3.right * s);
                uvs.Add(new Vector2(0.5f + s * z * 0.5f, 0.5f + y * 0.5f));
            }
            for (int i = 1; i <= segments; i++)
                Triangle(sides, vertices, center, center + i, center + i + 1, Vector3.right * s);
        }

        Mesh mesh = new Mesh { name = "WheelMesh" };
        mesh.SetVertices(vertices);
        mesh.SetNormals(normals);
        mesh.SetUVs(0, uvs);
        mesh.subMeshCount = 2;
        mesh.SetTriangles(tread, 0);
        mesh.SetTriangles(sides, 1);
        mesh.RecalculateBounds();
        mesh.RecalculateTangents();
        return mesh;
    }

    static void Triangle(List<int> list, List<Vector3> v, int a, int b, int c, Vector3 facing)
    {
        bool correct = Vector3.Dot(Vector3.Cross(v[b] - v[a], v[c] - v[a]), facing) > 0f;
        list.Add(a);
        list.Add(correct ? b : c);
        list.Add(correct ? c : b);
    }


    static TrackData BuildTrack(TrackMaterials tm)
    {
        Vector3[] c = BuildCenterline();
        int n = c.Length;
        int apex = FindApex(c);

        GameObject root = new GameObject("Track");
        TrackData data = root.AddComponent<TrackData>();

        Vector3 min = c[0], max = c[0];
        foreach (Vector3 p in c) { min = Vector3.Min(min, p); max = Vector3.Max(max, p); }
        Vector3 size = new Vector3(max.x - min.x + 400f, 1f, max.z - min.z + 400f);
        Vector3 middle = new Vector3((min.x + max.x) * 0.5f, -0.5f, (min.z + max.z) * 0.5f);
        tm.grass.mainTextureScale = new Vector2(size.x / 12f, size.z / 12f);
        EditorUtility.SetDirty(tm.grass);
        Box(root.transform, "Ground", middle, size, Quaternion.identity, tm.grass, true);

        GameObject road = new GameObject("Road");
        road.transform.SetParent(root.transform, false);
        Mesh roadMesh = BuildRoadMesh(c);
        AssetDatabase.CreateAsset(roadMesh, Folder + "/RoadMesh.asset");
        road.AddComponent<MeshFilter>().sharedMesh = roadMesh;
        road.AddComponent<MeshRenderer>().sharedMaterial = tm.road;

        int innerSide = TurnsRight(c, apex) ? 1 : -1;
        Transform walls = new GameObject("Walls").transform;
        walls.SetParent(root.transform, false);
        float offset = HalfRoad + WallGap + WallThickness * 0.5f;
        for (int side = -1; side <= 1; side += 2)
        {
            for (int i = 0; i < n; i++)
            {
                int next = (i + 1) % n;
                int distance = CircularDistance(i, apex, n);
                if (distance <= (side == innerSide ? InnerGap : OuterGap)) continue;

                Vector3 a = c[i] + Right(c, i) * side * offset;
                Vector3 b = c[next] + Right(c, next) * side * offset;
                Vector3 direction = b - a;
                Vector3 position = (a + b) * 0.5f + Vector3.up * WallHeight * 0.5f;
                Vector3 scale = new Vector3(WallThickness, WallHeight, direction.magnitude + 0.6f);
                Material material = (i / 3) % 2 == 0 ? tm.wallRed : tm.wallWhite;

                GameObject wall = Box(walls, "Wall", position, scale, Quaternion.LookRotation(direction.normalized), material, true);
                wall.GetComponent<Collider>().sharedMaterial = tm.wallPhysics;
                wall.isStatic = true;
            }
        }


        int[] gateIndex = new int[CheckpointCount];
        for (int k = 0; k < CheckpointCount; k++) gateIndex[k] = k * n / CheckpointCount;
        int nearest = 1;
        for (int k = 2; k < CheckpointCount; k++)
            if (CircularDistance(gateIndex[k], apex, n) < CircularDistance(gateIndex[nearest], apex, n)) nearest = k;
        gateIndex[nearest] = apex;

        Checkpoint[] gates = new Checkpoint[CheckpointCount];
        for (int k = 0; k < CheckpointCount; k++)
            gates[k] = MakeGate(root.transform, k, c[gateIndex[k]], Quaternion.LookRotation(Tangent(c, gateIndex[k])), tm);

        Transform bumps = new GameObject("Bumps").transform;
        bumps.SetParent(root.transform, false);
        for (int i = 14, count = 0; i <= 38; i += 4, count++)
            Bump(bumps, c[i] + Right(c, i) * (count % 2 == 0 ? -2f : 2f), Tangent(c, i), 4f, 0.12f, tm.obstacle);
        Bump(bumps, c[46], Tangent(c, 46), 15f, 0.1f, tm.obstacle);
        Bump(bumps, c[50], Tangent(c, 50), 15f, 0.1f, tm.obstacle);

        Transform start = new GameObject("StartPoint").transform;
        start.SetParent(root.transform, false);
        start.SetPositionAndRotation(c[n - 3], Quaternion.LookRotation(Tangent(c, n - 3)));

        data.points = c;
        data.roadHalfWidth = HalfRoad;
        data.checkpoints = gates;
        data.startPoint = start;
        EditorUtility.SetDirty(data);
        return data;
    }

    static Vector3[] BuildCenterline()
    {
        int count = Control.Length;
        var dense = new List<Vector3>();
        for (int i = 0; i < count; i++)
        {
            Vector3 p0 = Control[(i - 1 + count) % count], p1 = Control[i];
            Vector3 p2 = Control[(i + 1) % count], p3 = Control[(i + 2) % count];
            for (int k = 0; k < SamplesPerSegment; k++)
                dense.Add(CatmullRom(p0, p1, p2, p3, k / (float)SamplesPerSegment));
        }

        int m = dense.Count;
        float[] cumulative = new float[m + 1];
        for (int i = 0; i < m; i++)
            cumulative[i + 1] = cumulative[i] + Vector3.Distance(dense[i], dense[(i + 1) % m]);

        float total = cumulative[m];
        int n = Mathf.RoundToInt(total / Spacing);
        float step = total / n;

        Vector3[] result = new Vector3[n];
        int j = 0;
        for (int i = 0; i < n; i++)
        {
            float s = i * step;
            while (cumulative[j + 1] < s) j++;
            float f = (s - cumulative[j]) / Mathf.Max(1e-5f, cumulative[j + 1] - cumulative[j]);
            result[i] = Vector3.Lerp(dense[j], dense[(j + 1) % m], f);
        }
        return result;
    }

    static Vector3 CatmullRom(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, float t)
    {
        float t2 = t * t, t3 = t2 * t;
        return 0.5f * (2f * p1 + (-p0 + p2) * t + (2f * p0 - 5f * p1 + 4f * p2 - p3) * t2 + (-p0 + 3f * p1 - 3f * p2 + p3) * t3);
    }

    static Vector3 Tangent(Vector3[] c, int i)
    {
        int n = c.Length;
        Vector3 t = c[(i + 1) % n] - c[(i - 1 + n) % n];
        t.y = 0f;
        return t.normalized;
    }

    static Vector3 Right(Vector3[] c, int i)
    {
        return Vector3.Cross(Vector3.up, Tangent(c, i));
    }

    static int CircularDistance(int a, int b, int n)
    {
        int d = Mathf.Abs(a - b);
        return Mathf.Min(d, n - d);
    }

    static bool TurnsRight(Vector3[] c, int i)
    {
        int n = c.Length;
        Vector3 before = Tangent(c, (i - 3 + n) % n);
        Vector3 after = Tangent(c, (i + 3) % n);
        return Vector3.Cross(before, after).y > 0f;
    }

    static int FindApex(Vector3[] c)
    {
        int n = c.Length, best = 0;
        float bestRadius = float.MaxValue;
        for (int i = 0; i < n; i++)
        {
            Vector3 a = c[(i - 3 + n) % n], b = c[i], d = c[(i + 3) % n];
            float ab = Vector3.Distance(a, b), bd = Vector3.Distance(b, d), da = Vector3.Distance(d, a);
            float area2 = Mathf.Abs((b.x - a.x) * (d.z - a.z) - (d.x - a.x) * (b.z - a.z));
            float radius = area2 < 1e-4f ? float.MaxValue : ab * bd * da / (2f * area2);
            if (radius < bestRadius) { bestRadius = radius; best = i; }
        }
        return best;
    }

    static Mesh BuildRoadMesh(Vector3[] c)
    {
        int n = c.Length;
        var vertices = new List<Vector3>();
        var normals = new List<Vector3>();
        var uvs = new List<Vector2>();
        var triangles = new List<int>();

        float distance = 0f;
        for (int i = 0; i <= n; i++)
        {
            int k = i % n;
            Vector3 right = Right(c, k);
            Vector3 p = c[k] + Vector3.up * 0.01f;
            vertices.Add(p - right * HalfRoad);
            vertices.Add(p + right * HalfRoad);
            normals.Add(Vector3.up);
            normals.Add(Vector3.up);
            uvs.Add(new Vector2(0f, distance / 8f));
            uvs.Add(new Vector2(1f, distance / 8f));
            if (i < n) distance += Vector3.Distance(c[k], c[(k + 1) % n]);
        }

        for (int i = 0; i < n; i++)
        {
            int a = i * 2;
            triangles.Add(a); triangles.Add(a + 2); triangles.Add(a + 1);
            triangles.Add(a + 1); triangles.Add(a + 2); triangles.Add(a + 3);
        }

        Mesh mesh = new Mesh { name = "RoadMesh" };
        mesh.SetVertices(vertices);
        mesh.SetNormals(normals);
        mesh.SetUVs(0, uvs);
        mesh.SetTriangles(triangles, 0);
        mesh.RecalculateBounds();
        return mesh;
    }

    static Checkpoint MakeGate(Transform parent, int index, Vector3 position, Quaternion rotation, TrackMaterials tm)
    {
        GameObject gate = new GameObject(index == 0 ? "StartFinish" : "Checkpoint_" + index);
        gate.transform.SetParent(parent, false);
        gate.transform.SetPositionAndRotation(position, rotation);

        BoxCollider trigger = gate.AddComponent<BoxCollider>();
        trigger.isTrigger = true;
        trigger.center = new Vector3(0f, 4f, 0f);
        trigger.size = new Vector3((HalfRoad + WallGap) * 2f, 8f, 4f);

        Checkpoint checkpoint = gate.AddComponent<Checkpoint>();
        checkpoint.index = index;

        float postX = HalfRoad + WallGap + WallThickness + 0.8f;
        Material banner = index == 0 ? tm.finishBanner : tm.checkpoint;
        LocalBox(gate.transform, "PostL", new Vector3(-postX, 3.6f, 0f), new Vector3(0.5f, 7.2f, 0.5f), tm.post);
        LocalBox(gate.transform, "PostR", new Vector3(postX, 3.6f, 0f), new Vector3(0.5f, 7.2f, 0.5f), tm.post);
        LocalBox(gate.transform, "Banner", new Vector3(0f, 7.2f, 0f), new Vector3(postX * 2f, 1.5f, 0.4f), banner);
        if (index == 0)
            LocalBox(gate.transform, "FinishStrip", new Vector3(0f, 0.03f, 0f), new Vector3(HalfRoad * 2f, 0.04f, 3f), tm.finishStrip);

        return checkpoint;
    }

    static GameObject LocalBox(Transform parent, string name, Vector3 localPosition, Vector3 size, Material material)
    {
        GameObject box = GameObject.CreatePrimitive(PrimitiveType.Cube);
        box.name = name;
        Object.DestroyImmediate(box.GetComponent<Collider>());
        box.transform.SetParent(parent, false);
        box.transform.localPosition = localPosition;
        box.transform.localScale = size;
        box.GetComponent<Renderer>().sharedMaterial = material;
        return box;
    }

    static GameObject Box(Transform parent, string name, Vector3 position, Vector3 size, Quaternion rotation,
                          Material material, bool collider)
    {
        GameObject box = GameObject.CreatePrimitive(PrimitiveType.Cube);
        box.name = name;
        if (!collider) Object.DestroyImmediate(box.GetComponent<Collider>());
        box.transform.SetParent(parent, false);
        box.transform.SetPositionAndRotation(position, rotation);
        box.transform.localScale = size;
        box.GetComponent<Renderer>().sharedMaterial = material;
        return box;
    }
    static void Bump(Transform parent, Vector3 position, Vector3 forward, float length, float height, Material material)
    {
        const float diameter = 0.8f;
        GameObject bump = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        bump.name = "Bump";
        Object.DestroyImmediate(bump.GetComponent<Collider>());
        bump.AddComponent<MeshCollider>().convex = true;
        bump.transform.SetParent(parent, false);
        bump.transform.SetPositionAndRotation(position + Vector3.up * (height - diameter * 0.5f),
                                              Quaternion.LookRotation(forward) * Quaternion.Euler(0f, 0f, 90f));
        bump.transform.localScale = new Vector3(diameter, length * 0.5f, diameter);
        bump.GetComponent<Renderer>().sharedMaterial = material;
    }


    static Color TreadPixel(float u, float v)
    {
        bool chevron = Mathf.Repeat(u + Mathf.Abs(v - 0.5f) * 0.9f, 0.5f) < 0.1f;
        bool channel = Mathf.Abs(v - 0.5f) < 0.035f || Mathf.Abs(Mathf.Abs(v - 0.5f) - 0.33f) < 0.025f;
        if (chevron || channel) return new Color(0.02f, 0.02f, 0.02f);
        float grain = Mathf.PerlinNoise(u * 60f, v * 60f) * 0.05f;
        return new Color(0.13f + grain, 0.13f + grain, 0.14f + grain);
    }

    static Color SidePixel(float u, float v)
    {
        float x = u * 2f - 1f, y = v * 2f - 1f;
        float r = Mathf.Sqrt(x * x + y * y);
        float angle = Mathf.Atan2(y, x) * Mathf.Rad2Deg;

        if (r > 0.68f)
        {
            bool stripe = r > 0.80f && r < 0.87f && Mathf.Abs(Mathf.DeltaAngle(angle, 90f)) % 180f < 50f;
            bool bottom = r > 0.80f && r < 0.87f && Mathf.Abs(Mathf.DeltaAngle(angle, -90f)) < 50f;
            return stripe || bottom ? new Color(1f, 0.8f, 0.05f) : new Color(0.09f, 0.09f, 0.1f);
        }
        if (r > 0.61f) return new Color(0.85f, 0.87f, 0.9f);
        if (r < 0.07f) return new Color(0.85f, 0.1f, 0.1f);
        if (r < 0.19f) return new Color(0.7f, 0.72f, 0.75f);

        float toSpoke = Mathf.Abs(Mathf.DeltaAngle(angle, Mathf.Round((angle - 90f) / 72f) * 72f + 90f));
        if (toSpoke * Mathf.Deg2Rad * r < 0.065f)
        {
            bool marked = Mathf.Abs(Mathf.DeltaAngle(angle, 90f)) < 36f && r > 0.48f;
            return marked ? new Color(0.1f, 0.6f, 1f) : new Color(0.75f, 0.77f, 0.8f);
        }
        return new Color(0.16f, 0.16f, 0.18f);
    }

    static Color AsphaltPixel(float u, float v)
    {
        if (u < 0.025f || u > 0.975f) return new Color(0.92f, 0.92f, 0.92f);
        if (Mathf.Abs(u - 0.5f) < 0.008f && v < 0.5f) return new Color(0.95f, 0.8f, 0.2f);
        float n = Mathf.PerlinNoise(u * 40f, v * 20f) * 0.06f + Mathf.PerlinNoise(u * 200f, v * 100f) * 0.03f;
        return new Color(0.16f + n, 0.16f + n, 0.17f + n);
    }

    static Color GrassPixel(float u, float v)
    {
        float n = Mathf.PerlinNoise(u * 30f, v * 30f) * 0.5f + Mathf.PerlinNoise(u * 120f, v * 120f) * 0.5f;
        return new Color(0.10f + n * 0.08f, 0.26f + n * 0.14f, 0.09f + n * 0.05f);
    }

    static Color CheckerPixel(float u, float v)
    {
        bool white = ((int)(u * 2f) + (int)(v * 2f)) % 2 == 0;
        return white ? Color.white : new Color(0.05f, 0.05f, 0.05f);
    }

    static Texture2D SaveTexture(string name, int width, int height, System.Func<float, float, Color> pixel)
    {
        Texture2D texture = new Texture2D(width, height, TextureFormat.RGBA32, false);
        for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
                texture.SetPixel(x, y, pixel((x + 0.5f) / width, (y + 0.5f) / height));

        string path = $"{Folder}/{name}.png";
        File.WriteAllBytes(path, texture.EncodeToPNG());
        Object.DestroyImmediate(texture);
        AssetDatabase.ImportAsset(path);

        TextureImporter importer = (TextureImporter)AssetImporter.GetAtPath(path);
        importer.wrapMode = TextureWrapMode.Repeat;
        importer.anisoLevel = 8;
        importer.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    static Material MakeMaterial(string name, Color color, Texture2D texture)
    {
        RenderPipelineAsset pipeline = GraphicsSettings.currentRenderPipeline;
        string shaderName = "Standard";
        if (pipeline != null)
            shaderName = pipeline.GetType().Name.Contains("HD") ? "HDRP/Lit" : "Universal Render Pipeline/Lit";

        Material material = new Material(Shader.Find(shaderName));
        material.color = color;
        material.mainTexture = texture;
        if (material.HasProperty("_Smoothness")) material.SetFloat("_Smoothness", 0.2f);
        if (material.HasProperty("_Glossiness")) material.SetFloat("_Glossiness", 0.2f);
        AssetDatabase.CreateAsset(material, $"{Folder}/{name}.mat");
        return material;
    }

    static Material MakeGhostMaterial()
    {
        Material material = new Material(Shader.Find("Sprites/Default"));
        material.color = new Color(0.45f, 0.85f, 1f, 0.45f);
        AssetDatabase.CreateAsset(material, Folder + "/Ghost.mat");
        return material;
    }

    static PhysicsMaterial MakeSlidingMaterial(string name)
    {
        PhysicsMaterial material = new PhysicsMaterial(name)
        {
            dynamicFriction = 0.05f,
            staticFriction = 0.05f,
            bounciness = 0f,
            frictionCombine = PhysicsMaterialCombine.Minimum,
            bounceCombine = PhysicsMaterialCombine.Minimum
        };
        AssetDatabase.CreateAsset(material, $"{Folder}/{name}.asset");
        return material;
    }


    static Camera SetupCameraAndLight(out FollowCamera follow)
    {
        Camera camera = Camera.main;
        if (camera == null)
        {
            GameObject go = new GameObject("Main Camera") { tag = "MainCamera" };
            camera = go.AddComponent<Camera>();
            go.AddComponent<AudioListener>();
        }
        camera.farClipPlane = 1500f;

        follow = camera.GetComponent<FollowCamera>();
        if (follow == null) follow = camera.gameObject.AddComponent<FollowCamera>();
        follow.target = null;
        follow.enabled = false;

        if (Object.FindAnyObjectByType<Light>() == null)
        {
            Light light = new GameObject("Directional Light").AddComponent<Light>();
            light.type = LightType.Directional;
            light.shadows = LightShadows.Soft;
            light.transform.rotation = Quaternion.Euler(50f, -30f, 0f);
        }
        return camera;
    }

    static void BuildRaceManager(GameObject[] prefabs, TrackData track, Material ghost, Camera camera, FollowCamera follow)
    {
        GameObject go = new GameObject("RaceManager");
        RaceManager manager = go.AddComponent<RaceManager>();
        manager.carPrefabs = prefabs;
        manager.ghostMaterial = ghost;
        manager.track = track;
        manager.totalLaps = 3;
        manager.maxDistanceFromTrack = 40f;
        manager.cam = camera;
        manager.followCamera = follow;
        EditorUtility.SetDirty(manager);
    }

    static void DestroyIfExists(string name)
    {
        GameObject existing = GameObject.Find(name);
        if (existing != null) Object.DestroyImmediate(existing);
    }
}
