using UnityEngine;
using System.Collections.Generic;

public class WeldMaskController : MonoBehaviour
{
    // Analytics va Tutorial uchun eventlar
    public event System.Action OnWeldStarted;
    public event System.Action OnWeldStopped;

    [Header("References")]
    public Renderer weldMeshRenderer;
    public Transform weldingPin;
    public LayerMask metalLayer;

    [Header("Mask Settings")]
    public bool enableReveal = false;
    public float revealRadius = 0.03f;
    public int maxPoints = 128;

    [Header("Effects")]
    public ParticleSystem sparkParticles;
    public ParticleSystem smokeParticles;
    public AudioSource weldingAudio;
    public WeldingArcController weldingArcController;
    public WeldBeadPainter weldBeadPainter;
    public WeldSeamMeshPainter weldSeamMeshPainter;

    private Material weldMat;
    private List<Vector4> revealPoints = new List<Vector4>();
    private bool isWelding = false;
    private Vector3 lastPos;

    public bool IsWelding => isWelding;

    static readonly int PointsID = Shader.PropertyToID("_RevealPoints");
    static readonly int CountID  = Shader.PropertyToID("_RevealCount");
    static readonly int RadiusID = Shader.PropertyToID("_RevealRadius");

    void Start()
    {
        if (!enableReveal || weldMeshRenderer == null) return;
        weldMat = weldMeshRenderer.material;
        weldMat.SetFloat(RadiusID, revealRadius);
        UpdateShader();
    }

    void Update()
    {
        bool touching = Physics.CheckSphere(weldingPin.position, 0.012f, metalLayer);

        if (touching)
        {
            // Particle ni har frame da pin pozitsiyasiga ko'chirish
            MoveParticlesToPin();

            if (!isWelding) StartWelding();
            TryAddPoint();
        }
        else
        {
            if (isWelding) StopWelding();
        }
    }

    void MoveParticlesToPin()
    {
        if (sparkParticles != null)
        {
            sparkParticles.transform.position = weldingPin.position;
            //sparkParticles.transform.rotation = weldingPin.rotation;
        }
        if (smokeParticles != null)
        {
            smokeParticles.transform.position = weldingPin.position;
            //smokeParticles.transform.rotation = weldingPin.rotation;
        }
    }

    void StartWelding()
    {
        isWelding = true;
        lastPos = weldingPin.position;

        sparkParticles?.Play();
        smokeParticles?.Play();
        weldingArcController?.OnWeldingStart();
        weldBeadPainter?.StartWelding();
        weldSeamMeshPainter?.StartWelding();
        OnWeldStarted?.Invoke();

        if (weldingAudio != null && !weldingAudio.isPlaying)
            weldingAudio.Play();
    }

    void StopWelding()
    {
        isWelding = false;

        sparkParticles?.Stop();
        smokeParticles?.Stop();
        weldingArcController?.OnWeldingStop();
        weldBeadPainter?.StopWelding();
        weldSeamMeshPainter?.StopWelding();
        OnWeldStopped?.Invoke();
        weldingAudio?.Stop();
    }

    void TryAddPoint()
    {
        if (Vector3.Distance(weldingPin.position, lastPos) < 0.004f) return;
        if (revealPoints.Count >= maxPoints) return;

        // Particle ni pin pozitsiyasiga ko'chirish
        if (sparkParticles != null)
            sparkParticles.transform.position = weldingPin.position;
        if (smokeParticles != null)
            smokeParticles.transform.position = weldingPin.position;

        revealPoints.Add(new Vector4(
            weldingPin.position.x,
            weldingPin.position.y,
            weldingPin.position.z,
            0
        ));

        lastPos = weldingPin.position;
        UpdateShader();
    }

    void UpdateShader()
    {
        if (!enableReveal || weldMat == null) return;
        Vector4[] arr = revealPoints.ToArray();
        System.Array.Resize(ref arr, maxPoints);
        weldMat.SetVectorArray(PointsID, arr);
        weldMat.SetInt(CountID, revealPoints.Count);
    }

    public void ClearSeam()
    {
        revealPoints.Clear();
        UpdateShader();
    }
}