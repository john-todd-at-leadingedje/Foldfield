using System;
using System.IO;
using UnityEditor;
using UnityEditor.AssetImporters;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Foldfield
{
    /// <summary>
    /// Turns a .pdb file into text Unity can store in the player.
    /// Without this, Unity treats the file as an unknown asset and scripts cannot read it.
    /// </summary>
    [ScriptedImporter(1, "pdb")]
    public sealed class PdbTextImporter : ScriptedImporter
    {
        public override void OnImportAsset(AssetImportContext context)
        {
            // .NET debug symbols use the same extension. Those stay empty so they are not stored as text.
            var text = IsProteinFile(context.assetPath) ? File.ReadAllText(context.assetPath) : string.Empty;
            var asset = new TextAsset(text);
            asset.name = Path.GetFileNameWithoutExtension(context.assetPath);
            context.AddObjectToAsset("text", asset);
            context.SetMainObject(asset);
        }

        static bool IsProteinFile(string path)
        {
            using (var stream = File.OpenRead(path))
            {
                var buffer = new byte[512];
                var read = stream.Read(buffer, 0, buffer.Length);
                for (var i = 0; i < read; i++)
                {
                    if (buffer[i] == 0)
                        return false;
                }

                return read > 0;
            }
        }
    }

    sealed class PdbImportWatcher : AssetPostprocessor
    {
        static void OnPostprocessAllAssets(
            string[] importedAssets,
            string[] deletedAssets,
            string[] movedAssets,
            string[] movedFromAssetPaths)
        {
            for (var i = 0; i < importedAssets.Length; i++)
            {
                if (importedAssets[i].EndsWith(".pdb", StringComparison.OrdinalIgnoreCase))
                {
                    EditorApplication.delayCall += WireframeSampleBinder.AssignSample;
                    return;
                }
            }
        }
    }

    [InitializeOnLoad]
    static class WireframeSampleBinder
    {
        static WireframeSampleBinder()
        {
            EditorApplication.delayCall += AssignSample;
        }

        public static void AssignSample()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                return;

            var asset = FirstSample();
            var view = UnityEngine.Object.FindAnyObjectByType<StructureView>(FindObjectsInactive.Include);
            if (view == null)
                return;

            var serialized = new SerializedObject(view);
            var structureFile = serialized.FindProperty("structureFile");
            var lineMaterial = serialized.FindProperty("lineMaterial");
            var solidMaterial = serialized.FindProperty("solidMaterial");
            var material = AssetDatabase.LoadAssetAtPath<Material>("Assets/Foldfield/Materials/Wireframe.mat");
            var solid = AssetDatabase.LoadAssetAtPath<Material>("Assets/Foldfield/Materials/Solid.mat");
            var changed = false;

            if (structureFile.objectReferenceValue == null && asset != null)
            {
                structureFile.objectReferenceValue = asset;
                changed = true;
            }

            if (material != null && lineMaterial.objectReferenceValue != material)
            {
                lineMaterial.objectReferenceValue = material;
                changed = true;
            }

            if (solid != null && solidMaterial != null && solidMaterial.objectReferenceValue != solid)
            {
                solidMaterial.objectReferenceValue = solid;
                changed = true;
            }

            if (!changed)
                return;

            serialized.ApplyModifiedPropertiesWithoutUndo();
            EditorSceneManager.MarkSceneDirty(view.gameObject.scene);
        }

        static TextAsset FirstSample()
        {
            var guids = AssetDatabase.FindAssets("t:TextAsset", new[] { StructureView.SampleFolder });
            TextAsset first = null;
            for (var i = 0; i < guids.Length; i++)
            {
                var path = AssetDatabase.GUIDToAssetPath(guids[i]);
                if (!path.EndsWith(".pdb", StringComparison.OrdinalIgnoreCase))
                    continue;

                var asset = AssetDatabase.LoadAssetAtPath<TextAsset>(path);
                if (asset == null || string.IsNullOrEmpty(asset.text))
                    continue;

                if (first == null || string.CompareOrdinal(asset.name, first.name) < 0)
                    first = asset;
            }

            return first;
        }
    }
}
