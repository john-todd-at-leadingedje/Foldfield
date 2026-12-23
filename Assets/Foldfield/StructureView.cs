using System.IO;
using Foldfield.Structures;
using UnityEngine;

namespace Foldfield
{
    /// <summary>
    /// Reads a PDB text asset and draws the chain, cofactors, and solvent.
    /// Startup is ribbon for the chain, surface for cofactors, and hidden solvent.
    /// The chosen displays stay when a different molecule is loaded.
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
        [SerializeField] RepresentationMode chainRepresentation = RepresentationMode.SecondaryStructure;
        [SerializeField] RepresentationMode cofactorRepresentation = RepresentationMode.Surface;
        [SerializeField] RepresentationMode solventRepresentation = RepresentationMode.Hidden;

        readonly PartView[] parts = new PartView[3];

        public TextAsset StructureFile
        {
            get { return structureFile; }
        }

        public Structure Current { get; private set; }

        public PdbSummary Summary { get; private set; }

        public RepresentationMode ChainRepresentation
        {
            get { return chainRepresentation; }
        }

        public RepresentationMode CofactorRepresentation
        {
            get { return cofactorRepresentation; }
        }

        public RepresentationMode SolventRepresentation
        {
            get { return solventRepresentation; }
        }

        public RepresentationMode Representation
        {
            get { return chainRepresentation; }
        }

        void Awake()
        {
            Rebuild();
        }

        void OnEnable()
        {
            if (Current == null || parts[0] == null)
                Rebuild();
        }

        void OnDisable()
        {
            var filter = GetComponent<MeshFilter>();
            if (filter != null)
                filter.sharedMesh = null;

            ReleasePartMeshes();
            Current = null;
            Summary = null;
        }

        void OnDestroy()
        {
            ReleasePartMeshes();
            DestroyPartRoots();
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
            ApplyMeshes(structure, summary);
            return true;
        }

        public RepresentationMode RepresentationOf(StructurePart part)
        {
            switch (part)
            {
                case StructurePart.Cofactor:
                    return cofactorRepresentation;
                case StructurePart.Solvent:
                    return solventRepresentation;
                default:
                    return chainRepresentation;
            }
        }

        public void SetRepresentation(RepresentationMode mode)
        {
            SetPartRepresentation(StructurePart.Chain, mode);
        }

        public void SetPartRepresentation(StructurePart part, RepresentationMode mode)
        {
            mode = Clamp(part, mode);
            switch (part)
            {
                case StructurePart.Cofactor:
                    cofactorRepresentation = mode;
                    break;
                case StructurePart.Solvent:
                    solventRepresentation = mode;
                    break;
                default:
                    chainRepresentation = mode;
                    break;
            }

            if (Current != null)
                ApplyMeshes(Current, Summary);
            else
                Rebuild();
        }

        public Mesh MeshOf(StructurePart part)
        {
            var view = parts[(int)part];
            return view != null && view.Filter != null ? view.Filter.sharedMesh : null;
        }

        public bool TryVisibleBounds(out Bounds bounds)
        {
            bounds = new Bounds();
            var found = false;
            for (var i = 0; i < parts.Length; i++)
            {
                var view = parts[i];
                if (view == null || view.Filter == null || view.Filter.sharedMesh == null)
                    continue;
                if (!view.Root.activeSelf || view.Filter.sharedMesh.vertexCount == 0)
                    continue;

                EncapsulatePart(view.Root.transform, view.Filter.sharedMesh.bounds, ref bounds, ref found);
            }

            return found;
        }

