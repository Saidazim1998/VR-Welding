using UnityEngine;
using UnityEngine.InputSystem;

#if UNITY_EDITOR
using UnityEditor;

[InitializeOnLoad]
static class STM32DeviceEditorRegistration
{
    static STM32DeviceEditorRegistration()
    {
        InputSystem.RegisterLayout<STM32Device>();
    }
}
#endif

public class STM32DeviceRegistration : MonoBehaviour
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Register()
    {
        InputSystem.RegisterLayout<STM32Device>();
    }
}