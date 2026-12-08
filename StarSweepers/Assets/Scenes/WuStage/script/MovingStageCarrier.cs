using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Put on a trigger zone that is a CHILD of a platform group.
/// Anything with a Rigidbody / CharacterController / Player tag that enters the zone
/// becomes a rider and is carried along with the group's movement delta.
/// </summary>
public class MovingStageCarrier : MonoBehaviour
{
    [Tooltip("Off = riders stay in place while the platform slides out from under them.")]
    public bool carry = true;

    readonly HashSet<Transform> riders = new HashSet<Transform>();
    Vector3 lastPos;

    void OnEnable() { lastPos = transform.position; }

    void FixedUpdate()
    {
        Vector3 delta = transform.position - lastPos;
        lastPos = transform.position;
        if (!carry || delta.sqrMagnitude < 1e-12f || riders.Count == 0) return;
        foreach (Transform r in new List<Transform>(riders))
        {
            if (r == null) { riders.Remove(r); continue; }
            r.position += delta;
        }
    }

    bool IsRider(Collider c)
    {
        if (c == null) return false;
        Transform t = c.transform;
        if (t == transform) return false;
        if (transform.parent != null && t.IsChildOf(transform.parent)) return false; // our own plates
        string n = t.name;
        if (n.StartsWith("Plate_") || n == "CarrierZone") return false;
        if (c.attachedRigidbody != null) return true;
        if (c.GetComponent<CharacterController>() != null) return true;
        try { return c.CompareTag("Player"); } catch { return false; }
    }

    void OnTriggerEnter(Collider c) { if (IsRider(c)) riders.Add(c.transform); }
    void OnTriggerExit(Collider c) { riders.Remove(c.transform); }
    void OnDestroy() { riders.Clear(); }

    void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(1f, 0.9f, 0.2f, 0.5f);
        BoxCollider bc = GetComponent<BoxCollider>();
        if (bc != null) Gizmos.DrawWireCube(transform.position + bc.center, bc.size);
    }
}
