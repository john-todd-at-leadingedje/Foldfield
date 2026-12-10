using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.XR;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Readers;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace Foldfield
{
    /// <summary>
    /// Lets a controller take hold of the wireframe.
    /// The grip button grabs it, turning the controller rotates it, and the thumbstick scales it.
    /// The ray uses the controller pointer pose, which points out the front of the controller.
    /// </summary>
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(-100)]
    [AddComponentMenu("Foldfield/Structure Grab")]
    public sealed class StructureGrab : MonoBehaviour
    {
        const float ThumbstickDeadZone = 0.2f;
        const float RayLength = 8f;

        [SerializeField] Material rayMaterial;
        [SerializeField] float zoomSpeed = 0.8f;
        [SerializeField] float minimumScale = 0.2f;
        [SerializeField] float maximumScale = 8f;

        ControllerGrip[] m_Grips;
        XRGrabInteractable m_Grab;
        Transform m_TrackingSpace;
        BoxCollider m_Box;
        BoundsEdges m_Edges;

        void Start()
        {
            if (!PrepareTarget())
                return;

            var rig = FindAnyObjectByType<OVRCameraRig>();
            if (rig == null || rig.trackingSpace == null)
            {
                Debug.LogError("Structure Grab could not find the camera rig.", this);
                return;
            }

            m_TrackingSpace = rig.trackingSpace;
            EnsureInteractionManager();
            m_Grips = new[]
            {
                CreateRay("Left", "<XRController>{LeftHand}", OVRInput.Controller.LTouch),
                CreateRay("Right", "<XRController>{RightHand}", OVRInput.Controller.RTouch)
            };
        }

        void Update()
        {
            FollowControllers();
        }

        void LateUpdate()
        {
            FollowControllers();
            ApplyZoom();
            ProbeBounds();
        }

        void OnDestroy()
        {
            if (m_Grips != null)
            {
                for (var i = 0; i < m_Grips.Length; i++)
                    m_Grips[i].Dispose();
            }

            if (m_Edges != null)
                m_Edges.Dispose();
        }

        void FollowControllers()
        {
            if (m_Grips == null || m_TrackingSpace == null)
                return;

            for (var i = 0; i < m_Grips.Length; i++)
                m_Grips[i].Follow(m_TrackingSpace);
        }

        void ApplyZoom()
        {
            if (m_Grab == null || !m_Grab.isSelected)
                return;

            var grip = m_Grab.interactorsSelecting[0].transform.GetComponent<ControllerGrip>();
            if (grip == null)
                return;

            var stick = grip.Thumbstick.y;
            if (Mathf.Abs(stick) < ThumbstickDeadZone)
                return;

            var scale = transform.localScale.x * (1f + stick * zoomSpeed * Time.deltaTime);
            scale = Mathf.Clamp(scale, minimumScale, maximumScale);
            transform.localScale = new Vector3(scale, scale, scale);
        }

        void ProbeBounds()
        {
            if (m_Edges == null || m_Grips == null || m_Box == null)
                return;

            var touching = false;
            var clicked = false;
            for (var i = 0; i < m_Grips.Length; i++)
            {
                var grip = m_Grips[i];
                if (!grip.IsTracked)
                {
                    grip.SetLineLength(RayLength);
                    continue;
                }

                var ray = new Ray(grip.transform.position, grip.transform.forward);
                if (m_Box.Raycast(ray, out var raycastHit, RayLength))
                {
                    touching = true;
                    grip.SetLineLength(raycastHit.distance);
                    if (grip.TriggerPressed || grip.GripPressed)
                        clicked = true;
                }
                else
                {
                    grip.SetLineLength(RayLength);
                }
            }

            if (clicked)
                m_Edges.SetColor(new Color(1f, 0f, 0.85f));
            else if (touching)
                m_Edges.SetColor(new Color(1f, 0.85f, 0.05f));
            else
                m_Edges.SetColor(new Color(0.05f, 1f, 0.25f));
        }

        bool PrepareTarget()
        {
            var filter = GetComponent<MeshFilter>();
            if (filter == null || filter.sharedMesh == null)
            {
                Debug.LogError("Structure Grab needs the wireframe mesh before it can be held.", this);
                return false;
            }

            var bounds = filter.sharedMesh.bounds;
            bounds.Expand(0.05f);

            m_Box = gameObject.AddComponent<BoxCollider>();
            m_Box.center = bounds.center;
            m_Box.size = bounds.size;
            m_Edges = BoundsEdges.Create(transform, m_Box, GetComponent<MeshRenderer>().sharedMaterial);
            Debug.Log(
                "Structure bounds cage is "
                + m_Box.size.x.ToString("F2") + " by "
                + m_Box.size.y.ToString("F2") + " by "
                + m_Box.size.z.ToString("F2") + " meters.",
                this);

            var body = gameObject.AddComponent<Rigidbody>();
            body.isKinematic = true;
            body.useGravity = false;

            m_Grab = gameObject.AddComponent<XRGrabInteractable>();
            m_Grab.movementType = XRBaseInteractable.MovementType.Instantaneous;
            m_Grab.trackPosition = false;
            m_Grab.trackRotation = true;
            m_Grab.trackScale = false;
            m_Grab.throwOnDetach = false;
            m_Grab.forceGravityOnDetach = false;
            m_Grab.useDynamicAttach = true;
            return true;
        }

        static void EnsureInteractionManager()
        {
            if (FindAnyObjectByType<XRInteractionManager>() != null)
                return;

            var managerObject = new GameObject("Interaction Manager");
            managerObject.AddComponent<XRInteractionManager>();
        }

        ControllerGrip CreateRay(string handName, string pathPrefix, OVRInput.Controller controller)
        {
            var rayObject = new GameObject(handName + " Ray");
            rayObject.transform.SetParent(m_TrackingSpace, false);

            var ray = rayObject.AddComponent<XRRayInteractor>();
            ray.selectInput.inputSourceMode = XRInputButtonReader.InputSourceMode.ManualValue;
            ray.maxRaycastDistance = RayLength;
            ray.lineType = XRRayInteractor.LineType.StraightLine;
            ray.enableUIInteraction = false;
            ray.manipulateAttachTransform = false;
            ray.raycastTriggerInteraction = QueryTriggerInteraction.Collide;
            ray.rayOriginTransform = rayObject.transform;

            var line = rayObject.AddComponent<LineRenderer>();
            line.useWorldSpace = false;
            line.positionCount = 2;
            line.SetPosition(0, Vector3.zero);
            line.SetPosition(1, new Vector3(0f, 0f, RayLength));
            line.startWidth = 0.004f;
            line.endWidth = 0.004f;
            line.numCapVertices = 0;
            line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            line.receiveShadows = false;
            line.startColor = Color.white;
            line.endColor = Color.white;
            if (rayMaterial != null)
                line.sharedMaterial = rayMaterial;
            else
                Debug.LogError("Structure Grab has no ray material, so the pointer line cannot be drawn.", this);

            var grip = rayObject.AddComponent<ControllerGrip>();
            grip.controller = controller;
            grip.ray = ray;
            grip.line = line;
            grip.Bind(pathPrefix);
            return grip;
        }
    }

    public sealed class ControllerGrip : MonoBehaviour
    {
        public OVRInput.Controller controller;
        public XRRayInteractor ray;
        public LineRenderer line;

        InputAction m_Pointer;
        InputAction m_Grip;
        InputAction m_Trigger;
        InputAction m_Stick;

        public bool IsTracked { get; private set; }

        public Vector2 Thumbstick
        {
            get
            {
                if (m_Stick != null && m_Stick.controls.Count > 0)
                    return m_Stick.ReadValue<Vector2>();

                return OVRInput.Get(OVRInput.Axis2D.PrimaryThumbstick, controller);
            }
        }

        public void Bind(string pathPrefix)
        {
            m_Pointer = new InputAction(type: InputActionType.Value, expectedControlType: "Pose");
            m_Pointer.AddBinding(pathPrefix + "/pointer");
            m_Pointer.Enable();

            m_Grip = new InputAction(type: InputActionType.Value);
            m_Grip.AddBinding(pathPrefix + "/grip");
            m_Grip.Enable();

            m_Trigger = new InputAction(type: InputActionType.Value);
            m_Trigger.AddBinding(pathPrefix + "/trigger");
            m_Trigger.Enable();

            m_Stick = new InputAction(type: InputActionType.Value, expectedControlType: "Vector2");
            m_Stick.AddBinding(pathPrefix + "/thumbstick");
            m_Stick.Enable();
        }

        public void Follow(Transform trackingSpace)
        {
            IsTracked = false;
            if (m_Pointer != null && m_Pointer.controls.Count > 0)
            {
                var pose = m_Pointer.ReadValue<PoseState>();
                IsTracked = pose.isTracked || (int)pose.trackingState != 0;
                if (IsTracked)
                {
                    if (transform.parent != trackingSpace)
                        transform.SetParent(trackingSpace, false);

                    transform.localPosition = pose.position;
                    transform.localRotation = pose.rotation;
                }
            }

            if (line != null)
                line.enabled = IsTracked;

            if (ray == null)
                return;

            ray.enabled = IsTracked;
            if (!IsTracked)
                return;

            var pressed = GripPressed;
            ray.selectInput.QueueManualState(pressed, pressed ? 1f : 0f);
        }

        public bool GripPressed
        {
            get { return ButtonPressed(m_Grip, OVRInput.Button.PrimaryHandTrigger); }
        }

        public bool TriggerPressed
        {
            get { return ButtonPressed(m_Trigger, OVRInput.Button.PrimaryIndexTrigger); }
        }

        public void SetLineLength(float length)
        {
            if (line != null)
                line.SetPosition(1, new Vector3(0f, 0f, length));
        }

        bool ButtonPressed(InputAction action, OVRInput.Button button)
        {
            var amount = 0f;
            if (action != null && action.controls.Count > 0)
                amount = action.ReadValue<float>();

            return amount >= GripPressedAmount || OVRInput.Get(button, controller);
        }

        public void Dispose()
        {
            if (m_Pointer != null)
                m_Pointer.Dispose();
            if (m_Grip != null)
                m_Grip.Dispose();
            if (m_Trigger != null)
                m_Trigger.Dispose();
            if (m_Stick != null)
                m_Stick.Dispose();
        }

        const float GripPressedAmount = 0.55f;
    }

    /// <summary>
    /// Draws the grab box with the same ribbons as the molecule.
    /// Green is the box at rest, yellow means the ray is touching it, and magenta means a click or grip while touching.
    /// </summary>
    sealed class BoundsEdges
    {
        const float WidthMeters = 0.02f;
        const int EdgeCount = 12;

        static readonly int[] CornerA = { 0, 1, 2, 3, 4, 5, 6, 7, 0, 1, 2, 3 };
        static readonly int[] CornerB = { 1, 2, 3, 0, 5, 6, 7, 4, 4, 5, 6, 7 };

        readonly Mesh m_Mesh;
        readonly Material m_Material;
        readonly Color[] m_Colors;
        Color m_Color;

        BoundsEdges(Mesh mesh, Material material, Color[] colors)
        {
            m_Mesh = mesh;
            m_Material = material;
            m_Colors = colors;
        }

        public static BoundsEdges Create(Transform parent, BoxCollider box, Material moleculeMaterial)
        {
            var center = box.center;
            var half = box.size * 0.5f;
            var corners = new[]
            {
                center + new Vector3(-half.x, -half.y, -half.z),
                center + new Vector3(half.x, -half.y, -half.z),
                center + new Vector3(half.x, -half.y, half.z),
                center + new Vector3(-half.x, -half.y, half.z),
                center + new Vector3(-half.x, half.y, -half.z),
                center + new Vector3(half.x, half.y, -half.z),
                center + new Vector3(half.x, half.y, half.z),
                center + new Vector3(-half.x, half.y, half.z)
            };

            var vertexCount = EdgeCount * 4;
            var vertices = new Vector3[vertexCount];
            var otherEnds = new Vector3[vertexCount];
            var sides = new Vector2[vertexCount];
            var colors = new Color[vertexCount];
            var indices = new int[EdgeCount * 6];
            var color = new Color(0.05f, 1f, 0.25f);

            for (var i = 0; i < EdgeCount; i++)
            {
                var start = corners[CornerA[i]];
                var end = corners[CornerB[i]];
                var vertex = i * 4;
                vertices[vertex] = start;
                vertices[vertex + 1] = start;
                vertices[vertex + 2] = end;
                vertices[vertex + 3] = end;
                otherEnds[vertex] = end;
                otherEnds[vertex + 1] = end;
                otherEnds[vertex + 2] = start;
                otherEnds[vertex + 3] = start;
                sides[vertex] = new Vector2(-1f, 0f);
                sides[vertex + 1] = new Vector2(1f, 0f);
                sides[vertex + 2] = new Vector2(-1f, 0f);
                sides[vertex + 3] = new Vector2(1f, 0f);

                var index = i * 6;
                indices[index] = vertex;
                indices[index + 1] = vertex + 1;
                indices[index + 2] = vertex + 3;
                indices[index + 3] = vertex;
                indices[index + 4] = vertex + 3;
                indices[index + 5] = vertex + 2;
            }

            for (var i = 0; i < colors.Length; i++)
                colors[i] = color;

            var mesh = new Mesh();
            mesh.name = "Bounds Cage";
            mesh.hideFlags = HideFlags.HideAndDontSave;
            mesh.vertices = vertices;
            mesh.colors = colors;
            mesh.SetUVs(0, otherEnds);
            mesh.SetUVs(1, sides);
            mesh.SetIndices(indices, MeshTopology.Triangles, 0);
            var meshBounds = new Bounds(box.center, box.size);
            meshBounds.Expand(WidthMeters * 2f);
            mesh.bounds = meshBounds;

            var material = CreateMaterial(moleculeMaterial);

            var cage = new GameObject("Bounds Cage");
            cage.transform.SetParent(parent, false);
            cage.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = cage.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;

            return new BoundsEdges(mesh, material, colors) { m_Color = color };
        }

        public void SetColor(Color color)
        {
            if (m_Color == color)
                return;

            m_Color = color;
            for (var i = 0; i < m_Colors.Length; i++)
                m_Colors[i] = color;

            m_Mesh.colors = m_Colors;
        }

        public void Dispose()
        {
            if (m_Mesh != null)
                UnityEngine.Object.Destroy(m_Mesh);
            if (m_Material != null)
                UnityEngine.Object.Destroy(m_Material);
        }

        static Material CreateMaterial(Material moleculeMaterial)
        {
            Material material = null;
            if (moleculeMaterial != null)
                material = new Material(moleculeMaterial);
            else
            {
                var shader = Shader.Find("Foldfield/Wireframe");
                if (shader != null)
                    material = new Material(shader);
            }

            if (material == null)
            {
                Debug.LogError("Structure Grab could not create a material for the bounds cage.");
                return null;
            }

            material.hideFlags = HideFlags.HideAndDontSave;
            material.SetFloat("_Width", WidthMeters);
            return material;
        }
    }
}
