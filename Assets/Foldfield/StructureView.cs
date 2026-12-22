using System.IO;
using Foldfield.Structures;
using UnityEngine;

namespace Foldfield
{
    /// <summary>
    /// Reads a PDB text asset and draws the current representation.
    /// Startup is wireframe. Surface and secondary structure stay selected
    /// when a different molecule is loaded.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(MeshFilter))]
    [RequireComponent(typeof(MeshRenderer))]
    [AddComponentMenu("Foldfield/Structure View")]
    [ExecuteAlways]
    [DefaultExecutionOrder(-200)]
    public sealed class StructureView : MonoBehaviour
    {
        public const string SampleFolder = StructureCatalog.AssetFolder;

        [SerializeField] TextAsset structureFile;
        [SerializeField] Material lineMaterial;
        [SerializeField] Material solidMaterial;
        [SerializeField] float widthMeters = 0.003f;
        [SerializeField] RepresentationMode representation = RepresentationMode.Wireframe;

        Mesh mesh;
        Material runtimeMaterial;

        public TextAsset StructureFile
        {
            get { return structureFile; }
        }

        public Structure Current { get; private set; }

        public PdbSummary Summary { get; private set; }

        public RepresentationMode Representation
        {
            get { return representation; }
        }

        void Awake()
        {
            Rebuild();
        }

        void OnEnable()
        {
            if (mesh == null)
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

        public bool Load(TextAsset file)
        {
            if (file == null || string.IsNullOrEmpty(file.text))
            {
                Debug.LogError("Structure View has no PDB text to load.", this);
                return false;
            }

            Structure structure;
            PdbSummary summary;
            if (!TryRead(file.text, out structure, out summary))
                return false;

            if (structure.Atoms.Count == 0)
            {
                Debug.LogError("The PDB file has no atoms to draw.", this);
                return false;
            }

            structureFile = file;
            ApplyMesh(structure, summary);
            return true;
        }

        public void SetRepresentation(RepresentationMode mode)
        {
            representation = mode;
            if (Current != null)
                ApplyMesh(Current, Summary);
            else
                Rebuild();
        }

        void Rebuild()
        {
            var text = LoadText();
            if (string.IsNullOrEmpty(text))
            {
                Debug.LogError("Structure View has no PDB text. Add a .pdb file to the Structures folder.", this);
                return;
            }

            Structure structure;
            PdbSummary summary;
            if (!TryRead(text, out structure, out summary))
                return;

            if (structure.Atoms.Count == 0)
            {
                Debug.LogError("The PDB file has no atoms to draw.", this);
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
            var centroid = StructureSpace.Centroid(structure);
            Mesh next;
            switch (representation)
            {
                case RepresentationMode.Surface:
                    next = SurfaceMesh.Build(structure, centroid);
                    break;
                case RepresentationMode.SecondaryStructure:
                    next = CartoonMesh.Build(structure, centroid);
                    if (!structure.HasSecondaryStructure)
                        Debug.Log("This PDB file has no HELIX or SHEET records. The cartoon shows the backbone as coil.", this);
                    break;
                default:
                    next = WireframeMesh.Build(structure, centroid, widthMeters);
                    break;
            }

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
                Debug.LogError("The molecule material is missing. The mesh was built but cannot be drawn.", this);
                DestroyOwned(previousMesh);
                return;
            }

            material.hideFlags = HideFlags.HideAndDontSave;
            if (representation == RepresentationMode.Wireframe)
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

            structureFile = StructureCatalog.First();
            return structureFile != null ? structureFile.text : null;
        }

        Material CreateMaterial()
        {
            if (representation == RepresentationMode.Wireframe)
            {
                if (lineMaterial != null)
                    return new Material(lineMaterial);

                var wire = Shader.Find("Foldfield/Wireframe");
                return wire != null ? new Material(wire) : null;
            }

            if (solidMaterial != null)
                return new Material(solidMaterial);

            var solid = Shader.Find("Foldfield/Solid");
            return solid != null ? new Material(solid) : null;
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
    }
}
