using System.Collections;
using System.IO;
using Foldfield.Structures;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace Foldfield.Tests
{
    public sealed class MoleculeMenuUiTests : InputTestFixture, IPrebuildSetup, IPostBuildCleanup
    {
        const string LeftControllerLayout = @"{
            ""name"": ""FoldfieldLeftController"",
            ""extend"": ""XRController"",
            ""controls"": [
                { ""name"": ""menu"", ""layout"": ""Button"", ""aliases"": [""menuButton""], ""usage"": ""MenuButton"" },
                { ""name"": ""trigger"", ""layout"": ""Axis"", ""usage"": ""Trigger"" },
                { ""name"": ""thumbstick"", ""layout"": ""Stick"", ""aliases"": [""Primary2DAxis""], ""usage"": ""Primary2DAxis"" }
            ]
        }";

        static readonly Color SelectedColor = new Color(0.22f, 0.42f, 0.72f, 1f);

        InputDevice m_Left;
        ButtonControl m_Menu;
        AxisControl m_Trigger;
        StickControl m_Thumbstick;

        void IPrebuildSetup.Setup()
        {
            PlayModeScene.DisableXrStartup();
        }

        public void Cleanup()
        {
            PlayModeScene.RestoreXrStartup();
        }

        public override void Setup()
        {
            base.Setup();
            InputSystem.RegisterLayout(LeftControllerLayout);
            m_Left = InputSystem.AddDevice("FoldfieldLeftController");
            InputSystem.SetDeviceUsage(m_Left, UnityEngine.InputSystem.CommonUsages.LeftHand);
            m_Menu = m_Left.GetChildControl<ButtonControl>("menu");
            m_Trigger = m_Left.GetChildControl<AxisControl>("trigger");
            m_Thumbstick = m_Left.GetChildControl<StickControl>("thumbstick");
        }

        [UnityTest]
        public IEnumerator MenuListsTheSampleMolecules()
        {
            yield return LoadMenuScene();
            var files = StructureCatalog.Load();
            Assert.That(files.Length, Is.GreaterThanOrEqualTo(2));

            var menu = FindMenu();
            yield return Open(menu);

            Assert.That(FindRow("Display"), Is.GreaterThanOrEqualTo(0));
            Assert.That(FindRow("Load"), Is.GreaterThanOrEqualTo(0));
            Assert.That(FindRow("About"), Is.GreaterThanOrEqualTo(0));
            Assert.That(FindRow("Close"), Is.GreaterThanOrEqualTo(0));

            yield return Choose("Load");
            for (var i = 0; i < files.Length; i++)
                Assert.That(FindRow(Label(files[i])), Is.GreaterThanOrEqualTo(0), files[i].name);
        }

        [UnityTest]
        public IEnumerator ChoosingAMoleculeRowLoadsItAndReturnsHome()
        {
            yield return LoadMenuScene();
            var files = StructureCatalog.Load();
            Assert.That(files.Length, Is.GreaterThanOrEqualTo(2));

            var menu = FindMenu();
            var view = Object.FindAnyObjectByType<StructureView>();
            var grab = Object.FindAnyObjectByType<StructureGrab>();
            Assert.That(view, Is.Not.Null);
            Assert.That(grab, Is.Not.Null);
            Assert.That(view.StructureFile, Is.Not.Null);

            var chosen = OtherFile(files, view.StructureFile);
            Assert.That(chosen, Is.Not.Null);

            var home = grab.transform.position;
            grab.transform.position = home + new Vector3(0.4f, 0f, 0f);

            yield return Open(menu);
            yield return Choose("Load");
            yield return Choose(Label(chosen));

            Assert.That(view.StructureFile, Is.EqualTo(chosen));
            Assert.That(view.Current, Is.Not.Null);
            Assert.That(menu.IsOpen, Is.False);
            Assert.That(Vector3.Distance(grab.transform.position, home), Is.LessThan(0.001f));
            Assert.That(grab.transform.localScale.x, Is.EqualTo(1f).Within(0.001f));
            Assert.That(grab.GetComponents<BoxCollider>().Length, Is.EqualTo(1));
        }

        [UnityTest]
        public IEnumerator ChoosingAboutShowsTheLoadedMolecule()
        {
            yield return LoadMenuScene();
            var menu = FindMenu();
            var view = Object.FindAnyObjectByType<StructureView>();
            Assert.That(view, Is.Not.Null);
            Assert.That(view.StructureFile, Is.Not.Null);

            yield return Open(menu);
            yield return Choose("About");

            var root = MenuRoot();
            var title = root.Find("Title").GetComponent<Text>();
            var body = root.Find("Body").GetComponent<Text>();
            Assert.That(menu.IsOpen, Is.True);
            Assert.That(body.gameObject.activeSelf, Is.True);
            Assert.That(title.text, Does.Contain(Label(view.StructureFile)));
            Assert.That(body.text.Length, Is.GreaterThan(0));
        }

        [UnityTest]
        public IEnumerator StartsAsRibbonAndKeepsTheChosenDisplaysWhenAMoleculeLoads()
        {
            yield return LoadMenuScene();
            var files = StructureCatalog.Load();
            var menu = FindMenu();
            var view = Object.FindAnyObjectByType<StructureView>();
            Assert.That(view, Is.Not.Null);
            Assert.That(view.ChainRepresentation, Is.EqualTo(RepresentationMode.SecondaryStructure));
            Assert.That(view.CofactorRepresentation, Is.EqualTo(RepresentationMode.Surface));
            Assert.That(view.SolventRepresentation, Is.EqualTo(RepresentationMode.Hidden));
            Assert.That(view.MeshOf(StructurePart.Chain).name, Is.EqualTo("Cartoon"));

            yield return Open(menu);
            yield return Choose("Display");
            Assert.That(FindRow("Chain: Ribbon"), Is.GreaterThanOrEqualTo(0));
            Assert.That(FindRow("Cofactor: Surface"), Is.GreaterThanOrEqualTo(0));
            Assert.That(FindRow("Solvent: Hidden"), Is.GreaterThanOrEqualTo(0));

            yield return Choose("Chain");
            yield return Choose("Surface");

            Assert.That(menu.IsOpen, Is.True);
            Assert.That(view.ChainRepresentation, Is.EqualTo(RepresentationMode.Surface));
            Assert.That(view.MeshOf(StructurePart.Chain).name, Is.EqualTo("Surface"));
            Assert.That(view.MeshOf(StructurePart.Chain).vertexCount, Is.GreaterThan(0));
            AssertGrabBoxReady();
            AssertMenuLeavesTheMoleculeClear();

            yield return Choose("Back");
            yield return Choose("Close");
            Assert.That(menu.IsOpen, Is.False);
            AssertGrabBoxReady();

            var chosen = OtherFile(files, view.StructureFile);
            Assert.That(chosen, Is.Not.Null);

            yield return Open(menu);
            yield return Choose("Load");
            yield return Choose(Label(chosen));

            Assert.That(view.StructureFile, Is.EqualTo(chosen));
            Assert.That(view.ChainRepresentation, Is.EqualTo(RepresentationMode.Surface));
            Assert.That(view.CofactorRepresentation, Is.EqualTo(RepresentationMode.Surface));
            Assert.That(view.MeshOf(StructurePart.Chain).name, Is.EqualTo("Surface"));
        }

        [UnityTest]
        public IEnumerator RibbonBuildsACartoonMesh()
        {
            yield return LoadMenuScene();
            var menu = FindMenu();
            var view = Object.FindAnyObjectByType<StructureView>();
            Assert.That(view, Is.Not.Null);

            yield return Open(menu);
            yield return Choose("Display");
            yield return Choose("Chain");
            yield return Choose("Wireframe");
            yield return Choose("Ribbon");

            Assert.That(view.ChainRepresentation, Is.EqualTo(RepresentationMode.SecondaryStructure));
            Assert.That(view.MeshOf(StructurePart.Chain).name, Is.EqualTo("Cartoon"));
            Assert.That(view.MeshOf(StructurePart.Chain).vertexCount, Is.GreaterThan(0));
        }

        [UnityTest]
        public IEnumerator ChainAndCofactorCanUseDifferentDisplays()
        {
            yield return LoadMenuScene();
            var menu = FindMenu();
            var view = Object.FindAnyObjectByType<StructureView>();
            var het = FileNamed("sample-het");
            Assert.That(view, Is.Not.Null);
            Assert.That(het, Is.Not.Null);
            Assert.That(view.Load(het), Is.True);

            Assert.That(view.MeshOf(StructurePart.Chain).name, Is.EqualTo("Cartoon"));
            Assert.That(view.MeshOf(StructurePart.Cofactor).name, Is.EqualTo("Surface"));
            Assert.That(view.MeshOf(StructurePart.Cofactor).vertexCount, Is.GreaterThan(0));
            Assert.That(view.MeshOf(StructurePart.Solvent), Is.Null);

            yield return Open(menu);
            yield return Choose("Display");
            yield return Choose("Chain");
            yield return Choose("Hidden");
            yield return Choose("Back");
            yield return Choose("Cofactor");
            yield return Choose("Wireframe");
            yield return Choose("Back");
            yield return Choose("Solvent");
            yield return Choose("Wireframe");

            Assert.That(view.ChainRepresentation, Is.EqualTo(RepresentationMode.Hidden));
            Assert.That(view.CofactorRepresentation, Is.EqualTo(RepresentationMode.Wireframe));
            Assert.That(view.SolventRepresentation, Is.EqualTo(RepresentationMode.Wireframe));
            Assert.That(view.MeshOf(StructurePart.Chain), Is.Null);
            Assert.That(view.MeshOf(StructurePart.Cofactor).name, Is.EqualTo("Wireframe"));
            Assert.That(view.MeshOf(StructurePart.Cofactor).vertexCount, Is.GreaterThan(0));
            Assert.That(view.MeshOf(StructurePart.Solvent).name, Is.EqualTo("Wireframe"));
            Assert.That(view.MeshOf(StructurePart.Solvent).vertexCount, Is.GreaterThan(0));
        }

        static void AssertGrabBoxReady()
        {
            var grab = Object.FindAnyObjectByType<StructureGrab>();
            Assert.That(grab, Is.Not.Null);
            var box = grab.GetComponent<BoxCollider>();
            Assert.That(box, Is.Not.Null);
            Assert.That(box.size.x, Is.GreaterThan(0.05f));
            Assert.That(box.size.y, Is.GreaterThan(0.05f));
            Assert.That(box.size.z, Is.GreaterThan(0.05f));

            Physics.SyncTransforms();
            var origin = box.bounds.center + Vector3.back * 2f;
            var ray = new Ray(origin, Vector3.forward);
            Assert.That(box.Raycast(ray, out _, 8f), Is.True);
        }

        static void AssertMenuLeavesTheMoleculeClear()
        {
            var menu = FindMenu();
            var grab = Object.FindAnyObjectByType<StructureGrab>();
            var box = grab.GetComponent<BoxCollider>();
            var eye = GameObject.Find("CenterEyeAnchor");
            Assert.That(eye, Is.Not.Null);
            Assert.That(box, Is.Not.Null);

            var ray = new Ray(eye.transform.position, (box.bounds.center - eye.transform.position).normalized);
            menu.BeginRayFrame();
            Assert.That(menu.ClaimRay(ray, 8f, out _, out _), Is.False);
        }

        static IEnumerator LoadMenuScene()
        {
            yield return PlayModeScene.Load();
            yield return null;
        }

        static MoleculeMenu FindMenu()
        {
            var menu = Object.FindAnyObjectByType<MoleculeMenu>();
            Assert.That(menu, Is.Not.Null);
            return menu;
        }

        IEnumerator Open(MoleculeMenu menu)
        {
            Press(m_Menu);
            yield return null;
            Release(m_Menu);
            yield return null;
            Assert.That(menu.IsOpen, Is.True);
        }

        IEnumerator Choose(string prefix)
        {
            var target = FindRow(prefix);
            Assert.That(target, Is.GreaterThanOrEqualTo(0), prefix);

            var guard = 0;
            while (SelectedRow() != target && guard < 16)
            {
                Set(m_Thumbstick, new Vector2(0f, -1f));
                yield return null;
                Set(m_Thumbstick, Vector2.zero);
                yield return null;
                guard++;
            }

            Assert.That(SelectedRow(), Is.EqualTo(target), prefix);
            Set(m_Trigger, 1f);
            yield return null;
            Set(m_Trigger, 0f);
            yield return null;
        }

        static Transform MenuRoot()
        {
            var root = GameObject.Find("Molecule Menu");
            Assert.That(root, Is.Not.Null);
            return root.transform;
        }

        static int FindRow(string prefix)
        {
            var labels = RowLabels();
            for (var i = 0; i < labels.Length; i++)
            {
                if (labels[i].StartsWith(prefix))
                    return i;
            }

            return -1;
        }

        static int SelectedRow()
        {
            var rows = RowTransforms();
            for (var i = 0; i < rows.Length; i++)
            {
                var image = rows[i].GetComponent<Image>();
                if (image != null && image.color == SelectedColor)
                    return i;
            }

            return -1;
        }

        static string[] RowLabels()
        {
            var rows = RowTransforms();
            var labels = new string[rows.Length];
            for (var i = 0; i < rows.Length; i++)
            {
                var caption = rows[i].Find("Label").GetComponent<Text>();
                labels[i] = caption != null ? caption.text : "";
            }

            return labels;
        }

        static Transform[] RowTransforms()
        {
            var root = MenuRoot();
            var rows = new System.Collections.Generic.List<Transform>();
            for (var i = 0; i < root.childCount; i++)
            {
                var child = root.GetChild(i);
                if (child.Find("Label") != null)
                    rows.Add(child);
            }

            return rows.ToArray();
        }

        static TextAsset FileNamed(string name)
        {
            var files = StructureCatalog.Load();
            for (var i = 0; i < files.Length; i++)
            {
                if (files[i] != null && files[i].name == name)
                    return files[i];
            }

            return null;
        }

        static TextAsset OtherFile(TextAsset[] files, TextAsset current)
        {
            for (var i = 0; i < files.Length; i++)
            {
                if (files[i] != current)
                    return files[i];
            }

            return null;
        }

        static string Label(TextAsset file)
        {
            var summary = PdbSummary.Empty;
            if (file != null && !string.IsNullOrEmpty(file.text))
            {
                using (var reader = new StringReader(file.text))
                    summary = PdbSummaryReader.Read(reader);
            }

            return summary.Code.Length > 0 ? summary.Code : file.name;
        }
    }
}
