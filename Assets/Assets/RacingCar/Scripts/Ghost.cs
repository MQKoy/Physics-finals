using System;
using System.Collections.Generic;
using UnityEngine;

[Serializable]
public class GhostLap
{
    public int carIndex;
    public float lapTime;
    public float interval;
    public float[] samples;
}

public static class GhostStore
{
    const string Key = "RacingCar.Ghost.v1";

    public static GhostLap Load()
    {
        try
        {
            string json = PlayerPrefs.GetString(Key, "");
            if (string.IsNullOrEmpty(json)) return null;
            GhostLap lap = JsonUtility.FromJson<GhostLap>(json);
            return lap != null && lap.samples != null && lap.samples.Length >= 14 && lap.interval > 0f ? lap : null;
        }
        catch (Exception e)
        {
            Debug.LogWarning("Ghost could not be read: " + e.Message);
            return null;
        }
    }

    public static void Save(GhostLap lap)
    {
        PlayerPrefs.SetString(Key, JsonUtility.ToJson(lap));
        PlayerPrefs.Save();
    }

    public static void Clear()
    {
        PlayerPrefs.DeleteKey(Key);
        PlayerPrefs.Save();
    }
}

public class GhostRecorder
{
    public const float Interval = 0.05f;

    readonly List<float> samples = new List<float>();
    float elapsed;
    float nextSample;

    public bool Dirty;

    public void Begin()
    {
        samples.Clear();
        elapsed = 0f;
        nextSample = 0f;
        Dirty = false;
    }

    public void Tick(float deltaTime, Transform car)
    {
        elapsed += deltaTime;
        while (elapsed >= nextSample)
        {
            Vector3 p = car.position;
            Quaternion q = car.rotation;
            samples.Add(p.x); samples.Add(p.y); samples.Add(p.z);
            samples.Add(q.x); samples.Add(q.y); samples.Add(q.z); samples.Add(q.w);
            nextSample += Interval;
        }
    }

    public GhostLap Finish(int carIndex, float lapTime)
    {
        return new GhostLap
        {
            carIndex = carIndex,
            lapTime = lapTime,
            interval = Interval,
            samples = samples.ToArray()
        };
    }
}

public class GhostPlayer
{
    GhostLap lap;
    Transform ghost;
    float time;
    bool playing;

    public void Setup(GhostLap data, Transform ghostTransform)
    {
        lap = data;
        ghost = ghostTransform;
        playing = false;
    }

    public void Restart()
    {
        if (ghost == null || lap == null) return;
        time = 0f;
        playing = true;
        ghost.gameObject.SetActive(true);
        Apply();
    }

    public void Stop()
    {
        playing = false;
        lap = null;
        ghost = null;
    }

    public void Tick(float deltaTime)
    {
        if (!playing || ghost == null) return;
        time += deltaTime;
        Apply();
    }

    void Apply()
    {
        int count = lap.samples.Length / 7;
        float f = Mathf.Min(time / lap.interval, count - 1);
        int a = Mathf.Clamp((int)f, 0, count - 1);
        int b = Mathf.Min(a + 1, count - 1);
        float t = f - a;

        Vector3 pa = Position(a), pb = Position(b);
        ghost.SetPositionAndRotation(Vector3.Lerp(pa, pb, t), Quaternion.Slerp(Rotation(a), Rotation(b), t));
    }

    Vector3 Position(int i)
    {
        int o = i * 7;
        return new Vector3(lap.samples[o], lap.samples[o + 1], lap.samples[o + 2]);
    }

    Quaternion Rotation(int i)
    {
        int o = i * 7 + 3;
        return new Quaternion(lap.samples[o], lap.samples[o + 1], lap.samples[o + 2], lap.samples[o + 3]);
    }
}
