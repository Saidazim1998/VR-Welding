using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

public class WeldStickScript : MonoBehaviour
{
    private bool _isEnteredStick = false;
    private bool _isSnapped = false;
    private WeldPinScript weldPin;
    // Start is called once before the first execution of Update after the MonoBehaviour is created
    void Start()
    {
        XRGrabInteractable grabInteractable = GetComponent<XRGrabInteractable>();
        grabInteractable.selectExited.AddListener(OnReleaseStick);
        grabInteractable.selectEntered.AddListener(OnGrabStick);
    }

    public void OnGrabStick(SelectEnterEventArgs arg)
    {
        if (_isSnapped)
        {
            _isSnapped = false;
            transform.parent = null;
            GetComponent<Rigidbody>().isKinematic = false;
        }
    }

    // Update is called once per frame
    void Update()
    {

    }

    public void OnTriggerEnter(Collider other)
    {
        if (_isSnapped) return;

        if (other.tag == "WeldPin")
        {
            weldPin = other.GetComponent<WeldPinScript>();
            if (weldPin != null && !_isEnteredStick)
            {
                weldPin.OnEnteredStick();
                _isEnteredStick = true;
            }
            else
            {
                Debug.Log("Weld Pin is null");
            }
        }
    }

    public void OnTriggerExit(Collider other)
    {
        if (other.tag == "WeldPin")
        {
            if (weldPin != null)
            {
                weldPin.OnExitStick();
                _isEnteredStick = false;
            }
            else
            {
                Debug.Log("Weld Pin is null");
            }
        }

    }
    public void OnReleaseStick(SelectExitEventArgs arg)
    {
        _isEnteredStick = false;
        if (weldPin != null)
        {
            _isSnapped = true;
            weldPin.OnReleaseWeldPinInteractable(gameObject.transform);
            weldPin = null;
        }
        else
        {
            SetDefault();
        }
    }

    public void SetDefault()
    {
        transform.parent = null;
        GetComponent<Rigidbody>().isKinematic = false;
    }
}
