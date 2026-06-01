# Draw Wall System — Skill

Bu skill `DrawWall.cs`, `DrawAndBoolean.cs`, `WeldingCutter.cs` skriptlari bilan ishlash uchun.

**Fayl joylashuvi:** `Assets/Scripts/Boolean/`

---

## Funksiyalar va ulardan foydalanish

### 1. Boolean operatsiyalar (`DrawAndBoolean.cs`)

**Subtract** — objectdan shakl kesib olish:
```
DrawAndBoolean → operation = Subtract
```
**Union** — ikkita meshni birlashtirish:
```
DrawAndBoolean → operation = Union
```
**Intersect** — kesishgan qismni qoldirish:
```
DrawAndBoolean → operation = Intersect
```
Asosiy method: `PerformBoolean(GameObject shapeMesh)` — `CSG.Subtract/Union/Intersect(targetMesh, shapeMesh)` chaqiradi.

---

### 2. Island Detection (`DrawWall.cs` → `SeparateMeshIslands`)

Boolean kesgandan keyin mesh bir necha bo'lakka bo'linganligini aniqlaydi.

**Algorithm:** BFS (Breadth-First Search) — vertex pozitsiyalari bo'yicha qo'shni uchburchaklarni guruhlaydi.

```csharp
List<Mesh> islands = SeparateMeshIslands(resultMesh);
if (islands.Count > 1)
    // har bir island alohida GameObject
```

**Threshold:** `0.0001f` — yaqin vertex'larni bir guruh deb hisoblash masofasi.  
**Filter:** `newTris.Count < 12` — 4 dan kam uchburchakli bo'laklarni o'tkazib yuboradi.

---

### 3. Closed Shape Detection (`DrawWall.cs` / `WeldingCutter.cs` → `DetectDrawMode`)

Chizilgan shaklning turini avtomatik aniqlaydi:

| Holat | Shart | Natija |
|-------|-------|--------|
| `ClosedShape` | boshi-oxiri < `closedShapeThreshold` (0.3m) va ≥4 nuqta | Donut/teshik kesish |
| `FullCut` | Ikkala uch ham mesh chetida (`IsPointNearMeshEdge`) | Meshni ikkiga bo'lish |
| `PartialGroove` | Qolgan barcha holat | Faqat yoriq |

```csharp
DrawMode mode = DetectDrawMode();
// → ClosedShape, FullCut, yoki PartialGroove
```

**Parametr:** `closedShapeThreshold = 0.3f` — yopiq shakl aniqlash masofasi (metr).

---

### 4. Edge Detection (`IsPointNearMeshEdge`)

Nuqta mesh chetiga yaqinmi — 4 yo'nalishda raycast yuboradi (±tangent, ±perpendicular).

```csharp
bool nearEdge = IsPointNearMeshEdge(points[0]);
```

**Parametr:** `edgeDetectionDistance = 0.15f` — chet aniqlash masofasi.

---

### 5. FullCut — Meshni Bo'lish

```
Chiziq → HandleFullCut()
  → ExtendLineEndpoints(edgeDetectionDistance)  // uchlarni uzaytirish
  → CreateWall()                                 // blade mesh
  → CSG.Subtract(targetMesh, blade)
  → SeparateMeshIslands(result)                  // bo'laklarni ajratish
  → CreatePieceFromMesh() × N                    // har bo'lak uchun GameObject
```

---

### 6. ClosedShape Boolean — Donut Effekti

```
Chiziq → HandleClosedShape()
  → CreateExtrudedMesh()        // yopiq shakldan extrude
  → CSG.Subtract(target, shape) // teshik o'yish
  → CreateCutPiece()            // kesilgan bo'lakni saqlash (keepCutPiece=true)
```

**Kesilgan bo'lak parametrlari:**
- `pieceShrinkFactor = 0.95f` — bo'lak targetdan biroz kichikroq
- `keepCutPiece = true/false` — bo'lakni saqlash
- `addRigidbodyToCutPiece` — bo'lakka fizika qo'shish

---

### 7. Island Cleanup — Thin Bridge O'chirish

`FullCut` da island `1` ta bo'lib qolsa (bridge bor), tozalab qayta urinadi:

```csharp
List<Mesh> TryCleanAndSeparate(Mesh originalMesh)
```

**Parametrlar:**
- `cleanThinBridges = true` — yoqish/o'chirish
- `minTriangleArea = 0.0001f` — shu maydondan kichik uchburchak o'chiriladi
- `minTriangleQuality = 0.05f` — sliver (nozik) uchburchak filter
- `maxCleanupAttempts = 3` — urinishlar soni (har safar threshold × 5 oshadi)

```csharp
Mesh RemoveDegenerateTriangles(Mesh source, float minArea, float minQuality)
```

---

### 8. Wall Mesh Yaratish (`CreateWall`)

Chiziq bo'ylab to'rtburchak devor mesh:
- `wallHeight` — balandlik (normal yo'nalishida)
- `wallThickness` — qalinlik (perpendikulyar)
- `addFoundation` — pastga ham tushirishmi
- `smoothIterations` — silliqlashtirish

---

### 9. PartialGroove — Yoriq

```
Chiziq → HandlePartialGroove()
  → CreateWall()              // blade
  → CSG.Subtract(target, blade)
  → CreatePieceFromMesh()     // bo'linmasdan faqat yangi mesh
```

---

### 10. Ear-Clipping Triangulation

Yopiq 2D polygon → triangle indekslar:
```csharp
int[] Triangulate(Vector2[] points)
// → Snip() + InsideTriangle() yordamida
```

---

### 11. UV Mapping (CutPiece uchun)

- `uvScale` — cap yuza UV scale
- `uvOffset` — cap yuza UV offset
- `applyUVToSides = true` — yon devorlar uchun alohida UV
- `sideUVScale` — yon devorlar UV (chiziq bo'ylab × balandlik)

---

### 12. Mesh Utilities

| Method | Nima qiladi |
|--------|-------------|
| `CenterPivot(obj)` | Mesh pivot'ini markazga ko'chiradi |
| `CalculatePerpendiculars()` | Har nuqta uchun chiziq normal'ga perp vektor |
| `ExtendLineEndpoints(dist)` | Chiziq uchlarini uzaytiradi (FullCut uchun) |
| `GetTargetMeshThickness(point)` | Target mesh qalinligini raycast bilan topadi |
| `CreatePieceFromMesh(mesh, mats, isPiece)` | Natija meshdan GameObject yaratadi |

---

## Tez foydalanish

**Yangi boolean operatsiya qo'shish:**
`DrawAndBoolean.cs` → `BoolOperation` enum ga qo'sh → `PerformBoolean` switch'ga case qo'sh.

**Island threshold sozlash:**
`DrawWall` Inspector → Island Detection Cleanup → `minTriangleArea`, `minTriangleQuality`.

**ClosedShape bo'lakni o'chirish:**
`DrawWall` Inspector → `keepCutPiece = false`.

**FullCut bo'linmasa:**
`cleanThinBridges = true`, `maxCleanupAttempts` ni oshir.

---

## $ARGUMENTS

Agar argument berilsa (masalan: `/draw-wall boolean subtract qo'sh`), shu so'rovni yuqoridagi
funksiyalar kontekstida bajaring — kerakli faylni oching va o'zgartiring.
