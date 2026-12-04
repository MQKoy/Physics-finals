using System.Collections;
using UnityEngine;

public class RaceManager : MonoBehaviour
{
    public enum State { Menu, Countdown, Racing, Finished, Showcase }

    public GameObject[] carPrefabs;
    public Material ghostMaterial;

    public TrackData track;
    public int totalLaps = 3;
    public float maxDistanceFromTrack = 40f;
    public float fallLimit = -5f;

    public Camera cam;
    public FollowCamera followCamera;
    public Vector3 menuCameraOffset = new Vector3(0f, 1.8f, -7f);

    public State CurrentState { get; private set; }
    public int SelectedIndex => selected;

    static readonly Color WarnColor = new Color(1f, 0.4f, 0.35f);
    static readonly Color CheckpointColor = new Color(0.4f, 0.9f, 1f);
    static readonly Color GoodColor = new Color(0.5f, 1f, 0.5f);

    RaceUI ui;
    GameObject carObject;
    RaycastCarController car;
    CarProfile profile;
    float topSpeedKmh = 200f;
    int selected;
    Coroutine routine;


    int lap;
    int nextCheckpoint;
    Checkpoint lastCheckpoint;
    float raceStartTime, lapStartTime, bestLap;
    bool timerRunning;

    readonly GhostRecorder recorder = new GhostRecorder();
    readonly GhostPlayer ghostPlayer = new GhostPlayer();
    GhostLap ghostData;
    GameObject ghostObject;

    bool showcaseDone;
    float lastFlipTime;
    int autopilotIndex;

    void Start()
    {
        if (carPrefabs == null || carPrefabs.Length == 0 || track == null || track.startPoint == null)
        {
            Debug.LogError("RaceManager needs car prefabs and a track. Run Tools > Build Racing Car.");
            enabled = false;
            return;
        }

        if (cam == null) cam = Camera.main;
        if (followCamera == null && cam != null) followCamera = cam.GetComponent<FollowCamera>();

        ui = gameObject.AddComponent<RaceUI>();
        ui.Build(this, carPrefabs);

        foreach (Checkpoint checkpoint in track.checkpoints)
            checkpoint.onCrossed = OnCheckpoint;

        ShowMenu();
    }

    void Update()
    {
        switch (CurrentState)
        {
            case State.Menu:
                MenuUpdate();
                break;

            case State.Countdown:
            case State.Racing:
                if (GameInput.Back()) { ShowMenu(); return; }
                HudUpdate();
                if (CurrentState == State.Racing)
                {
                    recorder.Tick(Time.deltaTime, car.transform);
                    ghostPlayer.Tick(Time.deltaTime);
                    if (IsOutOfBounds()) Respawn();
                }
                break;

            case State.Finished:
                if (GameInput.Confirm()) StartRace(selected);
                else if (GameInput.Back()) ShowMenu();
                break;

            case State.Showcase:
                ShowcaseUpdate();
                break;
        }
    }

    void MenuUpdate()
    {
        PlaceMenuCamera();

        int count = carPrefabs.Length;
        if (GameInput.Left()) PreviewCar((selected + count - 1) % count);
        if (GameInput.Right()) PreviewCar((selected + 1) % count);
        for (int n = 1; n <= count && n <= 3; n++)
            if (GameInput.Number(n)) PreviewCar(n - 1);

        if (GameInput.Confirm()) StartRace(selected);
        if (GameInput.Showcase()) StartShowcase();
    }

    public void OpenMenu() { ShowMenu(); }

    void ShowMenu()
    {
        StopRoutine();
        CurrentState = State.Menu;
        timerRunning = false;
        ClearGhost();

        if (followCamera != null) followCamera.enabled = false;
        SpawnCar(selected, true);
        ui.ShowMenu(selected, Leaderboard.Load());

        PlaceMenuCamera();
    }

    void PlaceMenuCamera()
    {
        if (cam == null) return;
        Transform start = track.startPoint;
        Vector3 offset = Quaternion.AngleAxis(Time.time * 25f, Vector3.up) * (start.rotation * menuCameraOffset);
        cam.transform.position = start.position + offset;
        cam.transform.LookAt(start.position + Vector3.down * 0.6f);
    }

    public void PreviewCar(int index)
    {
        if (CurrentState != State.Menu) return;
        selected = index;
        SpawnCar(selected, true);
        ui.SetSelected(selected);
    }

    public void StartRace(int index)
    {
        StopRoutine();
        selected = index;
        SpawnCar(index, false);
        AttachCamera();
        ResetProgress();

        ghostData = GhostStore.Load();
        SpawnGhost();

        ui.ShowHud(profile.displayName, totalLaps);
        routine = StartCoroutine(CountdownRoutine());
    }

