# CLAUDE.md — VR Welding Simulator

## Loyiha Holati (Hozirgi)

**Engine:** Unity 2022.3 LTS  
**Platform:** Oculus Quest 2 (Meta XR SDK / XR Interaction Toolkit)  
**Namespace:** Yo'q — oddiy MonoBehaviour skriptlar, global scope  

### Hozir Mavjud:
- ✅ Stol (table)
- ✅ Shlem (helmet)
- ✅ Svarka apparati (welding machine) — kabel yo'q hali
- ✅ Welding Pin — o'ng qo'l XRGrabInteractable
- ✅ Electrode — chap qo'l XRGrabInteractable
- ✅ Grab Pose System (ikkala ob'ekt uchun)
- ✅ Electrode tip Collider → metall yaqinlashganda stick mesh paydo bo'ladi
- ✅ Svarka yoy effekti (WeldingArcController)
- ✅ Uchqun + tutun particle (WeldMaskController ichida)
- ✅ Svarka izi WeldBeadPainter (tezlik asosida rang)
- ✅ TutorialManager — 5 bosqichli VR qo'llanma
- ✅ WeldingAnalytics — vaqt, masofa, sifat balli
- ❌ Kabel
- ❌ WeldingAudioController (keyinchalik)

---

## Muhim Qoida

Yangi skriptlar yozganda **namespace ishlatma** — mavjud kodga mos bo'lsin.  
`Awake()` da `GetComponent<>()` cache qil, `Update()` ichida **chaqirma**.  
Spark particle uchun **Object Pooling** ishlatilsin (Quest 2 performance).

---

## Svarka Trigger Zanjiri

```
Physics.CheckSphere (WeldMaskController.Update)
    → WeldingArcController  (yoy on/off, Light, LineRenderer)
    → sparkParticles / smokeParticles  (WeldMaskController ichida)
    → WeldBeadPainter        (iz chizish, tezlik asosida rang)
    → OnWeldStarted / OnWeldStopped events
        → TutorialManager    (bosqich kuzatish)
        → WeldingAnalytics   (statistika, ball)
```

## WeldBeadPainter.SpeedQuality eventi
`OnSpeedQualityChanged` — TooSlow / Optimal / TooFast o'zgarganda chaqiriladi.

## Weld Bead Sifat Rangi

| Tezlik        | Holat          | Material               |
|---------------|----------------|------------------------|
| > 80 mm/s     | Juda tez       | WeldBead_TooFast.mat   |
| 50–80 mm/s    | Optimal ✅     | WeldBead_Normal.mat    |
| < 30 mm/s     | Juda sekin     | WeldBead_TooSlow.mat   |

---

## Fayl Joylashuvi

```
Assets/
├── Scripts/
│   ├── WeldSeamGenerator.cs      ← WeldMaskController (master controller)
│   ├── WeldingArcController.cs
│   ├── WeldBeadPainter.cs
│   ├── TutorialManager.cs
│   ├── WeldingAnalytics.cs
│   ├── WeldPinScript.cs
│   ├── WeldStickScript.cs
│   ├── GrabHandPose.cs / HandData.cs / AnimatedHand.cs
│   └── ArcGlowBillboard.cs
├── Prefabs/
│   ├── WeldingArc.prefab
│   ├── SparkParticle.prefab
│   └── WeldBead.prefab
├── Materials/
│   ├── WeldBead_Normal.mat
│   ├── WeldBead_TooFast.mat
│   └── WeldBead_TooSlow.mat
└── Audio/
    └── WeldingArc.wav
```
