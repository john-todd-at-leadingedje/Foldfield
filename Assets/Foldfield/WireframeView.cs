using System.Collections.Generic;
using System.IO;
using Foldfield.Structures;
using UnityEngine;

namespace Foldfield
{
    /// <summary>
    /// Reads a PDB text asset and draws one ribbon for each bond.
    /// The ribbon stays facing the camera so the wire stays visible in VR.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(MeshFilter))]
    [RequireComponent(typeof(MeshRenderer))]
    [AddComponentMenu("Foldfield/Wireframe View")]
    [ExecuteAlways]
    public sealed class WireframeView : MonoBehaviour
    {
        public const string SampleAssetPath = "Assets/Foldfield/Samples/Structures/5XUW.pdb";

        const float MetersPerAngstrom = 0.01f;

        [SerializeField] TextAsset structureFile;
        [SerializeField] Material lineMaterial;
        [SerializeField] float widthMeters = 0.003f;

        Mesh mesh;
        Material runtimeMaterial;

        public TextAsset StructureFile
        {
            get { return structureFile; }
        }

        public Structure Current { get; private set; }

        public PdbSummary Summary { get; private set; }

        void OnEnable()
        {
            Rebuild();
        }

        void OnDisable()
        {
            var filter = GetComponent<MeshFilter>();
            if (filter != null)
                filter.sharedMesh = null;

            DestroyOwned(mesh);
            DestroyOwned(runtimeMaterial);
            mesh = null;
            runtimeMaterial = null;
        }

        void DestroyOwned(UnityEngine.Object owned)
        {
            if (owned == null)
                return;

            if (Application.isPlaying)
                Destroy(owned);
            else
                DestroyImmediate(owned);
        }

        public bool Load(TextAsset file)
        {
            if (file == null || string.IsNullOrEmpty(file.text))
            {
                Debug.LogError("Wireframe View has no PDB text to load.", this);
                return false;
            }

            Structure structure;
            PdbSummary summary;
            if (!TryRead(file.text, out structure, out summary))
                return false;

            if (structure.Bonds.Count == 0)
            {
                Debug.LogError("The PDB file has no bonds to draw.", this);
                return false;
            }

            structureFile = file;
            ApplyMesh(structure, summary);
            return true;
        }

        void Rebuild()
        {
            var text = LoadText();
            if (string.IsNullOrEmpty(text))
            {
                Debug.LogError("Wireframe View has no PDB text. Assign 5XUW on the 5XUW object.", this);
                return;
            }

            Structure structure;
            PdbSummary summary;
            if (!TryRead(text, out structure, out summary))
                return;

            if (structure.Bonds.Count == 0)
            {
                Debug.LogError("The PDB file has no bonds to draw.", this);
                return;
            }

            ApplyMesh(structure, summary);
        }

        bool TryRead(string text, out Structure structure, out PdbSummary summary)
        {
            structure = null;
            summary = PdbSummary.Empty;
            try
            {
                using (var reader = new StringReader(text))
                    structure = new PdbStructureParser().Parse(reader);
                using (var reader = new StringReader(text))
                    summary = PdbSummaryReader.Read(reader);
            }
            catch (System.Exception exception)
            {
                Debug.LogError("Could not read the PDB file: " + exception.Message, this);
                structure = null;
                summary = PdbSummary.Empty;
                return false;
            }

            return true;
        }

        void ApplyMesh(Structure structure, PdbSummary summary)
        {
            var next = BuildMesh(structure);
            next.hideFlags = HideFlags.HideAndDontSave;
            var previousMesh = mesh;
            var previousMaterial = runtimeMaterial;
            mesh = next;
            GetComponent<MeshFilter>().sharedMesh = mesh;
            Current = structure;
            Summary = summary;

            var material = CreateMaterial();
            if (material == null)
            {
                Debug.LogError("Wireframe material is missing. The molecule mesh was built but cannot be drawn.", this);
                DestroyOwned(previousMesh);
                return;
            }

            material.hideFlags = HideFlags.HideAndDontSave;
            material.SetFloat("_Width", widthMeters);
            GetComponent<MeshRenderer>().sharedMaterial = material;
            runtimeMaterial = material;
            DestroyOwned(previousMesh);
            DestroyOwned(previousMaterial);
        }

        string LoadText()
        {
            if (structureFile != null)
                return structureFile.text;

            var path = Path.Combine(Application.dataPath, "Foldfield", "Samples", "Structures", "5XUW.pdb");
            if (File.Exists(path))
                return File.ReadAllText(path);

            return null;
        }

        Material CreateMaterial()
        {
            if (lineMaterial != null)
                return new Material(lineMaterial);

            var shader = Shader.Find("Foldfield/Wireframe");
            if (shader == null)
                return null;

            return new Material(shader);
        }

        Mesh BuildMesh(Structure structure)
        {
            var atoms = structure.Atoms;
            var bonds = structure.Bonds;
            var used = new bool[atoms.Count];
            for (var i = 0; i < bonds.Count; i++)
            {
                used[bonds[i].FirstAtomIndex] = true;
                used[bonds[i].SecondAtomIndex] = true;
            }

            var centroid = Vector3.zero;
            var usedCount = 0;
            for (var i = 0; i < atoms.Count; i++)
            {
                if (!used[i])
                    continue;

                centroid += ToUnity(atoms[i].Position);
                usedCount++;
            }

            if (usedCount > 0)
                centroid /= usedCount;

            var vertexCount = bonds.Count * 4;
            var vertices = new Vector3[vertexCount];
            var colors = new Color[vertexCount];
            var otherEnds = new List<Vector3>(vertexCount);
            var sides = new List<Vector2>(vertexCount);
            var indices = new int[bonds.Count * 6];

            for (var i = 0; i < bonds.Count; i++)
            {
                var bond = bonds[i];
                var start = (ToUnity(atoms[bond.FirstAtomIndex].Position) - centroid) * MetersPerAngstrom;
                var end = (ToUnity(atoms[bond.SecondAtomIndex].Position) - centroid) * MetersPerAngstrom;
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

        static Vector3 ToUnity(Coordinates position)
        {
            // PDB coordinates are right-handed. Unity is left-handed, so X is flipped.
            return new Vector3(-position.X, position.Y, position.Z);
        }

        static Color ColorForElement(string element)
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
