using UnityEngine;
using System.Collections.Generic;

/// <summary>
/// Ikkita WeldableObject svarka qilinganda ular orasidagi seyamda
/// fillet (burchak) weld mesh hosil qiladi.
///
/// Tekis svarka: oddiy yarim silindr bead.
/// Burchak svarka: ikkala yuzani tutashtiruvchi arc cross-section.
/// </summary>
public class AngleWeldMeshBuilder : MonoBehaviour
{
    [Header("Material")]
    public Material weldBeadMaterial;

    [Header("Bead Shape")]
    [Tooltip("Fillet radiusi (m) — burchak o'lchamiga qarab 4-8mm")]
    public float filletRadius  = 0.005f;
    [Tooltip("Seam bo'ylab arc cross-section soni")]
    public int   seamSteps     = 40;
    [Tooltip("Arc bo'yicha vertex soni (ko'proq = yumaloqroq)")]
    public int   arcSegments   = 8;

    [Header("Detection")]
    [Tooltip("Contact point yo'q bo'lganda raycast orqali seam topish masofasi")]
    public float seamSearchDist = 0.15f;

    // ── Public entry point ────────────────────────────────────────────

    /// <summary>MetalWeldingSystem svarka tugaganda chaqiradi.</summary>
    public void BuildSeam(WeldableObject a, WeldableObject b)
    {
        // Contact pointlarni olishga harakat
        ContactPoint[] contacts = a.GetContactsWith(b) ?? b.GetContactsWith(a);

        SeamData seam;
        if (contacts != null && contacts.Length >= 1)
            seam = ComputeSeamFromContacts(contacts);
        else
            seam = ComputeSeamFromBounds(a, b);

        if (!seam.valid) return;

        Mesh mesh = BuildMesh(seam);
        if (mesh == null) return;

        SpawnMeshObject(mesh, seam.center, a.transform);
    }

    // ── Seam data ─────────────────────────────────────────────────────

    private struct SeamData
    {
        public bool     valid;
        public Vector3  start;
        public Vector3  end;
        public Vector3  center;
        public Vector3  seamDir;    // seam bo'ylab yo'nalish
        public Vector3  normalA;    // A yuzaning normali
        public Vector3  normalB;    // B yuzaning normali (burchak uchun)
        public float    length;
    }

    private SeamData ComputeSeamFromContacts(ContactPoint[] contacts)
    {
        // Barcha contact pointlarning o'rtasi va dominant normal
        Vector3 center  = Vector3.zero;
        Vector3 normalSum = Vector3.zero;

        foreach (var c in contacts)
        {
            center    += c.point;
            normalSum += c.normal;
        }
        center    /= contacts.Length;
        normalSum  = normalSum.normalized;

        // Seam yo'nalishi: eng uzoq ikkita point orasidagi vektor
        Vector3 seamStart = contacts[0].point;
        Vector3 seamEnd   = contacts[0].point;
        float   maxDist   = 0f;

        for (int i = 0; i < contacts.Length; i++)
        for (int j = i + 1; j < contacts.Length; j++)
        {
            float d = Vector3.Distance(contacts[i].point, contacts[j].point);
            if (d > maxDist)
            {
                maxDist   = d;
                seamStart = contacts[i].point;
                seamEnd   = contacts[j].point;
            }
        }

        Vector3 seamDir = (seamEnd - seamStart);
        float   length  = seamDir.magnitude;

        // Seam juda qisqa bo'lsa normaldan yo'nalish olamiz
        if (length < 0.005f)
        {
            seamDir = Vector3.Cross(normalSum, Vector3.up);
            if (seamDir.sqrMagnitude < 0.01f)
                seamDir = Vector3.Cross(normalSum, Vector3.forward);
            seamDir  = seamDir.normalized;
            length   = filletRadius * 4f;
            seamStart = center - seamDir * length * 0.5f;
            seamEnd   = center + seamDir * length * 0.5f;
        }
        else
        {
            seamDir = seamDir / length;
        }

        // B yuzaning normalini topish: contact normaliga perpendikulyar va seamDir ga perpendikulyar
        Vector3 normalA = normalSum;
        Vector3 normalB = Vector3.Cross(seamDir, normalA).normalized;

        // Burchak tekshiruvi: agar normalB ~ normalA bo'lsa tekis svarka (normalB = normalA)
        if (Vector3.Dot(normalA, normalB) > 0.9f)
            normalB = normalA;

        return new SeamData
        {
            valid   = true,
            start   = seamStart,
            end     = seamEnd,
            center  = center,
            seamDir = seamDir,
            normalA = normalA,
            normalB = normalB,
            length  = length,
        };
    }

    private SeamData ComputeSeamFromBounds(WeldableObject a, WeldableObject b)
    {
        // Bounds asosida taxminiy seam
        Bounds ba = GetBounds(a);
        Bounds bb = GetBounds(b);

        Vector3 ptA   = ba.ClosestPoint(bb.center);
        Vector3 ptB   = bb.ClosestPoint(ba.center);
        Vector3 center = (ptA + ptB) * 0.5f;
        Vector3 aToB   = (bb.center - ba.center).normalized;

        Vector3 normalA = -aToB;
        Vector3 seamDir = Vector3.Cross(aToB, Vector3.up);
        if (seamDir.sqrMagnitude < 0.01f)
            seamDir = Vector3.Cross(aToB, Vector3.forward);
        seamDir = seamDir.normalized;

        float length = Mathf.Min(ba.size.magnitude, bb.size.magnitude) * 0.5f;
        length = Mathf.Max(length, filletRadius * 4f);

        return new SeamData
        {
            valid   = true,
            start   = center - seamDir * length * 0.5f,
            end     = center + seamDir * length * 0.5f,
            center  = center,
            seamDir = seamDir,
            normalA = normalA,
            normalB = aToB,
            length  = length,
        };
    }

