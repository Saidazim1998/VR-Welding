using Unity.Mathematics;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;


public class GrabHandPose : MonoBehaviour
{
    public HandData rightHandPose;
    
    private Vector3 startingHandPosition;
    private Vector3 finalHandPosition;
    private Quaternion startingHandRotation;
    private Quaternion finalHandRotation;
    
    
    private Quaternion[] startingFingerRotations;
    private Quaternion[] finalFingerRotations;
    
    public float offsetXRotation;
    public float offsetYRotation;
    public float offsetZRotation;
    // Start is called once before the first execution of Update after the MonoBehaviour is created
    void Start()
    {
        XRGrabInteractable grabInteractable = GetComponent<XRGrabInteractable>();
        grabInteractable.selectEntered.AddListener(SetupPose);
        grabInteractable.selectExited.AddListener(UnSetupPose);
        rightHandPose.gameObject.SetActive(false);
    }

    public void SetupPose(BaseInteractionEventArgs arg)
    {
        if (arg.interactorObject is XRBaseInputInteractor)
        {
            Transform parent = arg.interactorObject.transform.parent;
            HandData handData = parent.GetComponentInChildren<HandData>();
            handData.animator.enabled = false;
            
            SetHandDataValues(handData,rightHandPose);
            SetHandData(handData,finalHandPosition,finalHandRotation,finalFingerRotations);
        }
    }
    
    public void UnSetupPose(BaseInteractionEventArgs arg)
    {
        if (arg.interactorObject is XRBaseInputInteractor)
        {
            Transform parent = arg.interactorObject.transform.parent;
            HandData handData = parent.GetComponentInChildren<HandData>();
            handData.animator.enabled = true;
            
            SetHandData(handData,startingHandPosition,startingHandRotation,startingFingerRotations);
        }
    }
    
    public void SetHandDataValues(HandData h1, HandData h2)
    {
        startingHandPosition = h1.root.localPosition;
        finalHandPosition = h2.root.localPosition;
        
        startingHandRotation = h1.root.localRotation;
        finalHandRotation = h2.root.localRotation;
        
        startingFingerRotations = new Quaternion[h1.fingerBones.Length];
        finalFingerRotations = new Quaternion[h1.fingerBones.Length];

        for (int i = 0; i < h1.fingerBones.Length; i++)
        {
            startingFingerRotations[i] = h1.fingerBones[i].localRotation;
            finalFingerRotations[i] = h2.fingerBones[i].localRotation;
        }
    }

    public void SetHandData(HandData h, Vector3 newHandPosition, Quaternion newHandRotation,
        Quaternion[] newBoneRotations)
    {
        h.root.localPosition = newHandPosition;
        h.root.localRotation = newHandRotation;
        for (int i = 0; i < newBoneRotations.Length; i++)
        {
            h.fingerBones[i].localRotation = newBoneRotations[i];
        }
    }
}
