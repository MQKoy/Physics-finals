using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

[RequireComponent(typeof(Rigidbody))]
public class RaycastCarController : MonoBehaviour
{
    public RaycastWheel[] wheels = new RaycastWheel[4];

    public float enginePower = 130000f;
    public float maxDriveForce = 7500f;
    [Range(0f, 1f)] public float reverseFactor = 0.4f;
    public float brakeForce = 14000f;


    public float dragCoefficient = 1.0f;

    public float nitrousForce = 5000f;
    public float nitrousCapacity = 100f;
    public float nitrousDrainPerSecond = 35f;
    public float nitrousRefillPerSecond = 12f;
    public float nitrousRefillDelay = 1.5f;

    public float maxSteerAngle = 32f;
    public float highSpeedSteerAngle = 8f;

    public float steerFadeSpeedKmh = 200f;
    public float steerSpeed = 120f;
    public float visualSteerSpeed = 360f;


    public Vector3 centerOfMass = new Vector3(0f, -0.15f, 0f);
    public float antiRollStrength = 9000f;
    public float downforce = 2.5f;

    public float maxDepenetrationVelocity = 3f;


    public bool inputLocked;
    public bool externalInput;
    [Range(-1f, 1f)] public float externalThrottle;
    [Range(-1f, 1f)] public float externalSteer;
    public bool externalNitrous;

    public bool showDebug;

    Rigidbody body;
    float throttle, steerInput, steerAngle, visualSteer;
    bool handbrake, nitrousHeld;
    float nitrousAmount, nitrousRefillTimer;
    bool nitrousExhausted;

    public bool NitrousActive { get; private set; }
    public float NitrousFraction => nitrousCapacity > 0f ? nitrousAmount / nitrousCapacity : 0f;
    public bool NitrousExhausted => nitrousExhausted;
    public float SpeedKmh => body != null ? body.linearVelocity.magnitude * 3.6f : 0f;
    public float ForwardSpeed => Vector3.Dot(body.linearVelocity, transform.forward);

    void Awake()
    {
        body = GetComponent<Rigidbody>();
        body.centerOfMass = centerOfMass;
        body.linearDamping = 0f;
        body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
        body.maxDepenetrationVelocity = maxDepenetrationVelocity;
        nitrousAmount = nitrousCapacity;
    }

    void Update()
    {
        bool flip = false;
        float t = 0f, s = 0f;
        bool hb = false, nitro = false;

        if (inputLocked)
        {
            // frozen: hold the brake, wheels centred
        }
        else if (externalInput)
        {
            t = externalThrottle;
            s = externalSteer;
            nitro = externalNitrous;
        }
        else
        {
#if ENABLE_INPUT_SYSTEM
            Keyboard k = Keyboard.current;
            if (k != null)
            {
                t = Axis(k.wKey.isPressed || k.upArrowKey.isPressed,
                         k.sKey.isPressed || k.downArrowKey.isPressed);
                s = Axis(k.dKey.isPressed || k.rightArrowKey.isPressed,
                         k.aKey.isPressed || k.leftArrowKey.isPressed);
                hb = k.spaceKey.isPressed;
                nitro = k.leftShiftKey.isPressed || k.rightShiftKey.isPressed;
                flip = k.rKey.wasPressedThisFrame;
            }
#else
            t = Input.GetAxisRaw("Vertical");
            s = Input.GetAxisRaw("Horizontal");
            hb = Input.GetKey(KeyCode.Space);
            nitro = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
            flip = Input.GetKeyDown(KeyCode.R);
#endif
        }

        throttle = t;
        steerInput = s;
        handbrake = hb;
        nitrousHeld = nitro;
        if (flip) FlipUpright();
        if (GameInput.DebugToggle()) showDebug = !showDebug;

        UpdateWheelSteeringVisuals();
    }

    void UpdateWheelSteeringVisuals()
    {
        float target = steerInput * maxSteerAngle;
        visualSteer = Mathf.MoveTowards(visualSteer, target, visualSteerSpeed * Time.deltaTime);

        foreach (RaycastWheel w in wheels)
            w.visualYawOffset = w.steers ? visualSteer - steerAngle : 0f;
    }

    static float Axis(bool positive, bool negative)
    {
        return (positive ? 1f : 0f) - (negative ? 1f : 0f);
    }

