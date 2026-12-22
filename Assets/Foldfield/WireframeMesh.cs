using System.Collections.Generic;
using Foldfield.Structures;
using UnityEngine;

namespace Foldfield
{
    static class WireframeMesh
    {
        public static Mesh Build(Structure structure, Vector3 centroid, float widthMeters)
        {
            var atoms = structure.Atoms;
            var bonds = structure.Bonds;
            var vertexCount = bonds.Count * 4;
            var vertices = new Vector3[vertexCount];
            var colors = new Color[vertexCount];
            var otherEnds = new List<Vector3>(vertexCount);
            var sides = new List<Vector2>(vertexCount);
            var indices = new int[bonds.Count * 6];

            for (var i = 0; i < bonds.Count; i++)
            {
                var bond = bonds[i];
                var start = StructureSpace.ToLocal(atoms[bond.FirstAtomIndex].Position, centroid);
                var end = StructureSpace.ToLocal(atoms[bond.SecondAtomIndex].Position, centroid);
                var startColor = ColorForElement(atoms[bond.FirstAtomIndex].Element);
                var endColor = ColorForElement(atoms[bond.SecondAtomIndex].Element);
                var vertex = i * 4;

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

                var index = i * 6;
                indices[index] = vertex;
                indices[index + 1] = vertex + 1;
                indices[index + 2] = vertex + 3;
                indices[index + 3] = vertex;
                indices[index + 4] = vertex + 3;
                indices[index + 5] = vertex + 2;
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
    }
}
