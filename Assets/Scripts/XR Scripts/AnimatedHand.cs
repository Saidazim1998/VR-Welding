using UnityEngine;
using UnityEngine.InputSystem;
[RequireComponent(typeof(Animator))]
public class AnimatedHand : MonoBehaviour
{
    
    public InputActionProperty triggerValue;

    public InputActionProperty gribValue;
    
    private Animator animator;
    // Start is called once before the first execution of Update after the MonoBehaviour is created
    void Start()
    {
        animator = GetComponent<Animator>();
    }

    // Update is called once per frame
    void Update()
    {
        float trigger =  triggerValue.action.ReadValue<float>();
        float grib =  gribValue.action.ReadValue<float>();
        
        animator.SetFloat("Trigger", trigger);
        animator.SetFloat("Grib", grib);
    }
}
