using System.Collections.Generic;
using System.Globalization;
using System.Text;
using Foldfield.Structures;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Foldfield
{
    /// <summary>
    /// Left menu button opens Display, Load, and About.
    /// Display sets the chain, cofactor, and solvent independently.
    /// Each part can be hidden, wireframe, or surface. The chain can also be a ribbon.
    /// Load lists the PDB files. The chosen displays stay when a molecule is loaded.
    /// The thumbstick or the ray moves the highlight. The trigger accepts it.
    /// </summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("Foldfield/Molecule Menu")]
    public sealed class MoleculeMenu : MonoBehaviour
    {
        const float CanvasScale = 0.001f;
        const float PanelWidth = 1080f;
        const float PanelHeight = 820f;
        const float MenuDistance = 1.2f;
        const float MenuSideOffset = 0.85f;
        const float RowHeight = 92f;
        const float RowGap = 14f;
        const float StickThreshold = 0.35f;
        const float StickRepeatSeconds = 0.14f;
        const float StickRepeatFastSeconds = 0.07f;

        static readonly Color PanelColor = new Color(0.07f, 0.08f, 0.11f, 0.96f);
        static readonly Color RowColor = new Color(0.16f, 0.18f, 0.22f, 1f);
        static readonly Color SelectedColor = new Color(0.22f, 0.42f, 0.72f, 1f);

        [SerializeField] StructureView view;
        [SerializeField] StructureGrab grab;

        GameObject m_Root;
        Text m_Title;
        Text m_Body;
        readonly List<Row> m_Rows = new List<Row>();
        MenuRow m_Hover;
        float m_HoverDistance;
        int m_StickIndex;
        int m_AppliedHover = -1;
        bool m_StickHeld;
        float m_NextStick;
        bool m_TriggerWasDown;
        bool m_OpenedThisFrame;
        ControllerGrip[] m_Grips;
        InputAction m_MenuButton;
        InputAction m_BackButton;
        bool m_MenuWasDown;
        bool m_BackWasDown;
        Sprite m_White;
        MenuPage m_Page;

        public bool IsOpen
        {
            get { return m_Root != null && m_Root.activeSelf; }
        }

        void Start()
        {
            if (view == null)
                view = GetComponentInChildren<StructureView>(true);
            if (grab == null)
                grab = GetComponent<StructureGrab>();

            m_MenuButton = ButtonAction("<XRController>{LeftHand}/menu", "<XRController>{LeftHand}/menuButton");
            m_BackButton = ButtonAction(
                "<XRController>{LeftHand}/secondaryButton",
                "<XRController>{RightHand}/secondaryButton");

            BuildShell();
            ShowRoot();
            m_Root.SetActive(false);
        }

        void Update()
        {
            if (Pressed(m_MenuButton, ref m_MenuWasDown, OVRInput.Button.Start, OVRInput.Controller.LTouch))
            {
                if (IsOpen)
                    Close();
                else
                    Open();
            }

            if (!IsOpen)
                return;

            if (Pressed(m_BackButton, ref m_BackWasDown, OVRInput.Button.Two, OVRInput.Controller.Touch))
                GoBack();
        }

        void LateUpdate()
        {
            if (!IsOpen)
                return;

            EnsureGrips();
            if (m_OpenedThisFrame)
            {
                m_OpenedThisFrame = false;
                m_TriggerWasDown = AnyTrigger();
                ApplyHighlight();
                return;
            }

            if (MoveStick())
                m_AppliedHover = m_Hover != null ? m_Hover.Index : m_StickIndex;
            else if (m_Hover != null && m_Hover.Index != m_AppliedHover)
            {
                m_StickIndex = m_Hover.Index;
                m_AppliedHover = m_Hover.Index;
            }
            else if (m_Hover == null)
                m_AppliedHover = -1;

            ApplyHighlight();

            var trigger = AnyTrigger();
            if (trigger && !m_TriggerWasDown)
                Activate(m_StickIndex);
            m_TriggerWasDown = trigger;
        }

        void OnDestroy()
        {
            if (m_Root != null)
                Destroy(m_Root);
            if (m_MenuButton != null)
                m_MenuButton.Dispose();
            if (m_BackButton != null)
                m_BackButton.Dispose();
            if (m_White != null)
            {
                var texture = m_White.texture;
                Destroy(m_White);
                if (texture != null)
                    Destroy(texture);
            }
        }

        public void BeginRayFrame()
        {
            m_Hover = null;
            m_HoverDistance = float.MaxValue;
        }

        public bool ClaimRay(Ray ray, float nearerThan, out float distance, out bool onRow)
        {
            distance = 0f;
            onRow = false;
            if (!IsOpen || m_Root == null)
                return false;

            var normal = -m_Root.transform.forward;
            var denominator = Vector3.Dot(normal, ray.direction);
            if (Mathf.Abs(denominator) < 0.0001f)
                return false;

            var travel = Vector3.Dot(m_Root.transform.position - ray.origin, normal) / denominator;
            if (travel < 0.02f || travel > nearerThan)
                return false;

            var point = ray.origin + ray.direction * travel;
            var local = m_Root.transform.InverseTransformPoint(point);
            var panel = new Rect(-PanelWidth * 0.5f, -PanelHeight * 0.5f - 180f, PanelWidth, PanelHeight + 180f);
            MenuRow row = null;
            var nearest = float.MaxValue;
            for (var i = 0; i < m_Rows.Count; i++)
            {
                var view = m_Rows[i].View;
                if (view == null)
                    continue;

                var rect = view.GetComponent<RectTransform>();
                var center = rect.anchoredPosition;
                var half = rect.sizeDelta * 0.5f;
                half.x += 40f;
                half.y += 30f;
                if (Mathf.Abs(local.x - center.x) > half.x || Mathf.Abs(local.y - center.y) > half.y)
                    continue;

                var delta = Mathf.Abs(local.y - center.y);
                if (delta >= nearest)
                    continue;

                nearest = delta;
                row = view;
            }

            if (row == null && !panel.Contains(new Vector2(local.x, local.y)))
                return false;

            distance = Mathf.Max(0.05f, travel - 0.04f);
            onRow = row != null;
            if (row != null && travel < m_HoverDistance)
            {
                m_Hover = row;
                m_HoverDistance = travel;
            }

            return true;
        }

        void Open()
        {
            ShowRoot();
            Place();
            m_Root.SetActive(true);
            m_OpenedThisFrame = true;
            m_StickHeld = false;
            m_AppliedHover = -1;
        }

        void Close()
        {
            m_Hover = null;
            if (m_Root != null)
                m_Root.SetActive(false);
        }

        void ShowRoot()
        {
            m_Page = MenuPage.Root;
            m_Title.text = "Menu";
            m_Body.gameObject.SetActive(false);
            ClearRows();
            AddRow("Display", RowKind.Display, null, RepresentationMode.Wireframe);
            AddRow("Load", RowKind.OpenLoad, null, RepresentationMode.Wireframe);
            AddRow("About", RowKind.About, null, RepresentationMode.Wireframe);
            AddRow("Close", RowKind.Close, null, RepresentationMode.Wireframe);
        }

        void ShowDisplay()
        {
            m_Page = MenuPage.Display;
            m_Title.text = "Display";
            m_Body.gameObject.SetActive(false);
            ClearRows();
            AddPartRow(StructurePart.Chain);
            AddPartRow(StructurePart.Cofactor);
            AddPartRow(StructurePart.Solvent);
            AddRow("Back", RowKind.Back, null, RepresentationMode.Wireframe);
            AddRow("Close", RowKind.Close, null, RepresentationMode.Wireframe);
        }

        void ShowPart(StructurePart part)
        {
            m_Page = PageFor(part);
            m_Title.text = StructureParts.Label(part);
            m_Body.gameObject.SetActive(false);
            ClearRows();
            AddRepresentationRow("Hidden", part, RepresentationMode.Hidden);
            AddRepresentationRow("Wireframe", part, RepresentationMode.Wireframe);
            AddRepresentationRow("Surface", part, RepresentationMode.Surface);
            if (part == StructurePart.Chain)
                AddRepresentationRow("Ribbon", part, RepresentationMode.SecondaryStructure);
            AddRow("Back", RowKind.Back, null, RepresentationMode.Wireframe);
            AddRow("Close", RowKind.Close, null, RepresentationMode.Wireframe);
        }

        void AddPartRow(StructurePart part)
        {
            var mode = view != null ? view.RepresentationOf(part) : RepresentationMode.Hidden;
            var label = StructureParts.Label(part) + ": " + StructureParts.RepresentationLabel(mode);
            AddRow(label, RowKind.OpenPart, null, mode, part);
        }

        void ShowLoad()
        {
            m_Page = MenuPage.Load;
            m_Title.text = "Load";
            m_Body.gameObject.SetActive(false);
            ClearRows();

            var molecules = StructureCatalog.Load();
            for (var i = 0; i < molecules.Length; i++)
            {
                var file = molecules[i];
                var summary = PdbSummary.Empty;
                if (!string.IsNullOrEmpty(file.text))
                {
                    using (var reader = new System.IO.StringReader(file.text))
                        summary = PdbSummaryReader.Read(reader);
                }

                var label = summary.Code.Length > 0 ? summary.Code : file.name;
                var molecule = JoinMolecules(summary);
                if (molecule.Length > 0)
                    label += "    " + molecule;
                if (view != null && view.StructureFile == file)
                    label += "    Current";

                AddRow(label, RowKind.Load, file, RepresentationMode.Wireframe);
            }

            AddRow("Back", RowKind.Back, null, RepresentationMode.Wireframe);
            AddRow("Close", RowKind.Close, null, RepresentationMode.Wireframe);
        }

        void ShowAbout()
        {
            m_Page = MenuPage.About;
            var summary = view != null && view.Summary != null ? view.Summary : PdbSummary.Empty;
            m_Title.text = summary.Code.Length > 0 ? summary.Code : "About";
            m_Body.text = FormatAbout(summary, view != null ? view.Current : null);
            m_Body.gameObject.SetActive(true);
            ClearRows();
            AddRow("Back", RowKind.Back, null, RepresentationMode.Wireframe);
            AddRow("Close", RowKind.Close, null, RepresentationMode.Wireframe);
        }

        void AddRepresentationRow(string label, StructurePart part, RepresentationMode mode)
        {
            if (view != null && view.RepresentationOf(part) == mode)
                label += "    Current";

            AddRow(label, RowKind.Representation, null, mode, part);
        }

        void Activate(int index)
        {
            if (index < 0 || index >= m_Rows.Count)
                return;

            var row = m_Rows[index];
            switch (row.Kind)
            {
                case RowKind.Display:
                    ShowDisplay();
                    break;
                case RowKind.OpenLoad:
                    ShowLoad();
                    break;
                case RowKind.OpenPart:
                    ShowPart(row.Part);
                    break;
                case RowKind.Representation:
                    ChooseRepresentation(row.Part, row.Mode);
                    break;
                case RowKind.Load:
                    Load(row.File);
                    break;
                case RowKind.About:
                    ShowAbout();
                    break;
                case RowKind.Back:
                    GoBack();
                    break;
                case RowKind.Close:
                    Close();
                    break;
            }
        }

        void ChooseRepresentation(StructurePart part, RepresentationMode mode)
        {
            if (view == null)
                return;

            view.SetPartRepresentation(part, mode);
            // Display changes rebuild the part meshes. Grab has to rebuild the
            // hold box from those meshes or zoom, rotate, and translate stop.
            if (grab != null)
                grab.RefreshBounds();

            ShowPart(part);
        }

        void GoBack()
        {
            if (m_Page == MenuPage.Chain || m_Page == MenuPage.Cofactor || m_Page == MenuPage.Solvent)
                ShowDisplay();
            else if (m_Page != MenuPage.Root)
                ShowRoot();
            else
                Close();
        }

        static MenuPage PageFor(StructurePart part)
        {
            switch (part)
            {
                case StructurePart.Cofactor:
                    return MenuPage.Cofactor;
                case StructurePart.Solvent:
                    return MenuPage.Solvent;
                default:
                    return MenuPage.Chain;
            }
        }

        void Load(TextAsset file)
        {
            if (view == null || grab == null || file == null)
                return;

            if (view.StructureFile != file)
            {
                if (!view.Load(file))
                    return;

                grab.RefreshBounds();
            }

            grab.ResetToHome();
            Close();
        }

        void Place()
        {
            var eye = Headset();
            var position = transform.position + Vector3.forward * MenuDistance + Vector3.left * MenuSideOffset;
            var facing = Vector3.forward;
            if (eye != null)
            {
                var forward = eye.forward;
                forward.y = 0f;
                if (forward.sqrMagnitude < 0.01f)
                    forward = eye.forward;
                forward.Normalize();
                var right = eye.right;
                right.y = 0f;
                if (right.sqrMagnitude < 0.01f)
                    right = Vector3.right;
                right.Normalize();
                // Place the panel beside the molecule so grip rays can reach
                // the hold box while the menu stays open after a display change.
                position = eye.position + forward * MenuDistance - right * MenuSideOffset + Vector3.down * 0.15f;
                facing = position - eye.position;
            }

            if (facing.sqrMagnitude < 0.0001f)
                facing = Vector3.forward;

            m_Root.transform.SetPositionAndRotation(position, Quaternion.LookRotation(facing));
            m_Root.transform.localScale = Vector3.one * CanvasScale;

            var canvas = m_Root.GetComponent<Canvas>();
            if (eye != null)
                canvas.worldCamera = eye.GetComponent<Camera>();
        }

        Transform Headset()
        {
            var rig = FindAnyObjectByType<OVRCameraRig>();
            if (rig == null)
                return null;

            return rig.centerEyeAnchor;
        }

        bool MoveStick()
        {
            if (m_Rows.Count == 0 || m_Grips == null)
                return false;

            var y = 0f;
            for (var i = 0; i < m_Grips.Length; i++)
            {
                var stick = m_Grips[i].Thumbstick.y;
                if (Mathf.Abs(stick) > Mathf.Abs(y))
                    y = stick;
            }

            if (Mathf.Abs(y) < StickThreshold)
            {
                m_StickHeld = false;
                return false;
            }

            if (!m_StickHeld || Time.unscaledTime >= m_NextStick)
            {
                m_StickHeld = true;
                var pressure = Mathf.InverseLerp(StickThreshold, 1f, Mathf.Abs(y));
                m_NextStick = Time.unscaledTime + Mathf.Lerp(StickRepeatSeconds, StickRepeatFastSeconds, pressure);
                var step = y > 0f ? -1 : 1;
                m_StickIndex = (m_StickIndex + step + m_Rows.Count) % m_Rows.Count;
            }

            return true;
        }

        void ApplyHighlight()
        {
            if (m_Rows.Count == 0)
                return;

            if (m_StickIndex < 0 || m_StickIndex >= m_Rows.Count)
                m_StickIndex = 0;

            for (var i = 0; i < m_Rows.Count; i++)
                m_Rows[i].View.Background.color = i == m_StickIndex ? SelectedColor : RowColor;
        }

        bool AnyTrigger()
        {
            if (m_Grips == null)
                return false;

            for (var i = 0; i < m_Grips.Length; i++)
            {
                if (m_Grips[i].TriggerPressed)
                    return true;
            }

            return false;
        }

        void EnsureGrips()
        {
            if (m_Grips != null && m_Grips.Length > 0)
                return;

            m_Grips = FindObjectsByType<ControllerGrip>();
        }

        void BuildShell()
        {
            m_White = WhiteSprite();

            m_Root = new GameObject("Molecule Menu");
            var canvas = m_Root.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            var rect = m_Root.GetComponent<RectTransform>();
            rect.sizeDelta = new Vector2(PanelWidth, PanelHeight);

            var panel = CreateImage(m_Root.transform, "Panel", PanelColor, Vector2.zero, new Vector2(PanelWidth, PanelHeight));
            var panelBox = panel.gameObject.AddComponent<BoxCollider>();
            panelBox.center = new Vector3(0f, 0f, 30f);
            panelBox.size = new Vector3(PanelWidth, PanelHeight, 20f);

            m_Title = CreateText(m_Root.transform, "Title", 54, TextAnchor.MiddleLeft, new Vector2(-PanelWidth * 0.5f + 48f, PanelHeight * 0.5f - 78f), new Vector2(PanelWidth - 96f, 80f));
            m_Body = CreateText(m_Root.transform, "Body", 34, TextAnchor.UpperLeft, new Vector2(-PanelWidth * 0.5f + 48f, PanelHeight * 0.5f - 150f), new Vector2(PanelWidth - 96f, 460f));
            m_Body.gameObject.SetActive(false);
        }

        void ClearRows()
        {
            for (var i = 0; i < m_Rows.Count; i++)
            {
                if (m_Rows[i].View == null)
                    continue;

                m_Rows[i].View.gameObject.SetActive(false);
                Destroy(m_Rows[i].View.gameObject);
            }

            m_Rows.Clear();
            m_Hover = null;
            m_StickIndex = 0;
        }

        void AddRow(string label, RowKind kind, TextAsset file, RepresentationMode mode)
        {
            AddRow(label, kind, file, mode, StructurePart.Chain);
        }

        void AddRow(string label, RowKind kind, TextAsset file, RepresentationMode mode, StructurePart part)
        {
            var width = PanelWidth - 80f;
            var y = RowPosition(kind);
            var image = CreateImage(m_Root.transform, label, RowColor, new Vector2(0f, y), new Vector2(width, RowHeight));
            var box = image.gameObject.AddComponent<BoxCollider>();
            box.center = new Vector3(0f, 0f, -20f);
            box.size = new Vector3(width, RowHeight, 40f);

            var row = image.gameObject.AddComponent<MenuRow>();
            row.Index = m_Rows.Count;
            row.Background = image;

            var caption = CreateText(image.transform, "Label", 40, TextAnchor.MiddleLeft, Vector2.zero, new Vector2(width - 56f, RowHeight));
            var captionRect = caption.rectTransform;
            captionRect.anchorMin = new Vector2(0f, 0f);
            captionRect.anchorMax = new Vector2(1f, 1f);
            captionRect.offsetMin = new Vector2(28f, 0f);
            captionRect.offsetMax = new Vector2(-28f, 0f);
            caption.text = label;

            m_Rows.Add(new Row { Kind = kind, File = file, Mode = mode, Part = part, View = row });
        }

        float RowPosition(RowKind kind)
        {
            if (kind == RowKind.Close)
                return -PanelHeight * 0.5f - 78f;

            if (m_Body.gameObject.activeSelf)
                return -PanelHeight * 0.5f + 90f;

            var flow = 0;
            for (var i = 0; i < m_Rows.Count; i++)
            {
                if (m_Rows[i].Kind != RowKind.Close)
                    flow++;
            }

            return PanelHeight * 0.5f - 170f - flow * (RowHeight + RowGap);
        }

        Image CreateImage(Transform parent, string name, Color color, Vector2 position, Vector2 size)
        {
            var item = new GameObject(name);
            item.transform.SetParent(parent, false);
            var image = item.AddComponent<Image>();
            image.sprite = m_White;
            image.color = color;
            image.raycastTarget = false;
            var rect = image.rectTransform;
            rect.sizeDelta = size;
            rect.anchoredPosition = position;
            return image;
        }

        Text CreateText(Transform parent, string name, int size, TextAnchor anchor, Vector2 position, Vector2 box)
        {
            var item = new GameObject(name);
            item.transform.SetParent(parent, false);
            var text = item.AddComponent<Text>();
            text.font = MenuFont();
            text.fontSize = size;
            text.alignment = anchor;
            text.color = Color.white;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            text.raycastTarget = false;
            var rect = text.rectTransform;
            rect.sizeDelta = box;
            if (anchor == TextAnchor.UpperLeft)
                rect.pivot = new Vector2(0f, 1f);
            else if (anchor == TextAnchor.MiddleLeft)
                rect.pivot = new Vector2(0f, 0.5f);
            rect.anchoredPosition = position;
            return text;
        }

        static Font MenuFont()
        {
            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (font == null)
                font = Resources.GetBuiltinResource<Font>("Arial.ttf");
            return font;
        }

        Sprite WhiteSprite()
        {
            var texture = new Texture2D(1, 1, TextureFormat.RGBA32, false);
            texture.name = "Menu White";
            texture.hideFlags = HideFlags.HideAndDontSave;
            texture.SetPixel(0, 0, Color.white);
            texture.Apply();
            var sprite = Sprite.Create(texture, new Rect(0f, 0f, 1f, 1f), new Vector2(0.5f, 0.5f), 1f);
            sprite.hideFlags = HideFlags.HideAndDontSave;
            return sprite;
        }

        static InputAction ButtonAction(string first, string second)
        {
            var action = new InputAction(type: InputActionType.Button);
            action.AddBinding(first);
            action.AddBinding(second);
            action.Enable();
            return action;
        }

        static bool Pressed(InputAction action, ref bool wasDown, OVRInput.Button button, OVRInput.Controller controller)
        {
            var down = (action != null && action.IsPressed()) || OvrInput.Get(button, controller);
            var started = down && !wasDown;
            wasDown = down;
            return started;
        }

        static string JoinMolecules(PdbSummary summary)
        {
            if (summary.Molecules.Count == 0)
                return "";

            return TitleCase(string.Join(", ", summary.Molecules));
        }

        static string FormatAbout(PdbSummary summary, Structure structure)
        {
            var builder = new StringBuilder();
            if (summary.Title.Length > 0)
            {
                builder.Append(TitleCase(summary.Title));
                builder.Append("\n\n");
            }

            var molecule = JoinMolecules(summary);
            if (molecule.Length > 0)
            {
                builder.Append(molecule);
                builder.Append('\n');
            }

            var organism = OrganismLine(summary);
            if (organism.Length > 0)
            {
                builder.Append(organism);
                builder.Append('\n');
            }

            if (summary.Experiment.Length > 0)
            {
                builder.Append(TitleCase(summary.Experiment));
                builder.Append('\n');
            }

            if (summary.ResolutionAngstroms.Length > 0)
            {
                builder.Append(summary.ResolutionAngstroms);
                builder.Append(" \u00C5\n");
            }

            if (structure == null)
                return builder.ToString().Trim();

            var chains = 0;
            for (var i = 0; i < structure.Models.Count; i++)
                chains += structure.Models[i].Chains.Count;

            builder.Append('\n');
            builder.Append(chains);
            builder.Append(chains == 1 ? " chain\n" : " chains\n");
            builder.Append(structure.Atoms.Count);
            builder.Append(structure.Atoms.Count == 1 ? " atom\n" : " atoms\n");
            builder.Append(structure.Bonds.Count);
            builder.Append(structure.Bonds.Count == 1 ? " bond" : " bonds");
            return builder.ToString().Trim();
        }

        static string OrganismLine(PdbSummary summary)
        {
            if (summary.OrganismScientific.Length == 0)
                return summary.OrganismCommon.Length == 0 ? "" : TitleCase(summary.OrganismCommon);

            var line = ScientificName(summary.OrganismScientific);
            if (summary.OrganismCommon.Length > 0)
                line += " (" + TitleCase(summary.OrganismCommon) + ")";
            return line;
        }

        static string ScientificName(string value)
        {
            var parts = value.ToLowerInvariant().Split(new[] { ' ' }, System.StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length == 0)
                return "";

            if (parts[0].Length > 0)
                parts[0] = char.ToUpperInvariant(parts[0][0]) + parts[0].Substring(1);
            return string.Join(" ", parts);
        }

        static string TitleCase(string value)
        {
            if (string.IsNullOrEmpty(value))
                return "";

            var titled = CultureInfo.InvariantCulture.TextInfo.ToTitleCase(value.ToLowerInvariant());
            var words = titled.Split(' ');
            for (var i = 0; i < words.Length; i++)
            {
                if (IsRoman(words[i]))
                    words[i] = words[i].ToUpperInvariant();
            }

            return string.Join(" ", words);
        }

        static bool IsRoman(string word)
        {
            if (word.Length == 0 || word.Length > 4)
                return false;

            for (var i = 0; i < word.Length; i++)
            {
                var letter = word[i];
                if (letter != 'I' && letter != 'i' && letter != 'V' && letter != 'v' && letter != 'X' && letter != 'x')
                    return false;
            }

            return true;
        }

        sealed class Row
        {
            public RowKind Kind;
            public TextAsset File;
            public RepresentationMode Mode;
            public StructurePart Part;
            public MenuRow View;
        }

        enum RowKind
        {
            Display,
            OpenLoad,
            OpenPart,
            Representation,
            Load,
            About,
            Back,
            Close
        }

        enum MenuPage
        {
            Root,
            Display,
            Chain,
            Cofactor,
            Solvent,
            Load,
            About
        }
    }

    sealed class MenuRow : MonoBehaviour
    {
        public int Index;
        public Image Background;
    }
}