    void FixedUpdate()
    {
        float dt = Time.fixedDeltaTime;
        float speed = ForwardSpeed;

        float fadeSpeed = Mathf.Max(1f, steerFadeSpeedKmh / 3.6f);
        float limit = Mathf.Lerp(maxSteerAngle, highSpeedSteerAngle, Mathf.Clamp01(Mathf.Abs(speed) / fadeSpeed));
        steerAngle = Mathf.MoveTowards(steerAngle, steerInput * limit, steerSpeed * dt);

        foreach (RaycastWheel w in wheels)
        {
            if (w.steers) w.transform.localRotation = Quaternion.Euler(0f, steerAngle, 0f);
            w.SimulateSuspension(body);
        }

        ApplyAntiRoll(wheels[0], wheels[1]);
        ApplyAntiRoll(wheels[2], wheels[3]);

        float drive = 0f;
        float brake = 0f;
        bool drivingForward = false;

        if (Mathf.Abs(throttle) < 0.05f)
        {
            brake = inputLocked || Mathf.Abs(speed) < 1f ? brakeForce : 0f;
        }
        else if (throttle * speed < -0.5f)
        {
            brake = brakeForce;
        }
        else
        {
            float available = Mathf.Min(maxDriveForce, enginePower / Mathf.Max(Mathf.Abs(speed), 1f));
            drive = throttle * available * (throttle > 0f ? 1f : reverseFactor);
            drivingForward = throttle > 0f;
        }

        drive += UpdateNitrous(drivingForward && nitrousHeld, dt);

        int drivenCount = 0;
        foreach (RaycastWheel w in wheels)
            if (w.driven) drivenCount++;

        foreach (RaycastWheel w in wheels)
            w.SimulateTire(body, drive / Mathf.Max(1, drivenCount), brake * 0.25f, handbrake);

        Vector3 velocity = body.linearVelocity;
        body.AddForce(-dragCoefficient * velocity.magnitude * velocity);

        if (IsAnyWheelGrounded())
            body.AddForce(-transform.up * downforce * velocity.sqrMagnitude);
    }

    float UpdateNitrous(bool wantBoost, float dt)
    {
        bool canBoost = wantBoost && nitrousAmount > 0f && !nitrousExhausted;
        NitrousActive = canBoost;

        if (canBoost)
        {
            nitrousAmount = Mathf.Max(0f, nitrousAmount - nitrousDrainPerSecond * dt);
            nitrousRefillTimer = nitrousRefillDelay;
            if (nitrousAmount <= 0f) nitrousExhausted = true;
            return nitrousForce;
        }

        nitrousRefillTimer -= dt;
        if (nitrousRefillTimer <= 0f)
        {
            nitrousAmount = Mathf.Min(nitrousCapacity, nitrousAmount + nitrousRefillPerSecond * dt);
            if (nitrousExhausted && nitrousAmount >= nitrousCapacity * 0.25f) nitrousExhausted = false;
        }
        return 0f;
    }

    void ApplyAntiRoll(RaycastWheel left, RaycastWheel right)
    {
        float force = (left.Compression - right.Compression) * antiRollStrength;
        left.AddAntiRollForce(body, force);
        right.AddAntiRollForce(body, -force);
    }

    bool IsAnyWheelGrounded()
    {
        foreach (RaycastWheel w in wheels)
            if (w.IsGrounded) return true;
        return false;
    }

    public void FlipUpright()
    {
        TeleportTo(transform.position + Vector3.up * 1.5f, Quaternion.Euler(0f, transform.eulerAngles.y, 0f));
    }

    public void TeleportTo(Vector3 position, Quaternion rotation)
    {
        if (body == null) body = GetComponent<Rigidbody>();

        body.linearVelocity = Vector3.zero;
        body.angularVelocity = Vector3.zero;
        body.position = position;
        body.rotation = rotation;
        transform.SetPositionAndRotation(position, rotation);
        Physics.SyncTransforms();

        steerAngle = 0f;
        visualSteer = 0f;
        foreach (RaycastWheel w in wheels)
            if (w.steers) w.transform.localRotation = Quaternion.identity;
    }

    void OnGUI()
    {
        if (!showDebug || body == null) return;

        string[] names = { "FL", "FR", "RL", "RR" };
        float x = Screen.width * 0.5f - 300f;
        float y = Screen.height - 140f;
        GUI.Box(new Rect(x, y, 600f, 130f), "Per-wheel grip (F1 hides)");
        for (int i = 0; i < wheels.Length && i < names.Length; i++)
        {
            RaycastWheel w = wheels[i];
            string line = string.Format("{0}  load {1,5:0} N   grip {2,5:0} N   used {3,4:0}%   slip {4,5:0.0} deg{5}",
                                        names[i], w.Load, w.GripLimit, w.GripUsage * 100f, w.SlipAngle,
                                        w.GripUsage >= 1f ? "   SLIDING" : "");
            GUI.Label(new Rect(x + 12f, y + 24f + i * 24f, 580f, 22f), line);
        }
    }
}
