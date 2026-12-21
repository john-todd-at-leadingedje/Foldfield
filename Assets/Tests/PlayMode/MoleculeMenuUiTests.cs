using System.Collections;
using System.IO;
using Foldfield.Structures;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;
using UnityEngine.UIElements.TestFramework;

namespace Foldfield.Tests
{
    public sealed class MoleculeMenuUiTests : RuntimeUITestFixture, IPrebuildSetup, IPostBuildCleanup
    {
        public void Setup()
        {
            PlayModeScene.DisableXrStartup();
        }

        public void Cleanup()
        {
            PlayModeScene.RestoreXrStartup();
        }

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            yield return PlayModeScene.Load();
            RecreatePanel();
        }

        [UnityTest]
        public IEnumerator MenuListsTheSampleMolecules()
        {
            var files = StructureCatalog.Load();
            Assert.That(files.Length, Is.GreaterThanOrEqualTo(2));

            var menu = OpenMenu();
            yield return null;

            for (var i = 0; i < files.Length; i++)
                Assert.That(FindRow(menu, Label(files[i])), Is.GreaterThanOrEqualTo(0), files[i].name);

            Assert.That(FindRow(menu, "About"), Is.GreaterThanOrEqualTo(0));
            Assert.That(FindRow(menu, "Close"), Is.GreaterThanOrEqualTo(0));
        }

        [UnityTest]
        public IEnumerator ClickingAMoleculeRowLoadsItAndReturnsHome()
        {
            var files = StructureCatalog.Load();
            Assert.That(files.Length, Is.GreaterThanOrEqualTo(2));

            var menu = OpenMenu();
            var view = Object.FindAnyObjectByType<WireframeView>();
            var grab = Object.FindAnyObjectByType<StructureGrab>();
            Assert.That(view, Is.Not.Null);
            Assert.That(grab, Is.Not.Null);
            Assert.That(view.StructureFile, Is.Not.Null);

            var chosen = OtherFile(files, view.StructureFile);
            Assert.That(chosen, Is.Not.Null);

            var home = grab.transform.position;
            grab.transform.position = home + new Vector3(0.4f, 0f, 0f);

            var index = FindRow(menu, Label(chosen));
            Assert.That(index, Is.GreaterThanOrEqualTo(0));
            yield return ClickRow(menu, index);

            Assert.That(view.StructureFile, Is.EqualTo(chosen));
            Assert.That(view.Current, Is.Not.Null);
            Assert.That(menu.IsOpen, Is.False);
            Assert.That(Vector3.Distance(grab.transform.position, home), Is.LessThan(0.001f));
            Assert.That(grab.transform.localScale.x, Is.EqualTo(1f).Within(0.001f));
        }

        [UnityTest]
        public IEnumerator ClickingAboutShowsTheLoadedMolecule()
        {
            var menu = OpenMenu();
            var view = Object.FindAnyObjectByType<WireframeView>();
            Assert.That(view, Is.Not.Null);
            Assert.That(view.StructureFile, Is.Not.Null);

            var index = FindRow(menu, "About");
            Assert.That(index, Is.GreaterThanOrEqualTo(0));
            yield return ClickRow(menu, index);

            Assert.That(menu.IsOpen, Is.True);
            Assert.That(menu.BodyVisibleForTests, Is.True);
            Assert.That(menu.TitleForTests, Does.Contain(Label(view.StructureFile)));
            Assert.That(menu.BodyForTests.Length, Is.GreaterThan(0));
        }

        static MoleculeMenu OpenMenu()
        {
            var menu = Object.FindAnyObjectByType<MoleculeMenu>();
            Assert.That(menu, Is.Not.Null);
            menu.OpenForTests();
            Assert.That(menu.IsOpen, Is.True);
            return menu;
        }

        IEnumerator ClickRow(MoleculeMenu menu, int index)
        {
            rootVisualElement.Clear();
            var button = new Button(() => menu.ChooseForTests(index))
            {
                name = "MenuRow",
                text = menu.RowLabelForTests(index)
            };
            button.style.width = 240;
            button.style.height = 48;
            rootVisualElement.Add(button);

            simulate.FrameUpdate();
            simulate.Click(button);
            simulate.FrameUpdate();
            yield return null;
        }

        static int FindRow(MoleculeMenu menu, string prefix)
        {
            for (var i = 0; i < menu.RowCountForTests; i++)
            {
                if (menu.RowLabelForTests(i).StartsWith(prefix))
                    return i;
            }

            return -1;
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
