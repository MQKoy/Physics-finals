using System;
using UnityEngine;

[RequireComponent(typeof(BoxCollider))]
public class Checkpoint : MonoBehaviour
{
    public int index;
    public Action<Checkpoint, RaycastCarController> onCrossed;

    void Reset()
    {
        GetComponent<BoxCollider>().isTrigger = true;
    }

    void OnTriggerEnter(Collider other)
    {
        RaycastCarController car = other.GetComponentInParent<RaycastCarController>();
        if (car != null && onCrossed != null) onCrossed(this, car);
    }
}