    void ResetProgress()
    {
        lap = 1;
        nextCheckpoint = 1;
        lastCheckpoint = null;
        bestLap = -1f;
        timerRunning = false;
    }

    IEnumerator CountdownRoutine()
    {
        CurrentState = State.Countdown;
        timerRunning = false;
        car.inputLocked = true;

        for (int i = 3; i > 0; i--)
        {
            ui.SetBanner(i.ToString());
            yield return new WaitForSeconds(1f);
        }

        ui.SetBanner("GO!");
        CurrentState = State.Racing;
        car.inputLocked = false;
        raceStartTime = lapStartTime = Time.time;
        timerRunning = true;
        recorder.Begin();
        ghostPlayer.Restart();

        yield return new WaitForSeconds(0.8f);
        ui.SetBanner("");
        routine = null;
    }

    void OnCheckpoint(Checkpoint checkpoint, RaycastCarController who)
    {
        if (who == null || who != car) return;
        bool running = CurrentState == State.Racing || (CurrentState == State.Showcase && timerRunning);
        if (!running) return;
        if (checkpoint.index != nextCheckpoint) return;

        int count = track.checkpoints.Length;
        nextCheckpoint = (checkpoint.index + 1) % count;
        lastCheckpoint = checkpoint;

        if (checkpoint.index == 0) LapCompleted();
        else ui.Toast("Checkpoint " + checkpoint.index + " / " + (count - 1), 1.2f, CheckpointColor);
    }

    void LapCompleted()
    {
        float now = Time.time;
        float lapTime = now - lapStartTime;
        if (bestLap < 0f || lapTime < bestLap) bestLap = lapTime;
        ui.SetBestLap(bestLap);

        if (CurrentState == State.Showcase)
        {
            timerRunning = false;
            showcaseDone = true;
            ui.SetBanner("LAP " + Leaderboard.FormatTime(lapTime));
            return;
        }

        if (!recorder.Dirty && (ghostData == null || lapTime < ghostData.lapTime))
        {
            ghostData = recorder.Finish(selected, lapTime);
            GhostStore.Save(ghostData);
            SpawnGhost();
        }

        if (lap >= totalLaps)
        {
            FinishRace(now);
            return;
        }

        ui.Toast("Lap " + lap + ": " + Leaderboard.FormatTime(lapTime), 2.5f, GoodColor);
        lap++;
        lapStartTime = now;
        ui.SetLap(lap, totalLaps);
        recorder.Begin();
        ghostPlayer.Restart();
    }

    void FinishRace(float now)
    {
        float total = now - raceStartTime;
        timerRunning = false;
        CurrentState = State.Finished;
        car.inputLocked = true;

        ui.SetTimer(total);
        int rank = Leaderboard.Add(total, bestLap, profile.displayName);
        ui.ShowResults(total, bestLap, profile.displayName, rank, Leaderboard.Load());
    }

    bool IsOutOfBounds()
    {
        Vector3 position = car.transform.position;
        return position.y < fallLimit || track.DistanceFromCenterline(position) > maxDistanceFromTrack;
    }
    void Respawn()
    {
        Vector3 position;
        Quaternion rotation;
        if (lastCheckpoint != null)
        {
            position = lastCheckpoint.transform.position;
            rotation = lastCheckpoint.transform.rotation;
        }
        else
        {
            position = track.startPoint.position;
            rotation = track.startPoint.rotation;
        }

        car.TeleportTo(position + Vector3.up * profile.GroundOffset, rotation);
        recorder.Dirty = true;
        ui.Toast("Out of bounds - back to the last checkpoint", 2.5f, WarnColor);
        if (followCamera != null) followCamera.Snap();
    }

    void HudUpdate()
    {
        if (car == null) return;
        ui.SetSpeed(car.SpeedKmh, topSpeedKmh * 1.25f);
        ui.SetNitro(car.NitrousFraction, car.NitrousActive, car.NitrousExhausted);
        if (timerRunning)
        {
            ui.SetTimer(Time.time - raceStartTime);
            ui.SetLapTime(Time.time - lapStartTime);
        }
    }

