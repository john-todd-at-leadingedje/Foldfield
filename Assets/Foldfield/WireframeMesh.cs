using System.Collections.Generic;
using Foldfield.Structures;
using UnityEngine;

namespace Foldfield
{
    static class WireframeMesh
    {
        const float HeteroBondAngstroms = 1.9f;
        const float IsolatedArmAngstroms = 0.35f;

        public static Mesh Build(Structure structure, Vector3 centroid, float widthMeters)
        {
            return Build(structure, centroid, widthMeters, StructurePart.Chain);
        }

        public static Mesh Build(Structure structure, Vector3 centroid, float widthMeters, StructurePart part)
        {
            var atoms = structure.Atoms;
            var bonds = CollectBonds(structure, part);
            var isolated = IsolatedAtoms(atoms, bonds, part);
            var segmentCount = bonds.Count + isolated.Count * 3;
            var vertexCount = segmentCount * 4;
            var vertices = new Vector3[vertexCount];
            var colors = new Color[vertexCount];
            var otherEnds = new List<Vector3>(vertexCount);
            var sides = new List<Vector2>(vertexCount);
            var indices = new int[segmentCount * 6];

            var segment = 0;
            for (var i = 0; i < bonds.Count; i++)
            {
                var bond = bonds[i];
                AddSegment(
                    atoms[bond.FirstAtomIndex],
                    atoms[bond.SecondAtomIndex],
                    centroid,
                    segment,
                    vertices,
                    colors,
                    otherEnds,
                    sides,
                    indices);
                segment++;
            }

            for (var i = 0; i < isolated.Count; i++)
            {
                var atom = atoms[isolated[i]];
                var origin = atom.Position;
                AddIsolatedArm(atom, origin, IsolatedArmAngstroms, 0f, 0f, centroid, ref segment, vertices, colors, otherEnds, sides, indices);
                AddIsolatedArm(atom, origin, 0f, IsolatedArmAngstroms, 0f, centroid, ref segment, vertices, colors, otherEnds, sides, indices);
                AddIsolatedArm(atom, origin, 0f, 0f, IsolatedArmAngstroms, centroid, ref segment, vertices, colors, otherEnds, sides, indices);
            }

            var mesh = new Mesh();
            mesh.name = "Wireframe";
            if (vertexCount > 65535)
                mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;

            mesh.vertices = vertices;
            mesh.colors = colors;
            mesh.SetUVs(0, otherEnds);
            mesh.SetUVs(1, sides);
            mesh.SetIndices(indices, MeshTopology.Triangles, 0);
            mesh.RecalculateBounds();

            var bounds = mesh.bounds;
            bounds.Expand(widthMeters * 2f);
            mesh.bounds = bounds;
            return mesh;
        }

        public static Color ColorForElement(string element)
        {
            switch (element)
            {
                case "C": return new Color(0.75f, 0.75f, 0.75f);
                case "N": return new Color(0.25f, 0.45f, 0.95f);
                case "O": return new Color(0.9f, 0.2f, 0.15f);
                case "S": return new Color(0.95f, 0.9f, 0.2f);
                case "P": return new Color(1f, 0.55f, 0.1f);
                case "H": return Color.white;
                default: return new Color(0.9f, 0.55f, 0.7f);
            }
        }

        static List<Bond> CollectBonds(Structure structure, StructurePart part)
        {
            var bonds = new List<Bond>();
            var atoms = structure.Atoms;
            var source = structure.Bonds;
            for (var i = 0; i < source.Count; i++)
            {
                var bond = source[i];
                if (StructureParts.Matches(atoms[bond.FirstAtomIndex], part)
                    && StructureParts.Matches(atoms[bond.SecondAtomIndex], part))
                {
                    bonds.Add(bond);
                }
            }

            if (part == StructurePart.Chain)
                return bonds;

            AddHeteroBonds(structure, part, bonds);
            return bonds;
        }

        static void AddHeteroBonds(Structure structure, StructurePart part, List<Bond> bonds)
        {
            var seen = new HashSet<long>();
            for (var i = 0; i < bonds.Count; i++)
                seen.Add(BondKey(bonds[i].FirstAtomIndex, bonds[i].SecondAtomIndex));

            var cutoff = HeteroBondAngstroms * HeteroBondAngstroms;
            var models = structure.Models;
            for (var modelIndex = 0; modelIndex < models.Count; modelIndex++)
            {
                var chains = models[modelIndex].Chains;
                for (var chainIndex = 0; chainIndex < chains.Count; chainIndex++)
                {
                    var residues = chains[chainIndex].Residues;
                    for (var residueIndex = 0; residueIndex < residues.Count; residueIndex++)
                    {
                        var residueAtoms = residues[residueIndex].Atoms;
                        if (residueAtoms.Count == 0 || !StructureParts.Matches(residueAtoms[0], part))
                            continue;

                        for (var i = 0; i < residueAtoms.Count; i++)
                        {
                            for (var j = i + 1; j < residueAtoms.Count; j++)
                            {
                                if (DistanceSquared(residueAtoms[i].Position, residueAtoms[j].Position) > cutoff)
                                    continue;

                                var first = residueAtoms[i].Index;
                                var second = residueAtoms[j].Index;
                                if (!seen.Add(BondKey(first, second)))
                                    continue;

                                bonds.Add(first < second ? new Bond(first, second) : new Bond(second, first));
                            }
                        }
                    }
                }
            }
        }

