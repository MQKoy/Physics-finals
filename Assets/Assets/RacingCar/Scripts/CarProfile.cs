using UnityEngine;

[RequireComponent(typeof(RaycastCarController))]
public class CarProfile : MonoBehaviour
{
    public string displayName = "Car";
    [TextArea] public string description = "";
    public Color accent = Color.red;

    RaycastCarController Controller => GetComponent<RaycastCarController>();
    public float TopSpeedKmh
    {
        get
        {
            RaycastCarController c = Controller;
            float mass = GetComponent<Rigidbody>().mass;
            float rolling = c.wheels[0].rollingResistance;
            float dragK = c.dragCoefficient + rolling * c.downforce;
            float rollingForce = rolling * mass * Physics.gravity.magnitude;

            float low = 1f, high = 250f;                       // m/s
            for (int i = 0; i < 40; i++)
            {
                float v = 0.5f * (low + high);
                float drive = Mathf.Min(c.maxDriveForce, c.enginePower / v);
                if (drive - dragK * v * v - rollingForce > 0f) low = v; else high = v;
            }
            return low * 3.6f;
        }
    }

    public float SpeedRating => Mathf.Clamp01(TopSpeedKmh / 260f);

    public float AccelerationRating
    {
        get { return Mathf.Clamp01(Controller.maxDriveForce / GetComponent<Rigidbody>().mass / 9f); }
    }

    public float GripRating
    {
        get
        {
            RaycastWheel front = Controller.wheels[0];
            RaycastWheel rear = Controller.wheels[2];
            return Mathf.Clamp01((front.friction + rear.friction) * 0.5f / 1.8f);
        }
    }

    public float SuspensionRating
    {
        get
        {
            RaycastWheel w = Controller.wheels[0];
            return Mathf.Clamp01((w.maxLength - w.minLength) / 0.5f);
        }
    }

    public float GroundOffset
    {
        get
        {
            RaycastWheel w = Controller.wheels[0];
            return w.maxLength + w.radius - w.transform.localPosition.y + 0.02f;
        }
    }
}
