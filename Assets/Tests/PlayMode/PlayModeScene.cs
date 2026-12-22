using System;
using System.Collections;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

#if UNITY_EDITOR
using UnityEditor;
#endif

namespace Foldfield.Tests
{
    /// <summary>
    /// Builds the structure and a camera rig without the Quest scene objects.
    /// The Linux editor has no Meta or OpenXR plugin libraries, and those
    /// scene objects load them as soon as Play Mode starts.
    /// </summary>
    public static class PlayModeScene
    {
        const string SessionKey = "Foldfield.PlayModeTests.DisableXr";
        const string SavedInitKey = "Foldfield.PlayModeTests.SavedXrInit";
        const string XrSettingsType = "UnityEngine.XR.Management.XRGeneralSettings, Unity.XR.Management";

        public static void DisableXrStartup()
        {
#if UNITY_EDITOR
            var current = ReadXrInitOnStart();
            if (!SessionState.GetBool(SessionKey, false) && current.HasValue)
                SessionState.SetBool(SavedInitKey, current.Value);

            SessionState.SetBool(SessionKey, true);
            WriteXrInitOnStart(false);
#endif
        }

        public static void RestoreXrStartup()
        {
#if UNITY_EDITOR
            if (SessionState.GetBool(SessionKey, false))
                WriteXrInitOnStart(SessionState.GetBool(SavedInitKey, true));

            SessionState.EraseBool(SessionKey);
            SessionState.EraseBool(SavedInitKey);
            StructureCatalog.UseProductionFolder();
#endif
        }

        public static IEnumerator Load()
        {
            DisablePluginUpdates();
            UseTestStructures();

            var scene = SceneManager.CreateScene("FoldfieldPlayMode-" + Guid.NewGuid().ToString("N"));
            var previous = SceneManager.GetActiveScene();
            SceneManager.SetActiveScene(scene);
            // InitTestScene hosts the Play Mode runner. Unloading it destroys
            // the coroutine that is waiting for the unload to finish.
            if (previous.IsValid() && previous != scene && !previous.name.StartsWith("InitTestScene", StringComparison.Ordinal))
                yield return SceneManager.UnloadSceneAsync(previous);

            BuildRig();
            BuildStructure();
            yield return null;
            DisablePluginUpdates();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void DisableXrBeforePluginsStart()
        {
#if UNITY_EDITOR
            if (SessionState.GetBool(SessionKey, false))
            {
                WriteXrInitOnStart(false);
                UseTestStructures();
            }
#endif
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void PlaceSilentAudioRoom()
        {
#if UNITY_EDITOR
            if (!SessionState.GetBool(SessionKey, false))
                return;

            // Meta creates a temporary room after the scene loads and calls
            // Update immediately. That call loads MetaXRAudioUnity, which the
            // Linux editor does not have. A disabled room already in the scene
            // keeps Meta from creating that temporary room.
            var roomType = Type.GetType("MetaXRAudioRoomAcousticProperties, Meta.XR.Audio");
            if (roomType == null)
                return;

            var room = new GameObject("Foldfield Test Audio Room");
            UnityEngine.Object.DontDestroyOnLoad(room);
            var behaviour = room.AddComponent(roomType) as Behaviour;
            if (behaviour != null)
                behaviour.enabled = false;
#endif
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void DisablePluginsAfterSceneLoad()
        {
#if UNITY_EDITOR
            if (SessionState.GetBool(SessionKey, false))
                DisablePluginUpdates();
#endif
        }

        static void BuildRig()
        {
            var rig = new GameObject("Camera Rig");
            var tracking = new GameObject("TrackingSpace");
            tracking.transform.SetParent(rig.transform, false);

            var eye = new GameObject("CenterEyeAnchor");
            eye.transform.SetParent(tracking.transform, false);
            eye.AddComponent<Camera>();

            var rigType = Type.GetType("OVRCameraRig, Oculus.VR");
            Assert.That(rigType, Is.Not.Null);
            rig.AddComponent(rigType);
        }

        static void BuildStructure()
        {
            var root = new GameObject("Structure");
            root.SetActive(false);
            root.transform.SetPositionAndRotation(new Vector3(0f, 1.5f, 2f), Quaternion.identity);

            var molecule = new GameObject("Molecule");
            molecule.transform.SetParent(root.transform, false);
            molecule.AddComponent<MeshFilter>();
            molecule.AddComponent<MeshRenderer>();

            var view = molecule.AddComponent<StructureView>();
            SetField(view, "lineMaterial", LoadMaterial("Wireframe"));
            SetField(view, "solidMaterial", LoadMaterial("Solid"));

            var grab = root.AddComponent<StructureGrab>();
            SetField(grab, "rayMaterial", LoadMaterial("ControllerRay"));

            var menu = root.AddComponent<MoleculeMenu>();
            SetField(menu, "view", view);
            SetField(menu, "grab", grab);

            root.SetActive(true);
        }

        static void DisablePluginUpdates()
        {
            var behaviours = UnityEngine.Object.FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include);
            for (var i = 0; i < behaviours.Length; i++)
            {
                var typeName = behaviours[i].GetType().Name;
                if (typeName == "MRUKGlobalContext" || typeName == "MetaXRAudioRoomAcousticProperties")
                    behaviours[i].enabled = false;
            }
        }

        static void UseTestStructures()
        {
#if UNITY_EDITOR
            var guids = AssetDatabase.FindAssets("t:TextAsset", new[] { "Assets/Tests/PlayMode/Structures" });
            var files = new TextAsset[guids.Length];
            var count = 0;
            for (var i = 0; i < guids.Length; i++)
            {
                var path = AssetDatabase.GUIDToAssetPath(guids[i]);
                if (!path.EndsWith(".pdb", StringComparison.OrdinalIgnoreCase))
                    continue;

                var asset = AssetDatabase.LoadAssetAtPath<TextAsset>(path);
                if (asset == null)
                    continue;

                files[count] = asset;
                count++;
            }

            if (count != files.Length)
                System.Array.Resize(ref files, count);

            StructureCatalog.UseFiles(files);
#endif
        }

        static Material LoadMaterial(string name)
        {
#if UNITY_EDITOR
            var asset = AssetDatabase.LoadAssetAtPath<Material>("Assets/Foldfield/Materials/" + name + ".mat");
            Assert.That(asset, Is.Not.Null, name);
            return asset;
#else
            Assert.Fail("Play Mode tests load materials in the editor.");
            return null;
#endif
        }

        static void SetField(object target, string name, object value)
        {
            var field = target.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(field, Is.Not.Null, name);
            field.SetValue(target, value);
        }

        static bool? ReadXrInitOnStart()
        {
            var instance = XrSettings();
            if (instance == null)
                return null;

            var property = instance.GetType().GetProperty("InitManagerOnStart");
            if (property == null)
                return null;

            return (bool)property.GetValue(instance);
        }

        static void WriteXrInitOnStart(bool enabled)
        {
            var instance = XrSettings();
            if (instance == null)
                return;

            var property = instance.GetType().GetProperty("InitManagerOnStart");
            if (property != null && property.CanWrite)
                property.SetValue(instance, enabled);
        }

        static object XrSettings()
        {
            var type = Type.GetType(XrSettingsType);
            if (type == null)
                return null;

            var property = type.GetProperty("Instance", BindingFlags.Public | BindingFlags.Static);
            return property != null ? property.GetValue(null) : null;
        }
    }
}
