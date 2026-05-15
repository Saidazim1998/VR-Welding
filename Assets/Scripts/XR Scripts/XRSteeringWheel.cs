using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

public class XRSteeringWheel : XRGrabInteractable
{
    [Header("Steering")]
    public Transform wheelVisual;
    public float maxDegree = 450f;

    public float CurrentDegree { get; private set; }
    public float NormalizedValue => CurrentDegree / maxDegree; // -1 dan +1 gacha

    private Transform interactorTransform;
    private float startInteractorAngle;
    private float startWheelDegree;

    protected override void OnSelectEntered(SelectEnterEventArgs args)
    {
        base.OnSelectEntered(args);

        interactorTransform = args.interactorObject.transform;

        startInteractorAngle = GetInteractorAngle();
        startWheelDegree = CurrentDegree;
    }

    protected override void OnSelectExited(SelectExitEventArgs args)
    {
        base.OnSelectExited(args);
        interactorTransform = null;
    }

    public override void ProcessInteractable(XRInteractionUpdateOrder.UpdatePhase updatePhase)
    {
        base.ProcessInteractable(updatePhase);

        if (isSelected && interactorTransform != null)
        {
            float currentInteractorAngle = GetInteractorAngle();
            float delta = Mathf.DeltaAngle(startInteractorAngle, currentInteractorAngle);

            CurrentDegree = Mathf.Clamp(startWheelDegree + delta, -maxDegree, maxDegree);

            wheelVisual.localRotation = Quaternion.Euler(0f, 0f, -CurrentDegree);
        }
    }

    private float GetInteractorAngle()
    {
        Vector3 localHandPos = transform.InverseTransformPoint(interactorTransform.position);

        return Mathf.Atan2(localHandPos.y, localHandPos.x) * Mathf.Rad2Deg;
    }
}