        public Material VisibleMaterial()
        {
            for (var i = 0; i < parts.Length; i++)
            {
                var view = parts[i];
                if (view == null || view.Renderer == null || !view.Root.activeSelf)
                    continue;
                if (view.Renderer.sharedMaterial != null)
                    return view.Renderer.sharedMaterial;
            }

            var renderer = GetComponent<MeshRenderer>();
            return renderer != null ? renderer.sharedMaterial : null;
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

            ApplyMeshes(structure, summary);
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

        void ApplyMeshes(Structure structure, PdbSummary summary)
        {
            var centroid = StructureSpace.Centroid(structure);
            HideRootRenderer();
            ApplyPart(StructurePart.Chain, chainRepresentation, structure, centroid);
            ApplyPart(StructurePart.Cofactor, cofactorRepresentation, structure, centroid);
            ApplyPart(StructurePart.Solvent, solventRepresentation, structure, centroid);
            Current = structure;
            Summary = summary;
        }

        void ApplyPart(StructurePart part, RepresentationMode mode, Structure structure, Vector3 centroid)
        {
            var view = EnsurePart(part);
            DestroyOwned(view.Mesh);
            DestroyOwned(view.Material);
            view.Mesh = null;
            view.Material = null;
            view.Filter.sharedMesh = null;
            view.Renderer.sharedMaterial = null;

            if (mode == RepresentationMode.Hidden)
            {
                view.Root.SetActive(false);
                return;
            }

            Mesh next;
            switch (mode)
            {
                case RepresentationMode.Surface:
                    next = SurfaceMesh.Build(structure, centroid, part);
                    break;
                case RepresentationMode.SecondaryStructure:
                    next = CartoonMesh.Build(structure, centroid);
                    if (part == StructurePart.Chain && !structure.HasSecondaryStructure)
                        Debug.Log("This PDB file has no HELIX or SHEET records. The cartoon shows the backbone as coil.", this);
                    break;
                default:
                    next = WireframeMesh.Build(structure, centroid, widthMeters, part);
                    break;
            }

            next.hideFlags = HideFlags.HideAndDontSave;
            view.Mesh = next;
            view.Filter.sharedMesh = next;

            var material = CreateMaterial(mode);
            if (material == null)
            {
                Debug.LogError("The molecule material is missing. The mesh was built but cannot be drawn.", this);
                view.Root.SetActive(false);
                return;
            }

            material.hideFlags = HideFlags.HideAndDontSave;
            if (mode == RepresentationMode.Wireframe)
                material.SetFloat("_Width", widthMeters);

            view.Material = material;
            view.Renderer.sharedMaterial = material;
            view.Root.SetActive(next.vertexCount > 0);
        }

        PartView EnsurePart(StructurePart part)
        {
            var index = (int)part;
            if (parts[index] != null && parts[index].Root != null)
                return parts[index];

            var name = StructureParts.Label(part);
            var existing = transform.Find(name);
            GameObject root;
            if (existing != null)
            {
                root = existing.gameObject;
            }
            else
            {
                root = new GameObject(name);
                root.transform.SetParent(transform, false);
                root.hideFlags = HideFlags.DontSave;
            }

            var filter = root.GetComponent<MeshFilter>();
            if (filter == null)
                filter = root.AddComponent<MeshFilter>();

            var renderer = root.GetComponent<MeshRenderer>();
            if (renderer == null)
                renderer = root.AddComponent<MeshRenderer>();

            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;

            var view = new PartView
            {
                Root = root,
                Filter = filter,
                Renderer = renderer
            };
            parts[index] = view;
            return view;
        }

        void HideRootRenderer()
        {
            var filter = GetComponent<MeshFilter>();
            if (filter != null)
                filter.sharedMesh = null;

            var renderer = GetComponent<MeshRenderer>();
            if (renderer != null)
                renderer.enabled = false;
        }

        void ReleasePartMeshes()
        {
            for (var i = 0; i < parts.Length; i++)
            {
                var view = parts[i];
                if (view == null)
                    continue;

                if (view.Filter != null)
                    view.Filter.sharedMesh = null;
                if (view.Renderer != null)
                    view.Renderer.sharedMaterial = null;
                if (view.Root != null)
                    view.Root.SetActive(false);

                DestroyOwned(view.Mesh);
                DestroyOwned(view.Material);
                view.Mesh = null;
                view.Material = null;
            }
        }

        void DestroyPartRoots()
        {
            for (var i = 0; i < parts.Length; i++)
            {
                var view = parts[i];
                if (view != null && view.Root != null)
                    DestroyOwned(view.Root);

                parts[i] = null;
            }
        }

        void EncapsulatePart(Transform part, Bounds meshBounds, ref Bounds bounds, ref bool found)
        {
            var extents = meshBounds.extents;
            for (var x = -1; x <= 1; x += 2)
            {
                for (var y = -1; y <= 1; y += 2)
                {
                    for (var z = -1; z <= 1; z += 2)
                    {
                        var corner = meshBounds.center + Vector3.Scale(extents, new Vector3(x, y, z));
                        var local = transform.InverseTransformPoint(part.TransformPoint(corner));
                        if (!found)
                        {
                            bounds = new Bounds(local, Vector3.zero);
                            found = true;
                        }
                        else
                            bounds.Encapsulate(local);
                    }
                }
            }
        }

        string LoadText()
        {
            if (structureFile != null)
                return structureFile.text;

            structureFile = StructureCatalog.First();
            return structureFile != null ? structureFile.text : null;
        }

        Material CreateMaterial(RepresentationMode mode)
        {
            if (mode == RepresentationMode.Wireframe)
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

        static RepresentationMode Clamp(StructurePart part, RepresentationMode mode)
        {
            if (part != StructurePart.Chain && mode == RepresentationMode.SecondaryStructure)
                return RepresentationMode.Wireframe;

            return mode;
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

        sealed class PartView
        {
            public GameObject Root;
            public MeshFilter Filter;
            public MeshRenderer Renderer;
            public Mesh Mesh;
            public Material Material;
        }
    }
}