    void SpawnGhost()
    {
        ClearGhost();
        if (ghostData == null || ghostData.samples == null || ghostData.samples.Length < 14) return;

        int index = Mathf.Clamp(ghostData.carIndex, 0, carPrefabs.Length - 1);
        ghostObject = Instantiate(carPrefabs[index], track.startPoint.position, track.startPoint.rotation);
        ghostObject.name = "Ghost";
        MakeVisualOnly(ghostObject);

        if (ghostMaterial != null)
        {
            foreach (Renderer r in ghostObject.GetComponentsInChildren<Renderer>())
            {
                Material[] materials = new Material[r.sharedMaterials.Length];
                for (int i = 0; i < materials.Length; i++) materials[i] = ghostMaterial;
                r.sharedMaterials = materials;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
        }

        ghostObject.SetActive(false);
        ghostPlayer.Setup(ghostData, ghostObject.transform);
    }

    void ClearGhost()
    {
        ghostPlayer.Stop();
        if (ghostObject != null) Destroy(ghostObject);
        ghostObject = null;
    }


    public void StartShowcase()
    {
        StopRoutine();
        ClearGhost();
        routine = StartCoroutine(ShowcaseRoutine());
    }

    IEnumerator ShowcaseRoutine()
    {
        CurrentState = State.Showcase;

        for (int i = 0; i < carPrefabs.Length; i++)
        {
            SpawnCar(i, false);
            AttachCamera();
            ResetProgress();
            car.externalInput = true;
            car.inputLocked = true;
            showcaseDone = false;
            autopilotIndex = track.Count - 3;

            ui.ShowHud(profile.displayName, 1);
            ui.SetBanner(profile.displayName.ToUpper());
            yield return new WaitForSeconds(2.5f);

            ui.SetBanner("");
            car.inputLocked = false;
            raceStartTime = lapStartTime = Time.time;
            timerRunning = true;

            float limit = Time.time + 240f;
            while (!showcaseDone && Time.time < limit) yield return null;

            car.inputLocked = true;
            yield return new WaitForSeconds(2.5f);
        }

        routine = null;
        ShowMenu();
    }

    void ShowcaseUpdate()
    {
        if (GameInput.Back()) { ShowMenu(); return; }
        if (car == null) return;

        HudUpdate();

        if (car.inputLocked)
        {
            car.externalThrottle = 0f;
            car.externalSteer = 0f;
            return;
        }

        Autopilot();
        if (IsOutOfBounds()) Respawn();

        if (Vector3.Dot(car.transform.up, Vector3.up) < 0.3f && Time.time - lastFlipTime > 1f)
        {
            car.FlipUpright();
            lastFlipTime = Time.time;
        }
    }

    void Autopilot()
    {
        int n = track.Count;
        autopilotIndex = track.ClosestIndex(car.transform.position, autopilotIndex, 12);
        float speed = car.ForwardSpeed;

        int look = Mathf.Clamp(Mathf.RoundToInt((6f + Mathf.Abs(speed) * 0.5f) / 4f), 2, 14);   // points are ~4 m apart
        Vector3 target = track.points[(autopilotIndex + look) % n];
        Vector3 local = car.transform.InverseTransformPoint(target);
        float angle = Mathf.Atan2(local.x, local.z) * Mathf.Rad2Deg;

        float bend = Vector3.Angle(track.Tangent(autopilotIndex), track.Tangent((autopilotIndex + 15) % n));
        float desiredSpeed = Mathf.Lerp(60f, 15f, Mathf.Clamp01(bend / 50f));

        car.externalSteer = Mathf.Clamp(angle / 25f, -1f, 1f);
        car.externalThrottle = Mathf.Clamp((desiredSpeed - speed) / 6f, -1f, 1f);
    }

    void SpawnCar(int index, bool preview)
    {
        DestroyCar();

        GameObject prefab = carPrefabs[index];
        CarProfile prefabProfile = prefab.GetComponent<CarProfile>();
        Vector3 position = track.startPoint.position + Vector3.up * prefabProfile.GroundOffset;

        carObject = Instantiate(prefab, position, track.startPoint.rotation);
        carObject.name = prefabProfile.displayName;
        car = carObject.GetComponent<RaycastCarController>();
        profile = carObject.GetComponent<CarProfile>();
        topSpeedKmh = profile.TopSpeedKmh;

        if (preview) MakeVisualOnly(carObject);
    }

    static void MakeVisualOnly(GameObject carObject)
    {
        carObject.GetComponent<RaycastCarController>().enabled = false;
        Rigidbody body = carObject.GetComponent<Rigidbody>();
        body.interpolation = RigidbodyInterpolation.None;
        body.isKinematic = true;
        foreach (Collider c in carObject.GetComponentsInChildren<Collider>())
            c.enabled = false;
    }

    void DestroyCar()
    {
        if (carObject != null) Destroy(carObject);
        carObject = null;
        car = null;
        profile = null;
    }

    void AttachCamera()
    {
        if (followCamera == null) return;
        followCamera.target = carObject.transform;
        followCamera.enabled = true;
        followCamera.Snap();
    }

    void StopRoutine()
    {
        if (routine != null) StopCoroutine(routine);
        routine = null;
    }
}
