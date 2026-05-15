using System;

/// <summary>
/// TutorialManager va PipeRepairTutorialManager uchun umumiy interface.
/// TutorialUIController shu interfeys orqali ishlaydi.
/// </summary>
public interface ITutorialProvider
{
    /// <param name="step">Joriy step indeksi</param>
    /// <param name="instruction">Ko'rsatma matni</param>
    event Action<int, string> OnStepStarted;

    /// <param name="step">Joriy step indeksi</param>
    /// <param name="progress">0..1 progress</param>
    event Action<int, float> OnStepCompleted;

    event Action OnTutorialFinished;

    int  TotalSteps { get; }
    bool ManualNext { get; set; }

    void StartTutorial();
    void NextStep();
}
