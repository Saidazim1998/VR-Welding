# Draw Extrude Shape — Skill

Bu skill `DrawExtrudeShape.cs` skripti bilan ishlash uchun — object ustiga line chizib,
sirt normal'i bo'ylab extrude qilingan mesh yaratadi va (ixtiyoriy) target bilan boolean kesadi.

**Fayl joylashuvi:** `Assets/Scripts/Boolean/DrawExtrudeShape.cs`

---

## Ishlash oqimi

```
Mouse bosib-sudrab-qo'yib yuborish (LMB)
  → StartDrawing()      // raycast targetLayer ga, drawNormal saqlanadi
  → ContinueDrawing()   // minPointDistance dan uzoq nuqtalar qo'shiladi (preview LineRenderer)
  → FinishDrawing()
       → CloseLoop()              // yopiqmi? bool qaytaradi (pastga qara)
       → closed  → CreateExtrudedMesh()  // yopiq shakl: triangulyatsiya → extrude
       → !closed → CreateWallMesh()      // ochiq line: chiziq bo'ylab devor
```

Natija (yopiq): `ExtrudedShape_N` GameObject. Natija (ochiq): `WallShape_N` GameObject.
Ikkalasi ham MeshFilter + MeshRenderer + MeshCollider bilan.

---

## Inspector parametrlari

| Parametr | Nima qiladi | Default |
|----------|-------------|---------|
| `cam` | Raycast kamerasi (bo'sh bo'lsa `Camera.main`) | — |
| `targetLayer` | Qaysi object ustiga chizish mumkin | — |
| `minPointDistance` | Nuqtalar orasidagi minimum masofa | 0.05 |
| `closeThreshold` | Boshi/oxiri shu masofadan yaqin bo'lsa avtomatik tutashtiriladi | 0.1 |
| `trimSelfIntersection` | Line o'zini kesib o'tsa ortiqcha "dum"ni kesib tashlash | true |
| `matchTargetHeight` | Mesh balandligi target mesh qalinligiga teng bo'lsin (raycast) | true |
| `extrudeDepth` | Fallback chuqurlik (matchTargetHeight=false yoki qalinlik topilmasa) | 0.3 |
| `heightSegments` | Balandlik bo'ylab segmentlar soni (qo'shimcha edge loop) | 2 |
| `surfaceOffset` | Chizilgan shakl sirtdan ko'tarilishi | 0.01 |
| `wallThickness` | Devor qalinligi (ochiq line uchun, chiziqqa perpendikulyar) | 0.05 |
| `performBoolean` | Chizilgan mesh bilan target'ni kesish (CSG.Subtract) | true |
| `pieceMass` | Kesilgan bo'lak (chizilgan mesh) Rigidbody massasi | 1 |
| `pieceShrinkFactor` | Boolean'dan keyin bo'lakni kichraytirish (teshikka tiqilmasligi uchun) | 0.95 |
| `shapeMaterial` | Mesh materiali (bo'sh bo'lsa Standard) | — |
| `previewColor` | Preview line rangi | cyan |

---

## 1. Yopiq qilish vs Wall — `CloseLoop()` (bool qaytaradi)

1. **self-intersection** (`TryTrimSelfIntersection`): chizilgan yo'l 2D tekislikda
   o'zini kesib o'tsa (`SegmentsIntersect`), kesishish nuqtasidan halqani ajratib oladi,
   ortiqcha dumni tashlaydi → `true` (yopiq).
2. **proximity**: boshi va oxiri `closeThreshold` dan yaqin bo'lsa tutashtiriladi → `true` (yopiq).
3. **ikkalasi ham yo'q** → `false` (ochiq line).

