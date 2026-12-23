using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.InputSystem.XR;

namespace Foldfield
{
    /// <summary>
    /// Pose for the structure root.
    /// A grip while the ray touches the box takes that hand.
    /// One hand slides the root with the controller. With both hands held,
    /// the distance between the controllers scales the root and the line between them rotates it.
    /// The headset stays outside the box. Both thumbstick clicks restore the launch pose.
    /// </summary>
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(-100)]
    [AddComponentMenu("Foldfield/Structure Grab")]
    public sealed class StructureGrab : MonoBehaviour
    {
        const float RayLength = 8f;
        const float HeadsetMargin = 0.25f;

        [SerializeField] Material rayMaterial;
        [SerializeField] float translateSpeed = 2.5f;
        [SerializeField] float minimumScale = 0.2f;
        [SerializeField] float maximumScale = 8f;

        ControllerGrip[] m_Grips;
        MoleculeMenu m_Menu;
        Transform m_TrackingSpace;
        Transform m_Headset;
        BoxCollider m_Box;
        BoundsEdges m_Edges;

        Vector3 m_HomePosition;
        Quaternion m_HomeRotation;
        Vector3 m_HomeScale;
        bool m_ResetWasDown;
        bool m_LoggedMissingMesh;

        bool m_HasBaseline;
        float m_BaselineDistance;
        float m_BaselineScale;
        Quaternion m_BaselineFrame;
        Quaternion m_BaselineRotation;

        ControllerGrip m_TranslateHand;
        bool m_HasTranslateBaseline;
        Vector3 m_TranslateHandOrigin;
        Vector3 m_TranslateStructureOrigin;

        void Start()
        {
            m_Menu = GetComponent<MoleculeMenu>();
            m_HomePosition = transform.position;
            m_HomeRotation = transform.rotation;
            m_HomeScale = transform.localScale;

            PrepareTarget();

            var rig = FindAnyObjectByType<OVRCameraRig>();
            if (rig == null || rig.trackingSpace == null)
            {
                Debug.LogError("Structure Grab could not find the camera rig.", this);
                return;
            }

            m_TrackingSpace = rig.trackingSpace;
            m_Headset = rig.centerEyeAnchor;
            if (m_Headset == null)
                Debug.LogError("Structure Grab could not find the headset.", this);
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
            if (m_Box == null || m_Edges == null)
                PrepareTarget();

            FollowControllers();
            UpdateHands();
            ApplyPose();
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

        void UpdateHands()
        {
            if (m_Grips == null || m_Box == null)
                return;

            Physics.SyncTransforms();

            if (m_Menu != null && m_Menu.IsOpen)
                m_Menu.BeginRayFrame();

            var touching = false;
            var clicked = false;
            for (var i = 0; i < m_Grips.Length; i++)
            {
                var grip = m_Grips[i];
                if (!grip.IsTracked)
                {
                    grip.SetAim(RayLength, Color.white);
                    continue;
                }

                var ray = new Ray(grip.transform.position, grip.transform.forward);
                var boxDistance = RayLength;
                var hit = m_Box.Raycast(ray, out var raycastHit, RayLength);
                if (hit)
                    boxDistance = raycastHit.distance;
                else if (m_Box.bounds.Contains(grip.transform.position))
                {
                    hit = true;
                    boxDistance = 0.05f;
                }

                if (m_Menu != null && m_Menu.ClaimRay(ray, boxDistance, out var menuDistance, out var onRow))
                {
                    // Display changes leave the menu open. Grip rays that land
                    // on the hold box and miss the rows still take the structure.
                    if (onRow || !hit)
                    {
                        grip.SetAim(menuDistance, onRow ? new Color(0.45f, 0.75f, 1f) : Color.white);
                        grip.CancelHold();
                        continue;
                    }
                }

                grip.SetAim(hit ? boxDistance : RayLength, Color.white);
                if (hit)
                {
                    touching = true;
                    if (grip.TriggerPressed || grip.GripPressed)
                        clicked = true;
                }

                grip.UpdateHold(hit);
            }

            if (m_Edges == null)
                return;

            if (clicked)
                m_Edges.SetColor(new Color(1f, 0f, 0.85f));
            else if (touching)
                m_Edges.SetColor(new Color(1f, 0.85f, 0.05f));
            else
                m_Edges.SetColor(new Color(0.05f, 1f, 0.25f));
        }

        void ApplyPose()
        {
            if (m_Grips == null)
                return;

            if (ResetClicked())
            {
                if (m_Menu == null || !m_Menu.IsOpen)
                {
                    ResetPose();
                    KeepHeadsetOutside();
                }

                return;
            }

            var posed = false;
            if (HeldCount() >= 2)
            {
                ClearTranslate();
                posed = ApplyTwoHandPose();
            }
            else
            {
                m_HasBaseline = false;
                posed = ApplyTranslate();
            }

            if (posed && KeepHeadsetOutside() && m_TranslateHand != null)
            {
                var moved = (m_TranslateHand.transform.position - m_TranslateHandOrigin) * translateSpeed;
                m_TranslateStructureOrigin = transform.position - moved;
            }
        }

        bool ResetClicked()
        {
            var down = m_Grips[0].ThumbstickClicked && m_Grips[1].ThumbstickClicked;
            var started = down && !m_ResetWasDown;
            m_ResetWasDown = down;
            return started;
        }

        public void RefreshBounds()
        {
            var previous = m_Edges;
            m_Edges = null;
            if (!PrepareTarget() && previous != null)
            {
                m_Edges = previous;
                return;
            }

            if (previous != null)
                previous.Dispose();
        }

        public void ResetToHome()
        {
            ReleaseHolds();
            ResetPose();
        }

        void ResetPose()
        {
            ClearTranslate();
            m_HasBaseline = false;
            transform.position = m_HomePosition;
            transform.rotation = m_HomeRotation;
            transform.localScale = m_HomeScale;
        }

        void ReleaseHolds()
        {
            if (m_Grips == null)
                return;

            for (var i = 0; i < m_Grips.Length; i++)
                m_Grips[i].CancelHold();
        }

        bool ApplyTranslate()
        {
            var hand = SoleHeldHand();
            if (hand == null)
            {
                ClearTranslate();
                return false;
            }

            if (m_TranslateHand != hand)
            {
                if (!hand.HoldStartedThisFrame)
                {
                    ClearTranslate();
                    return false;
                }

                m_TranslateHand = hand;
                m_HasTranslateBaseline = false;
            }

            if (!hand.IsTracked)
            {
                m_HasTranslateBaseline = false;
                return false;
            }

            if (!m_HasTranslateBaseline)
            {
                m_TranslateHandOrigin = hand.transform.position;
                m_TranslateStructureOrigin = transform.position;
                m_HasTranslateBaseline = true;
            }
            else
            {
                var moved = (hand.transform.position - m_TranslateHandOrigin) * translateSpeed;
                transform.position = m_TranslateStructureOrigin + moved;
            }

            return true;
        }

        void ClearTranslate()
        {
            m_TranslateHand = null;
            m_HasTranslateBaseline = false;
        }

        int HeldCount()
        {
            var count = 0;
            for (var i = 0; i < m_Grips.Length; i++)
            {
                if (m_Grips[i].IsHolding)
                    count++;
            }

            return count;
        }

        ControllerGrip SoleHeldHand()
        {
            ControllerGrip hand = null;
            for (var i = 0; i < m_Grips.Length; i++)
            {
                if (!m_Grips[i].IsHolding)
                    continue;

                if (hand != null)
                    return null;

                hand = m_Grips[i];
            }

            return hand;
        }

        bool ApplyTwoHandPose()
        {
            if (!BothHandsReady())
            {
                m_HasBaseline = false;
                return false;
            }

            var left = m_Grips[0].transform;
            var right = m_Grips[1].transform;
            var between = right.position - left.position;
            var distance = between.magnitude;

            if (!m_HasBaseline)
            {
                if (!TryHandFrame(left, right, between, out var startFrame))
                    return false;

                m_BaselineDistance = distance;
                m_BaselineFrame = startFrame;
                m_BaselineRotation = transform.rotation;
                m_BaselineScale = transform.localScale.x;
                m_HasBaseline = true;
            }

            var scale = TwoHandPose.Scale(m_BaselineScale, m_BaselineDistance, distance, minimumScale, maximumScale);
            transform.localScale = new Vector3(scale, scale, scale);

            if (!TryHandFrame(left, right, between, out var frame))
                return true;

            transform.rotation = TwoHandPose.Rotate(m_BaselineFrame, frame, m_BaselineRotation);
            return true;
        }

        internal ControllerGrip[] GripsForTests
        {
            get { return m_Grips; }
        }

        internal bool ApplyTwoHandPoseForTests()
        {
            return ApplyTwoHandPose();
        }

        bool BothHandsReady()
        {
            return m_Grips != null
                && m_Grips.Length >= 2
                && m_Grips[0].IsHolding
                && m_Grips[0].IsTracked
                && m_Grips[1].IsHolding
                && m_Grips[1].IsTracked;
        }

        static bool TryHandFrame(Transform left, Transform right, Vector3 between, out Quaternion frame)
        {
            return TwoHandPose.TryFrame(left.up, right.up, between, out frame);
        }

        bool KeepHeadsetOutside()
        {
            if (m_Box == null || m_Headset == null)
                return false;

            var scale = Mathf.Abs(transform.localScale.x);
            if (scale < 0.00001f)
                return false;

            var delta = transform.InverseTransformPoint(m_Headset.position) - m_Box.center;
            var margin = HeadsetMargin / scale;
            var half = m_Box.size * 0.5f + new Vector3(margin, margin, margin);
            var penetrationX = half.x - Mathf.Abs(delta.x);
            var penetrationY = half.y - Mathf.Abs(delta.y);
            var penetrationZ = half.z - Mathf.Abs(delta.z);
            if (penetrationX <= 0.0005f || penetrationY <= 0.0005f || penetrationZ <= 0.0005f)
                return false;

            var correction = Vector3.zero;
            if (penetrationX <= penetrationY && penetrationX <= penetrationZ)
                correction.x = FaceSign(delta.x) * penetrationX;
            else if (penetrationY <= penetrationZ)
                correction.y = FaceSign(delta.y) * penetrationY;
            else
                correction.z = FaceSign(delta.z) * penetrationZ;

            transform.position -= transform.TransformVector(correction);
            return true;
        }

        static float FaceSign(float delta)
        {
            if (delta < 0f)
                return -1f;

            return 1f;
        }

        bool PrepareTarget()
        {
            var view = GetComponentInChildren<StructureView>(true);
            Bounds meshBounds;
            // The hold box comes from the visible Chain, Cofactor, and Solvent meshes.
            if (view == null || !view.TryVisibleBounds(out meshBounds))
            {
                if (!m_LoggedMissingMesh)
                {
                    Debug.LogError("Structure Grab needs the molecule mesh before it can be held.", this);
                    m_LoggedMissingMesh = true;
                }

                return false;
            }

            m_LoggedMissingMesh = false;

            var bounds = LocalMeshBounds(view.transform, meshBounds);
            bounds.Expand(0.05f);

            if (m_Box == null)
                m_Box = GetComponent<BoxCollider>();
            if (m_Box == null)
                m_Box = gameObject.AddComponent<BoxCollider>();

            m_Box.center = bounds.center;
            m_Box.size = bounds.size;
            m_Box.enabled = false;
            m_Box.enabled = true;
            Physics.SyncTransforms();
            m_Edges = BoundsEdges.Create(transform, m_Box, view.VisibleMaterial());
            Debug.Log(
                "Structure bounds cage is "
                + m_Box.size.x.ToString("F2") + " by "
                + m_Box.size.y.ToString("F2") + " by "
                + m_Box.size.z.ToString("F2") + " meters.",
                this);
            return true;
        }

        Bounds LocalMeshBounds(Transform meshTransform, Bounds meshBounds)
        {
            var bounds = new Bounds(transform.InverseTransformPoint(meshTransform.TransformPoint(meshBounds.center)), Vector3.zero);
            var extents = meshBounds.extents;
            for (var x = -1; x <= 1; x += 2)
            {
                for (var y = -1; y <= 1; y += 2)
                {
                    for (var z = -1; z <= 1; z += 2)
                    {
                        var corner = meshBounds.center + Vector3.Scale(extents, new Vector3(x, y, z));
                        bounds.Encapsulate(transform.InverseTransformPoint(meshTransform.TransformPoint(corner)));
                    }
                }
            }

            return bounds;
        }

        static Material PointerMaterial(Material source, Color color)
        {
            Material material;
            if (source != null)
            {
                material = new Material(source);
            }
            else
            {
                var shader = Shader.Find("Universal Render Pipeline/Unlit");
                if (shader == null)
                    shader = Shader.Find("Unlit/Color");
                if (shader == null)
                    shader = Shader.Find("Sprites/Default");
                material = new Material(shader);
            }

            material.hideFlags = HideFlags.HideAndDontSave;
            material.color = color;
            if (material.HasProperty("_BaseColor"))
                material.SetColor("_BaseColor", color);
            return material;
        }

        ControllerGrip CreateRay(string handName, string pathPrefix, OVRInput.Controller controller)
        {
            var rayObject = new GameObject(handName + " Ray");
            rayObject.transform.SetParent(m_TrackingSpace, false);

            var line = rayObject.AddComponent<LineRenderer>();
            line.useWorldSpace = false;
            line.positionCount = 2;
            line.SetPosition(0, new Vector3(0f, 0f, 0.06f));
            line.SetPosition(1, new Vector3(0f, 0f, RayLength));
            line.startWidth = 0.014f;
            line.endWidth = 0.008f;
            line.alignment = LineAlignment.View;
            line.numCapVertices = 4;
            line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            line.receiveShadows = false;
            line.allowOcclusionWhenDynamic = false;
            line.sortingOrder = 100;
            line.startColor = Color.white;
            line.endColor = Color.white;
            var lineMaterial = PointerMaterial(rayMaterial, Color.white);
            line.sharedMaterial = lineMaterial;
            if (rayMaterial == null)
                Debug.LogError("Structure Grab has no ray material, so the pointer line cannot be drawn.", this);

            var cursor = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            cursor.name = "Cursor";
            cursor.transform.SetParent(rayObject.transform, false);
            cursor.transform.localScale = Vector3.one * 0.036f;
            var cursorCollider = cursor.GetComponent<Collider>();
            if (cursorCollider != null)
            {
                cursorCollider.enabled = false;
                Destroy(cursorCollider);
            }
            var cursorMesh = cursor.GetComponent<MeshFilter>().mesh;
            var cursorColors = new Color[cursorMesh.vertexCount];
            for (var v = 0; v < cursorColors.Length; v++)
                cursorColors[v] = Color.white;
            cursorMesh.colors = cursorColors;

            var cursorRenderer = cursor.GetComponent<MeshRenderer>();
            cursorRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            cursorRenderer.receiveShadows = false;
            cursorRenderer.allowOcclusionWhenDynamic = false;
            cursorRenderer.sharedMaterial = PointerMaterial(rayMaterial, Color.white);

            var grip = rayObject.AddComponent<ControllerGrip>();
            grip.controller = controller;
            grip.line = line;
            grip.lineMaterial = lineMaterial;
            grip.cursor = cursor.transform;
            grip.cursorMaterial = cursorRenderer.sharedMaterial;
            grip.Bind(pathPrefix);
            return grip;
        }
    }

    public sealed class ControllerGrip : MonoBehaviour
    {
        public OVRInput.Controller controller;
        public LineRenderer line;
        public Material lineMaterial;
        public Transform cursor;
        public Material cursorMaterial;

        InputAction m_Pointer;
        InputAction m_Grip;
        InputAction m_Trigger;
        InputAction m_Stick;
        InputAction m_StickClick;
        bool m_GripWasPressed;

        public bool IsTracked { get; private set; }

        internal void HoldForTests()
        {
            IsTracked = true;
            IsHolding = true;
        }

        public bool IsHolding { get; private set; }

        public bool HoldStartedThisFrame { get; private set; }

        public void Bind(string pathPrefix)
        {
            m_Pointer = new InputAction(type: InputActionType.Value, expectedControlType: "Pose");
            AddHandBindings(m_Pointer, pathPrefix, "/pointer");
            m_Pointer.Enable();

            m_Grip = new InputAction(type: InputActionType.Value);
            AddHandBindings(m_Grip, pathPrefix, "/grip");
            m_Grip.Enable();

            m_Trigger = new InputAction(type: InputActionType.Value);
            AddHandBindings(m_Trigger, pathPrefix, "/trigger");
            m_Trigger.Enable();

            m_Stick = new InputAction(type: InputActionType.Value, expectedControlType: "Vector2");
            AddHandBindings(m_Stick, pathPrefix, "/thumbstick");
            m_Stick.Enable();

            m_StickClick = new InputAction(type: InputActionType.Button);
            AddHandBindings(m_StickClick, pathPrefix, "/thumbstickClicked");
            m_StickClick.Enable();
        }

        static void AddHandBindings(InputAction action, string pathPrefix, string control)
        {
            action.AddBinding(pathPrefix + control);

            var hand = pathPrefix.Contains("LeftHand") ? "{LeftHand}" : "{RightHand}";
            action.AddBinding("<OculusTouchController>" + hand + control);
            action.AddBinding("<DetachedOculusTouchController>" + hand + control);
        }

        public void Follow(Transform trackingSpace)
        {
            IsTracked = false;
            var position = Vector3.zero;
            var rotation = Quaternion.identity;

            if (TryReadPointerPose(out var pose, out var deviceTracked))
            {
                IsTracked = pose.isTracked || (int)pose.trackingState != 0 || deviceTracked;
                if (IsTracked)
                {
                    position = pose.position;
                    rotation = pose.rotation;
                }
            }

            if (!IsTracked && OvrInput.TryGetLocalPose(controller, out position, out rotation))
                IsTracked = true;

            if (IsTracked)
            {
                if (transform.parent != trackingSpace)
                    transform.SetParent(trackingSpace, false);

                transform.localPosition = position;
                transform.localRotation = rotation;
            }

            if (line != null)
                line.enabled = IsTracked;
            if (cursor != null)
                cursor.gameObject.SetActive(IsTracked);
        }

        public void UpdateHold(bool rayHitsBox)
        {
            var wasHolding = IsHolding;
            var pressed = GripPressed;
            if (!pressed || !IsTracked)
                IsHolding = false;
            else if (!m_GripWasPressed && rayHitsBox)
                IsHolding = true;

            m_GripWasPressed = pressed;
            HoldStartedThisFrame = IsHolding && !wasHolding;
        }

        public void CancelHold()
        {
            IsHolding = false;
            HoldStartedThisFrame = false;
            m_GripWasPressed = GripPressed;
        }

        public bool GripPressed
        {
            get { return ButtonPressed(m_Grip, OVRInput.Button.PrimaryHandTrigger); }
        }

        public bool TriggerPressed
        {
            get { return ButtonPressed(m_Trigger, OVRInput.Button.PrimaryIndexTrigger); }
        }

        public Vector2 Thumbstick
        {
            get
            {
                var value = Vector2.zero;
                if (m_Stick != null && m_Stick.controls.Count > 0)
                    value = ReadVector2(m_Stick);

                var deviceStick = OvrInput.Get(OVRInput.Axis2D.PrimaryThumbstick, controller);
                if (deviceStick.sqrMagnitude > value.sqrMagnitude)
                    return deviceStick;

                return value;
            }
        }

        public bool ThumbstickClicked
        {
            get
            {
                if (m_StickClick != null && m_StickClick.IsPressed())
                    return true;

                return OvrInput.Get(OVRInput.Button.PrimaryThumbstick, controller);
            }
        }

        public void SetAim(float length, Color color)
        {
            var end = Mathf.Max(length, 0.2f);
            if (line != null)
            {
                line.SetPosition(1, new Vector3(0f, 0f, end));
                line.startColor = color;
                line.endColor = color;
            }

            ApplyPointerColor(lineMaterial, color);

            if (cursor != null)
                cursor.localPosition = new Vector3(0f, 0f, end);

            ApplyPointerColor(cursorMaterial, color);
        }

        static void ApplyPointerColor(Material material, Color color)
        {
            if (material == null)
                return;

            material.color = color;
            if (material.HasProperty("_BaseColor"))
                material.SetColor("_BaseColor", color);
        }

        bool TryReadPointerPose(out PoseState pose, out bool deviceTracked)
        {
            pose = default;
            deviceTracked = false;
            if (m_Pointer == null)
                return false;

            InputControl<PoseState> chosen = null;
            for (var i = 0; i < m_Pointer.controls.Count; i++)
            {
                var poseControl = m_Pointer.controls[i] as InputControl<PoseState>;
                if (poseControl == null)
                    continue;

                var candidate = poseControl.ReadValue();
                var trackedDevice = poseControl.device as TrackedDevice;
                var tracked = candidate.isTracked
                    || (int)candidate.trackingState != 0
                    || (trackedDevice != null && trackedDevice.isTracked.isPressed);
                if (chosen == null || tracked)
                {
                    chosen = poseControl;
                    pose = candidate;
                    deviceTracked = trackedDevice != null
                        && (trackedDevice.isTracked.isPressed || trackedDevice.trackingState.ReadValue() != 0);
                    if (tracked)
                        return true;
                }
            }

            return chosen != null;
        }

        static float ReadFloat(InputAction action)
        {
            if (action == null)
                return 0f;

            var amount = 0f;
            for (var i = 0; i < action.controls.Count; i++)
            {
                var control = action.controls[i];
                float value;
                if (control is AxisControl axis)
                    value = axis.ReadValue();
                else if (control is ButtonControl button)
                    value = button.ReadValue();
                else
                    continue;

                if (value > amount)
                    amount = value;
            }

            return amount;
        }

        static Vector2 ReadVector2(InputAction action)
        {
            var value = Vector2.zero;
            if (action == null)
                return value;

            for (var i = 0; i < action.controls.Count; i++)
            {
                if (action.controls[i] is InputControl<Vector2> stick)
                {
                    var candidate = stick.ReadValue();
                    if (candidate.sqrMagnitude > value.sqrMagnitude)
                        value = candidate;
                }
            }

            return value;
        }

        bool ButtonPressed(InputAction action, OVRInput.Button button)
        {
            return ReadFloat(action) >= GripPressedAmount || OvrInput.Get(button, controller);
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
            if (m_StickClick != null)
                m_StickClick.Dispose();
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

        readonly GameObject m_Object;
        readonly Mesh m_Mesh;
        readonly Material m_Material;
        readonly Color[] m_Colors;
        Color m_Color;

        BoundsEdges(GameObject cage, Mesh mesh, Material material, Color[] colors)
        {
            m_Object = cage;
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

            return new BoundsEdges(cage, mesh, material, colors) { m_Color = color };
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
            if (m_Object != null)
                UnityEngine.Object.Destroy(m_Object);
            if (m_Mesh != null)
                UnityEngine.Object.Destroy(m_Mesh);
            if (m_Material != null)
                UnityEngine.Object.Destroy(m_Material);
        }

        static Material CreateMaterial(Material moleculeMaterial)
        {
            Material material = null;
            if (moleculeMaterial != null
                && moleculeMaterial.shader != null
                && moleculeMaterial.shader.name == "Foldfield/Wireframe")
            {
                material = new Material(moleculeMaterial);
            }
            else
            {
                var shader = Shader.Find("Foldfield/Wireframe");
                if (shader != null)
                    material = new Material(shader);
                else if (moleculeMaterial != null)
                    material = new Material(moleculeMaterial);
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
