using UnityEngine;

public class FollowCamera : MonoBehaviour
{
    public Transform target;
    public float distance = 7f;
    public float height = 2.8f;
    public float smoothTime = 0.15f;
    public float lookHeight = 0.8f;

    Vector3 velocity;
    Vector3 heading = Vector3.forward;

    public void Snap()
    {
        if (target == null) return;
        Vector3 flat = Vector3.ProjectOnPlane(target.forward, Vector3.up);
        heading = flat.sqrMagnitude > 0.01f ? flat.normalized : Vector3.forward;
        velocity = Vector3.zero;
        transform.position = target.position - heading * distance + Vector3.up * height;
        transform.LookAt(target.position + Vector3.up * lookHeight);
    }

    void LateUpdate()
    {
        if (target == null) return;

        Vector3 flat = Vector3.ProjectOnPlane(target.forward, Vector3.up);
        if (flat.sqrMagnitude > 0.1f)
            heading = Vector3.Slerp(heading, flat.normalized, 5f * Time.deltaTime);

        Vector3 wanted = target.position - heading * distance + Vector3.up * height;
        Rigidbody body = target.GetComponent<Rigidbody>();
        if (body != null) wanted += body.linearVelocity * smoothTime;

        transform.position = Vector3.SmoothDamp(transform.position, wanted, ref velocity, smoothTime);
        transform.LookAt(target.position + Vector3.up * lookHeight);
    }
}
