using UnityEngine;
using System.Collections.Generic;

/// <summary>
/// Svarka qilinishi mumkin bo'lgan har qanday metall modelga qo'shing.
/// Rigidbody majburiy. Ikkita WeldableObject bir-biriga svarka qilinganda
/// FixedJoint orqali yaxlit jism kabi harakat qiladi.
/// </summary>
public class WeldableObject : MonoBehaviour
{
    public event System.Action<WeldableObject, WeldableObject> OnWeldJoined;

    [Header("Info (readonly)")]
    [SerializeField] private bool _isWelded;

    // Physics contactlar: qaysi WeldableObject bilan tegishimiz va nuqtalar
    private readonly Dictionary<WeldableObject, ContactPoint[]> _contactMap =
        new Dictionary<WeldableObject, ContactPoint[]>();

    private readonly List<WeldableObject> _weldedTo = new List<WeldableObject>();

    public Rigidbody _rb;
    public bool      IsWelded => _isWelded;


    // ── Collision callbacks ───────────────────────────────────────────

    void OnCollisionStay(Collision col)
    {
        var other = col.gameObject.GetComponent<WeldableObject>();
        if (other == null) return;

        var pts = new ContactPoint[col.contactCount];
        col.GetContacts(pts);
        _contactMap[other] = pts;
    }

    void OnCollisionExit(Collision col)
    {
        var other = col.gameObject.GetComponent<WeldableObject>();
        if (other != null) _contactMap.Remove(other);
    }

    // ── Public API ────────────────────────────────────────────────────

    public bool IsWeldedTo(WeldableObject other) => _weldedTo.Contains(other);

    /// <summary>OnCollisionStay dan to'plangan contact pointlar (burchak topish uchun).</summary>
    public ContactPoint[] GetContactsWith(WeldableObject other)
    {
        _contactMap.TryGetValue(other, out var pts);
        return pts;
    }

    /// <summary>Hozir fizik aloqada bo'lgan barcha WeldableObject lar.</summary>
    public WeldableObject[] GetTouchingObjects()
    {
        var arr = new WeldableObject[_contactMap.Count];
        _contactMap.Keys.CopyTo(arr, 0);
        return arr;
    }

    /// <summary>
    /// Svarkani yakunlaydi. Faqat MetalWeldingSystem chaqiradi.
    /// FixedJoint yaratiladi — ikkala obyekt keyinchalik yaxlit harakat qiladi.
    /// </summary>
    public void WeldTo(WeldableObject other)
    {
        if (_weldedTo.Contains(other)) return;

        _weldedTo.Add(other);
        other._weldedTo.Add(this);
        _isWelded = other._isWelded = true;

        var joint = gameObject.AddComponent<FixedJoint>();
        joint.connectedBody = other._rb;
        joint.breakForce    = Mathf.Infinity;
        joint.breakTorque   = Mathf.Infinity;

        OnWeldJoined?.Invoke(this, other);
        other.OnWeldJoined?.Invoke(other, this);
    }
}
