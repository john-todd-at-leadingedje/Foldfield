using System.Collections.Generic;
using Foldfield.Structures;
using UnityEngine;

namespace Foldfield
{
    /// <summary>
    /// Cartoon ribbon along each polymer chain.
    /// Helices are wide bands, sheets are arrows, and coil is a thin ribbon.
    /// When HELIX/SHEET records are missing, every residue is drawn as coil.
    /// </summary>
    static class CartoonMesh
    {
        const int SamplesPerResidue = 4;
        static readonly Color HelixColor = new Color(0.86f, 0.28f, 0.55f);
        static readonly Color SheetColor = new Color(0.95f, 0.82f, 0.22f);
        static readonly Color CoilColor = new Color(0.78f, 0.8f, 0.84f);

        public static Mesh Build(Structure structure, Vector3 centroid)
        {
            var vertices = new List<Vector3>();
            var normals = new List<Vector3>();
            var colors = new List<Color>();
            var indices = new List<int>();

            var models = structure.Models;
            for (var modelIndex = 0; modelIndex < models.Count; modelIndex++)
            {
                var chains = models[modelIndex].Chains;
                for (var chainIndex = 0; chainIndex < chains.Count; chainIndex++)
                    AddChain(structure, chains[chainIndex], centroid, vertices, normals, colors, indices);
            }

            var mesh = new Mesh();
            mesh.name = "Cartoon";
            if (vertices.Count > 65535)
                mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;

            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetColors(colors);
            mesh.SetTriangles(indices, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        static void AddChain(
            Structure structure,
            Chain chain,
            Vector3 centroid,
            List<Vector3> vertices,
            List<Vector3> normals,
            List<Color> colors,
            List<int> indices)
        {
            var points = new List<BackbonePoint>();
            var residues = chain.Residues;
            for (var i = 0; i < residues.Count; i++)
            {
                var residue = residues[i];
                if (residue.IsHetero)
                    continue;

                Vector3 ca;
                Vector3 oxygen;
                if (!TryBackbone(residue, out ca, out oxygen))
                    continue;

                points.Add(new BackbonePoint
                {
                    Ca = ca,
                    Oxygen = oxygen,
                    Kind = Classify(structure, chain, residue),
                    ResidueIndex = i
                });
            }

            if (points.Count == 0)
                return;

            for (var i = 0; i < points.Count; i++)
            {
                var point = points[i];
                point.Arrow = point.Kind == ResidueKind.Sheet
                    && (i == points.Count - 1 || points[i + 1].Kind != ResidueKind.Sheet);
                points[i] = point;
            }

            var samples = new List<RibbonSample>();
            if (points.Count == 1)
            {
                samples.Add(SampleAt(points, 0, 0f));
            }
            else
            {
                for (var i = 0; i < points.Count - 1; i++)
                {
                    for (var step = 0; step < SamplesPerResidue; step++)
                    {
                        var t = step / (float)SamplesPerResidue;
                        samples.Add(SampleAt(points, i, t));
                    }
                }

                samples.Add(SampleAt(points, points.Count - 2, 1f));
            }

            Orient(samples);
            Sweep(samples, centroid, vertices, normals, colors, indices);
        }

        static RibbonSample SampleAt(List<BackbonePoint> points, int segment, float t)
        {
            var p0 = points[Mathf.Max(segment - 1, 0)];
            var p1 = points[segment];
            var p2 = points[Mathf.Min(segment + 1, points.Count - 1)];
            var p3 = points[Mathf.Min(segment + 2, points.Count - 1)];
            var kind = t < 0.5f ? p1.Kind : p2.Kind;
            var arrow = p2.Arrow || (t > 0.65f && p1.Arrow);
            return new RibbonSample
            {
                Position = Catmull(p0.Ca, p1.Ca, p2.Ca, p3.Ca, t),
                Oxygen = Catmull(p0.Oxygen, p1.Oxygen, p2.Oxygen, p3.Oxygen, t),
                Kind = kind,
                Arrow = arrow && kind == ResidueKind.Sheet,
                ArrowT = arrow ? Mathf.Clamp01((t - 0.15f) / 0.85f) : 0f
            };
        }

        static void Orient(List<RibbonSample> samples)
        {
            for (var i = 0; i < samples.Count; i++)
            {
                var previous = samples[Mathf.Max(i - 1, 0)].Position;
                var next = samples[Mathf.Min(i + 1, samples.Count - 1)].Position;
                var tangent = next - previous;
                if (tangent.sqrMagnitude < 0.000001f)
                    tangent = Vector3.forward;
                tangent.Normalize();

                var sample = samples[i];
                var normal = sample.Oxygen - sample.Position;
                normal -= tangent * Vector3.Dot(normal, tangent);
                if (normal.sqrMagnitude < 0.000001f)
                    normal = Vector3.Cross(tangent, Vector3.up);
                if (normal.sqrMagnitude < 0.000001f)
                    normal = Vector3.Cross(tangent, Vector3.right);
                normal.Normalize();

                if (i > 0 && Vector3.Dot(normal, samples[i - 1].Normal) < 0f)
                    normal = -normal;

                sample.Tangent = tangent;
                sample.Normal = normal;
                sample.Side = Vector3.Cross(tangent, normal).normalized;
                samples[i] = sample;
            }
        }

        static void Sweep(
            List<RibbonSample> samples,
            Vector3 centroid,
            List<Vector3> vertices,
            List<Vector3> normals,
            List<Color> colors,
            List<int> indices)
        {
            if (samples.Count == 0)
                return;

            var rings = new int[samples.Count];
            for (var i = 0; i < samples.Count; i++)
            {
                rings[i] = vertices.Count;
                AddRing(samples[i], centroid, vertices, normals, colors);
            }

            for (var i = 0; i < samples.Count - 1; i++)
            {
                var a = rings[i];
                var b = rings[i + 1];
                for (var edge = 0; edge < 4; edge++)
                {
                    var next = (edge + 1) % 4;
                    indices.Add(a + edge);
                    indices.Add(b + edge);
                    indices.Add(b + next);
                    indices.Add(a + edge);
                    indices.Add(b + next);
                    indices.Add(a + next);
                }
            }
        }

        static void AddRing(
            RibbonSample sample,
            Vector3 centroid,
            List<Vector3> vertices,
            List<Vector3> normals,
            List<Color> colors)
        {
            float halfWidth;
            float halfThickness;
            Color color;
            switch (sample.Kind)
            {
                case ResidueKind.Helix:
                    halfWidth = 1.15f;
                    halfThickness = 0.18f;
                    color = HelixColor;
                    break;
                case ResidueKind.Sheet:
                    halfWidth = sample.Arrow ? Mathf.Lerp(1.35f, 0.05f, sample.ArrowT * sample.ArrowT) : 1.35f;
                    if (sample.Arrow && sample.ArrowT < 0.35f)
                        halfWidth = Mathf.Lerp(1.35f, 2.05f, sample.ArrowT / 0.35f);
                    halfThickness = 0.16f;
                    color = SheetColor;
                    break;
                default:
                    halfWidth = 0.28f;
                    halfThickness = 0.18f;
                    color = CoilColor;
                    break;
            }

            var width = halfWidth * StructureSpace.MetersPerAngstrom;
            var thickness = halfThickness * StructureSpace.MetersPerAngstrom;
            var origin = StructureSpace.ToLocal(sample.Position, centroid);
            var side = sample.Side;
            var normal = sample.Normal;

            vertices.Add(origin - side * width + normal * thickness);
            vertices.Add(origin + side * width + normal * thickness);
            vertices.Add(origin + side * width - normal * thickness);
            vertices.Add(origin - side * width - normal * thickness);

            normals.Add(normal);
            normals.Add(normal);
            normals.Add(-normal);
            normals.Add(-normal);

            colors.Add(color);
            colors.Add(color);
            colors.Add(color);
            colors.Add(color);
        }

        static ResidueKind Classify(Structure structure, Chain chain, Residue residue)
        {
            var helices = structure.Helices;
            for (var i = 0; i < helices.Count; i++)
            {
                if (Contains(chain, residue, helices[i].ChainId, helices[i].StartSequenceNumber, helices[i].StartInsertionCode, helices[i].EndSequenceNumber, helices[i].EndInsertionCode))
                    return ResidueKind.Helix;
            }

            var sheets = structure.Sheets;
            for (var i = 0; i < sheets.Count; i++)
            {
                if (Contains(chain, residue, sheets[i].ChainId, sheets[i].StartSequenceNumber, sheets[i].StartInsertionCode, sheets[i].EndSequenceNumber, sheets[i].EndInsertionCode))
                    return ResidueKind.Sheet;
            }

            return ResidueKind.Coil;
        }

        static bool Contains(
            Chain chain,
            Residue residue,
            string chainId,
            int startSequence,
            char startInsertion,
            int endSequence,
            char endInsertion)
        {
            if (chain.Id != chainId)
                return false;

            var start = IndexOf(chain, startSequence, startInsertion);
            var end = IndexOf(chain, endSequence, endInsertion);
            var current = IndexOf(chain, residue.SequenceNumber, residue.InsertionCode);
            if (start >= 0 && end >= 0 && current >= 0)
            {
                if (start > end)
                {
                    var swap = start;
                    start = end;
                    end = swap;
                }

                return current >= start && current <= end;
            }

            return residue.SequenceNumber >= startSequence && residue.SequenceNumber <= endSequence;
        }

        static int IndexOf(Chain chain, int sequence, char insertion)
        {
            var residues = chain.Residues;
            for (var i = 0; i < residues.Count; i++)
            {
                if (residues[i].SequenceNumber == sequence && residues[i].InsertionCode == insertion)
                    return i;
            }

            return -1;
        }

        static bool TryBackbone(Residue residue, out Vector3 ca, out Vector3 oxygen)
        {
            ca = Vector3.zero;
            oxygen = Vector3.zero;
            var foundCa = false;
            var foundO = false;
            var atoms = residue.Atoms;
            for (var i = 0; i < atoms.Count; i++)
            {
                if (atoms[i].Name == "CA")
                {
                    ca = StructureSpace.ToUnity(atoms[i].Position);
                    foundCa = true;
                }
                else if (atoms[i].Name == "O")
                {
                    oxygen = StructureSpace.ToUnity(atoms[i].Position);
                    foundO = true;
                }
            }

            if (!foundCa)
                return false;

            if (!foundO)
                oxygen = ca + Vector3.up;

            return true;
        }

        static Vector3 Catmull(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, float t)
        {
            var t2 = t * t;
            var t3 = t2 * t;
            return 0.5f * (
                2f * p1
                + (-p0 + p2) * t
                + (2f * p0 - 5f * p1 + 4f * p2 - p3) * t2
                + (-p0 + 3f * p1 - 3f * p2 + p3) * t3);
        }

        enum ResidueKind
        {
            Coil,
            Helix,
            Sheet
        }

        struct BackbonePoint
        {
            public Vector3 Ca;
            public Vector3 Oxygen;
            public ResidueKind Kind;
            public bool Arrow;
            public int ResidueIndex;
        }

        struct RibbonSample
        {
            public Vector3 Position;
            public Vector3 Oxygen;
            public Vector3 Tangent;
            public Vector3 Normal;
            public Vector3 Side;
            public ResidueKind Kind;
            public bool Arrow;
            public float ArrowT;
        }
    }
}