`FinishDrawing` natijaga qarab yo'naltiradi:
- `true`  → `CreateExtrudedMesh()` (yopiq shakl, ichi to'ldirilgan extrude)
- `false` → `CreateWallMesh()` (chiziq bo'ylab devor)

```csharp
bool CloseLoop()                  // master, yopiqligini qaytaradi
bool TryTrimSelfIntersection()    // kesishishni topib halqa ajratadi
bool SegmentsIntersect(a,b,c,d, out point)  // 2D segment kesishish
```

### Wall — `CreateWallMesh()`

Ochiq line bo'lsa: har nuqta uchun chiziqqa perpendikulyar (`CalculatePerpendiculars`)
`wallThickness` qalinlik + `drawNormal` bo'ylab `extrudeDepth` balandlik. `WallShape_N` yaratadi.

Yon devorlar balandlik bo'ylab `heightSegments` level'ga bo'linadi (extrude mesh kabi
qo'shimcha edge loop'lar). Vertex indeks: `Out(i,r)=r*stride+i*2`, `In(i,r)=+1`, `stride=count*2`.
Winding `DrawWall.CreateWall` bilan bir xil + tepa va past cap'lar (yopiq manifold).

**matchTargetHeight wall'ga ta'siri:** `baseOffset = -depth` qilib wall object ichidan
**pastga** o'tadi — chizilgan line tepa (sirt+offset), pastdan ham `surfaceOffset` chiqib turadi
(yopiq extrude mesh bilan aynan bir xil). `matchTargetHeight=false` bo'lsa wall sirtdan
**tepaga** ko'tariladi (eski xatti-harakat).

---

## 1b. Boolean + fizika — `FinalizeDrawnObject()`

Har ikkala mesh quruvchi (`CreateExtrudedMesh`, `CreateWallMesh`) oxirida chaqiriladi:

1. `performBoolean=true` va `targetMesh != null` bo'lsa: `CSG.Subtract(targetMesh, drawnObj)`.
   Natija yangi GameObject'ga qo'yiladi (mesh world-space, identity transform, target layer/tag
   saqlanadi), eski `targetMesh` o'chiriladi. Yangi target ham collider'li → keyingi chizishlar uni topadi.
2. **`keepAsPiece`** ga qarab:
   - **Extrude mesh (`true`):** bo'lak saqlanadi. `pieceShrinkFactor` (0.95) ga kichraytiriladi
     (teshikka tiqilmasligi uchun, vertex'lar **bounds markazi atrofida** — `transform.localScale`
     EMAS, chunki wall pivot'i origin'da). So'ng convex **MeshCollider + Rigidbody** (`pieceMass`)
     → fizika bilan tushadi.
   - **Wall (`false`):** faqat kesish uchun ishlatiladi. Boolean bajarilgach `Destroy(drawnObj)`.

```csharp
void FinalizeDrawnObject(GameObject drawnObj, bool keepAsPiece)  // CSG.Subtract; piece→shrink+fizika, wall→destroy
void ShrinkMeshAroundCenter(GameObject obj, float f)             // vertex'larni bounds markazi atrofida kichraytiradi
```

**Eslatma:** Rigidbody bilan MeshCollider **convex** bo'lishi shart (Unity talabi) — concave
shakllar taxminiy convex hull bilan almashtiriladi. Boolean kerak bo'lmasa `performBoolean=false`.

---

## 2. Normallar to'g'ri chiqishi — MUHIM

Protseduraviy mesh'da normallar tashqaridan ko'rinishi uchun:

1. **CCW normallashtirish** — `Area(points2D) < 0` bo'lsa `Array.Reverse(points2D)`.
   Chizish yo'nalishi (CW/CCW) ga qaramay winding deterministik bo'ladi.
2. **Cap winding** — front cap `capTriangles` as-is, back cap teskari (`[i+2],[i+1],[i]`+n).
   Bu `DrawAndBoolean.cs` bilan bir xil — Unity konvensiyasiga to'g'ri keladi.
3. `RecalculateNormals` winding'ni **tuzatmaydi** — faqat winding to'g'ri bo'lsa to'g'ri normal beradi.

---

## 3. Extrude mesh qurish — `BuildExtrudedMesh()`

- Front cap (sirt, depth 0) + back cap (depth `-extrudeDepth`) — `Triangulate` (ear-clipping).
- Yon devorlar: `heightSegments+1` ta ring vertex (alohida, cap vertexlaridan ajralgan),
  qo'shni ringlar quad bilan bog'lanadi → balandlik bo'ylab qo'shimcha edge loop'lar.

```csharp
Mesh BuildExtrudedMesh(Vector2[] shape, int[] capTriangles, Vector3 right, Vector3 up, Vector3 normal, float depth)
int[] Triangulate(Vector2[] pts)   // ear-clipping (Snip + InsideTriangle)
void GetPlaneBasis(out right, out up)
```

### Balandlik = target qalinligi — `GetExtrudeDepth()`

`matchTargetHeight=true` (default) bo'lsa, extrude chuqurligi chizilayotgan target mesh
qalinligiga teng. `StartDrawing` da `targetMesh` saqlanadi, keyin uning **collider/renderer
bounds** (AABB) ining `drawNormal` o'qi bo'ylab kengligi qalinlik sifatida olinadi.
Bu har qanday collider turi (Box, convex, MeshCollider) uchun ishonchli — `RaycastAll`
convex/box collider'da faqat bitta hit qaytarib, qalinlikni topa olmaydi, shuning uchun
bounds usuli ishlatiladi. Topilmasa yoki `matchTargetHeight=false` bo'lsa `extrudeDepth`.
Ham extrude mesh, ham wall'ga ta'sir qiladi.

**surfaceOffset tepa+past:** `matchTargetHeight` bo'lganda chuqurlik = `thickness + 2*surfaceOffset`.
Front cap allaqachon `surfaceOffset` tepaga ko'tarilgan, qo'shimcha `2*surfaceOffset` orqali back cap
pastdan ham `surfaceOffset` chiqib turadi — mesh target'ni ustdan ham, ostdan ham qoplaydi.

```csharp
float GetExtrudeDepth(Vector3 worldPoint)       // matchTargetHeight tekshiradi
float GetTargetMeshThickness(Vector3 fromPoint) // collider/renderer bounds AABB proyeksiyasi
```

---

## Tez foydalanish

- **Komponentni qo'shish:** sahnadagi GameObject'ga `DrawExtrudeShape` qo'sh, `targetLayer` ni belgila.
- **Ko'proq edge loop:** `heightSegments` ni oshir (2 → 3, 4...).
- **Chuqurroq mesh:** `extrudeDepth` ni oshir.
- **Yopilmayapti:** `closeThreshold` ni oshir yoki line uchlarini yaqinroq chiz.
- **Normallar teskari:** yuqoridagi "Normallar" bo'limiga qara — winding qoidasini buzma.

**Farqi `DrawWall.cs` / `DrawAndBoolean.cs` dan:** bu skript yopiq/ochiq line'ni avtomatik
aniqlaydi (mesh yoki wall), matchTargetHeight bilan target qalinligiga moslashadi, va
`performBoolean` orqali CSG.Subtract + kesilgan bo'lakka fizika beradi.

---

## $ARGUMENTS

Agar argument berilsa (masalan: `/draw-extrude heightSegments 4 qil`), shu so'rovni
yuqoridagi funksiyalar kontekstida bajaring — `DrawExtrudeShape.cs` ni och va o'zgartir.
