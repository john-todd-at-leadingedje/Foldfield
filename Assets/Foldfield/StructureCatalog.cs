using System.Collections.Generic;
using UnityEngine;

namespace Foldfield
{
    /// <summary>
    /// Loads every PDB text asset the menu should list.
    /// Production reads the Structures resources folder.
    /// Tests can supply a separate set that is not shipped.
    /// </summary>
    public static class StructureCatalog
    {
        public const string ResourcePath = "Structures";
        public const string AssetFolder = "Assets/Foldfield/Resources/Structures";

        static TextAsset[] s_override;

        public static TextAsset[] Load()
        {
            if (s_override != null)
                return s_override;

            return KeepText(Resources.LoadAll<TextAsset>(ResourcePath));
        }

        public static TextAsset First()
        {
            var files = Load();
            return files.Length > 0 ? files[0] : null;
        }

        internal static void UseFiles(TextAsset[] files)
        {
            s_override = files == null ? null : KeepText(files);
        }

        internal static void UseProductionFolder()
        {
            s_override = null;
        }

        static TextAsset[] KeepText(TextAsset[] loaded)
        {
            var files = new List<TextAsset>();
            if (loaded == null)
                return files.ToArray();

            for (var i = 0; i < loaded.Length; i++)
            {
                var file = loaded[i];
                if (file != null && !string.IsNullOrEmpty(file.text))
                    files.Add(file);
            }

            files.Sort((left, right) => string.CompareOrdinal(left.name, right.name));
            return files.ToArray();
        }
    }
}
