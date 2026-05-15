using UnityEngine;

public class ArcGlowBillboard : MonoBehaviour
{
    private Camera _cam;

    private void Awake()
    {
        _cam = Camera.main;
    }

    private void LateUpdate()
    {
        if (_cam == null) _cam = Camera.main;
        if (_cam != null)
            transform.LookAt(_cam.transform);
    }
}