    // ── Mesh generation ───────────────────────────────────────────────

    private Mesh BuildMesh(SeamData s)
    {
        // Burchak o'lchash: normalA va normalB orasidagi burchak
        float dot   = Mathf.Clamp(Vector3.Dot(s.normalA, s.normalB), -1f, 1f);
        float angle = Mathf.Acos(dot); // radianlar

        // Arc parametrlari
        // Tekis (angle ~ 0): yarim doira (π)
        // 90° burchak: to'liq burchakni yopuvchi arc
        bool isFillet = angle > 0.3f; // ~17° dan katta bo'lsa burchak svarka

        var verts = new List<Vector3>();
        var tris  = new List<int>();
        var uvs   = new List<Vector2>();

        int steps = Mathf.Max(seamSteps, 2);
        int arcs  = Mathf.Max(arcSegments, 3);

        // Seam bo'ylab har bir cross-section uchun arc vertexlar hosil qilamiz
        for (int i = 0; i <= steps; i++)
        {
            float t      = (float)i / steps;
            Vector3 pos  = Vector3.Lerp(s.start, s.end, t);
            float   uv_x = t;

            AppendArcVertices(pos, s.normalA, s.normalB, s.seamDir,
                              isFillet, arcs, verts, uvs, uv_x);
        }

        // Quad strip: har bir step → step+1, arc bo'yicha
        int ringSize = arcs + 1;
        for (int i = 0; i < steps; i++)
        {
            int baseA = i       * ringSize;
            int baseB = (i + 1) * ringSize;

            for (int j = 0; j < arcs; j++)
            {
                int a = baseA + j,     b = baseA + j + 1;
                int c = baseB + j,     d = baseB + j + 1;

                // CCW (Unity default)
                tris.Add(a); tris.Add(c); tris.Add(b);
                tris.Add(b); tris.Add(c); tris.Add(d);
            }
        }

        var mesh = new Mesh { name = "WeldFillet" };
        mesh.SetVertices(verts);
        mesh.SetUVs(0, uvs);
        mesh.SetTriangles(tris, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return mesh;
    }

    /// <summary>
    /// Bir cross-section uchun arc vertexlarini hosil qiladi.
    /// Tekis svarkada: yarim doira (normalA yo'nalishiga)
    /// Burchak svarkada: normalA → normalB orasidagi arc
    /// </summary>
    private void AppendArcVertices(
        Vector3 center,
        Vector3 normalA, Vector3 normalB,
        Vector3 seamDir,
        bool isFillet, int arcs,
        List<Vector3> verts, List<Vector2> uvs,
        float uv_x)
    {
        // Burchak svarka: arc from normalA to normalB in yuzalar orasida
        // Tekis svarka: arc around seamDir (yarim doira)

        Vector3 arcStart, arcEnd, arcAxis;

        if (isFillet)
        {
            // Fillet arc: ikkala yuzani tutashtiradi
            // Arc o'qi = seamDir
            // Arc boshi: A yuzada (normalA yo'nalishida center dan)
            // Arc oxiri: B yuzada (normalB yo'nalishida center dan)
            arcAxis  = seamDir;
            arcStart = normalA;
            arcEnd   = normalB;
        }
        else
        {
            // Tekis arc: seamDir atrofida yarim doira
            arcAxis  = seamDir;
            arcStart = Vector3.Cross(seamDir, normalA).normalized;
            arcEnd   = -arcStart;
        }

        // normalA va normalB o'rtasidagi burchak
        float dot      = Mathf.Clamp(Vector3.Dot(arcStart, arcEnd), -1f, 1f);
        float totalAng = Mathf.Acos(dot);

        // Burchak 0 ga yaqin bo'lsa fallback
        if (totalAng < 0.01f) totalAng = Mathf.PI;

        // Cross product sign tekshiruv
        Vector3 cross = Vector3.Cross(arcStart, arcEnd);
        if (Vector3.Dot(cross, arcAxis) < 0f) totalAng = -totalAng;

        for (int j = 0; j <= arcs; j++)
        {
            float   frac  = (float)j / arcs;
            float   ang   = totalAng * frac;
            Vector3 dir   = (Quaternion.AngleAxis(ang * Mathf.Rad2Deg, arcAxis) * arcStart).normalized;
            Vector3 vPos  = center + dir * filletRadius;

            verts.Add(vPos);
            uvs.Add(new Vector2(uv_x, frac));
        }
    }

    // ── Spawn ─────────────────────────────────────────────────────────

    private void SpawnMeshObject(Mesh mesh, Vector3 position, Transform parent)
    {
        var go = new GameObject("WeldFillet_Seam");
        go.transform.position = position;
        go.transform.SetParent(parent, worldPositionStays: true);

        go.AddComponent<MeshFilter>().mesh = mesh;

        var mr = go.AddComponent<MeshRenderer>();
        mr.sharedMaterial    = weldBeadMaterial;
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        mr.receiveShadows    = false;
    }

    // ── Helpers ───────────────────────────────────────────────────────

    private static Bounds GetBounds(WeldableObject obj)
    {
        var renderers = obj.GetComponentsInChildren<Renderer>();
        if (renderers.Length == 0)
            return new Bounds(obj.transform.position, Vector3.one * 0.05f);

        var b = renderers[0].bounds;
        for (int i = 1; i < renderers.Length; i++) b.Encapsulate(renderers[i].bounds);
        return b;
    }
}
