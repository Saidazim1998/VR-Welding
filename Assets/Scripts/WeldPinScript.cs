using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

public class WeldPinScript : MonoBehaviour
{
    public GameObject attachPos;

    public void OnEnteredStick()
    {
        attachPos.SetActive(true);
    }

    public void OnExitStick()
    {
        attachPos.SetActive(false);
    }

    public void OnReleaseWeldPinInteractable(Transform weldStickTransform)
    {
        Vector3 worldPos = attachPos.transform.position;
        Quaternion worldRot = attachPos.transform.rotation;

        weldStickTransform.GetComponent<Rigidbody>().isKinematic = true;
        weldStickTransform.parent = transform;
        weldStickTransform.position = worldPos;
        weldStickTransform.rotation = worldRot;

        // Parent manfiy scale meros qoldirsa mesh teskari ko'rinadi — tuzatamiz
        Vector3 ls = weldStickTransform.localScale;
        weldStickTransform.localScale = new Vector3(
            Mathf.Abs(ls.x), Mathf.Abs(ls.y), Mathf.Abs(ls.z));

        attachPos.SetActive(false);
    }
}
