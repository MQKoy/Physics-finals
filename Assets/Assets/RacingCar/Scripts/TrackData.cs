using UnityEngine;

public class TrackData : MonoBehaviour
{
    public Vector3[] points;
    public float roadHalfWidth = 8f;
    public Checkpoint[] checkpoints;
    public Transform startPoint;

    public int Count => points.Length;

    public Vector3 Tangent(int index)
    {
        int n = points.Length;
        Vector3 t = points[(index + 1) % n] - points[(index - 1 + n) % n];
        t.y = 0f;
        return t.normalized;
    }

    public float DistanceFromCenterline(Vector3 position)
    {
        int n = points.Length;
        float best = float.MaxValue;
        for (int i = 0; i < n; i++)
        {
            float d = SegmentDistanceSqr(position, points[i], points[(i + 1) % n]);
            if (d < best) best = d;
        }
        return Mathf.Sqrt(best);
    }

    public int ClosestIndex(Vector3 position, int hint, int window)
    {
        int n = points.Length;
        int best = hint;
        float bestDistance = float.MaxValue;
        for (int o = -window; o <= window; o++)
        {
            int i = ((hint + o) % n + n) % n;
            float dx = points[i].x - position.x;
            float dz = points[i].z - position.z;
            float d = dx * dx + dz * dz;
            if (d < bestDistance) { bestDistance = d; best = i; }
        }
        return best;
    }

    static float SegmentDistanceSqr(Vector3 p, Vector3 a, Vector3 b)
    {
        float abx = b.x - a.x, abz = b.z - a.z;
        float apx = p.x - a.x, apz = p.z - a.z;
        float lengthSqr = abx * abx + abz * abz;
        float t = lengthSqr > 1e-6f ? Mathf.Clamp01((apx * abx + apz * abz) / lengthSqr) : 0f;
        float dx = apx - abx * t, dz = apz - abz * t;
        return dx * dx + dz * dz;
    }
}