        static List<int> IsolatedAtoms(IReadOnlyList<Atom> atoms, List<Bond> bonds, StructurePart part)
        {
            var bonded = new bool[atoms.Count];
            for (var i = 0; i < bonds.Count; i++)
            {
                bonded[bonds[i].FirstAtomIndex] = true;
                bonded[bonds[i].SecondAtomIndex] = true;
            }

            var isolated = new List<int>();
            for (var i = 0; i < atoms.Count; i++)
            {
                if (!bonded[i] && StructureParts.Matches(atoms[i], part))
                    isolated.Add(i);
            }

            return isolated;
        }

        static void AddIsolatedArm(
            Atom atom,
            Coordinates origin,
            float dx,
            float dy,
            float dz,
            Vector3 centroid,
            ref int segment,
            Vector3[] vertices,
            Color[] colors,
            List<Vector3> otherEnds,
            List<Vector2> sides,
            int[] indices)
        {
            var start = new Atom(
                atom.Index,
                atom.Serial,
                atom.Name,
                atom.AlternateLocation,
                atom.Element,
                new Coordinates(origin.X - dx, origin.Y - dy, origin.Z - dz),
                atom.Occupancy,
                atom.TemperatureFactor,
                atom.ModelNumber,
                atom.ChainId,
                atom.ResidueName,
                atom.ResidueSequenceNumber,
                atom.InsertionCode,
                atom.IsHetero);
            var end = new Atom(
                atom.Index,
                atom.Serial,
                atom.Name,
                atom.AlternateLocation,
                atom.Element,
                new Coordinates(origin.X + dx, origin.Y + dy, origin.Z + dz),
                atom.Occupancy,
                atom.TemperatureFactor,
                atom.ModelNumber,
                atom.ChainId,
                atom.ResidueName,
                atom.ResidueSequenceNumber,
                atom.InsertionCode,
                atom.IsHetero);
            AddSegment(start, end, centroid, segment, vertices, colors, otherEnds, sides, indices);
            segment++;
        }

        static void AddSegment(
            Atom startAtom,
            Atom endAtom,
            Vector3 centroid,
            int segment,
            Vector3[] vertices,
            Color[] colors,
            List<Vector3> otherEnds,
            List<Vector2> sides,
            int[] indices)
        {
            var start = StructureSpace.ToLocal(startAtom.Position, centroid);
            var end = StructureSpace.ToLocal(endAtom.Position, centroid);
            var startColor = ColorForElement(startAtom.Element);
            var endColor = ColorForElement(endAtom.Element);
            var vertex = segment * 4;

            vertices[vertex] = start;
            vertices[vertex + 1] = start;
            vertices[vertex + 2] = end;
            vertices[vertex + 3] = end;

            colors[vertex] = startColor;
            colors[vertex + 1] = startColor;
            colors[vertex + 2] = endColor;
            colors[vertex + 3] = endColor;

            otherEnds.Add(end);
            otherEnds.Add(end);
            otherEnds.Add(start);
            otherEnds.Add(start);

            sides.Add(new Vector2(-1f, 0f));
            sides.Add(new Vector2(1f, 0f));
            sides.Add(new Vector2(-1f, 0f));
            sides.Add(new Vector2(1f, 0f));

            var index = segment * 6;
            indices[index] = vertex;
            indices[index + 1] = vertex + 1;
            indices[index + 2] = vertex + 3;
            indices[index + 3] = vertex;
            indices[index + 4] = vertex + 3;
            indices[index + 5] = vertex + 2;
        }

        static float DistanceSquared(Coordinates first, Coordinates second)
        {
            var dx = first.X - second.X;
            var dy = first.Y - second.Y;
            var dz = first.Z - second.Z;
            return dx * dx + dy * dy + dz * dz;
        }

        static long BondKey(int first, int second)
        {
            var low = first < second ? first : second;
            var high = first < second ? second : first;
            return ((long)low << 32) | (uint)high;
        }
    }
}
