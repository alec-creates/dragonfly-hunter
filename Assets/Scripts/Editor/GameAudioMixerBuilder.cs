using System;
using System.Linq;
using System.Reflection;
using DragonflyHunter.Core;
using UnityEditor;
using UnityEngine;
using UnityEngine.Audio;

namespace DragonflyHunter.EditorTools
{
    /// <summary>
    /// Builds Assets/Resources/Audio/GameMixer.mixer: a Master group with Music, Ambience, Creatures, Effects and UI
    /// under it, each group's volume exposed as "&lt;Group&gt;Volume" for <see cref="GameAudio"/> to drive from the
    /// settings sliders. Unity has no public API for making a mixer, so this calls the editor's own mixer controller
    /// (the code behind Create > Audio Mixer) by reflection. Safe to run again: an existing mixer is left alone unless
    /// it is missing a group or parameter, in which case it is rebuilt.
    /// </summary>
    public static class GameAudioMixerBuilder
    {
        public const string MixerPath = "Assets/Resources/Audio/GameMixer.mixer";

        private static readonly AudioBus[] Children =
            { AudioBus.Music, AudioBus.Ambience, AudioBus.Creatures, AudioBus.Effects, AudioBus.UI };

        private const BindingFlags All = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;

        [MenuItem("Dragonfly Hunter/Build Audio Mixer")]
        public static void BuildMenu() => Build(force: true);

        /// <summary>Makes the mixer if it is missing or incomplete. Returns true if the asset is usable.</summary>
        public static bool Build(bool force = false)
        {
            var existing = AssetDatabase.LoadAssetAtPath<AudioMixer>(MixerPath);
            if (existing != null && !force && IsComplete(existing)) return true;
            if (existing != null) AssetDatabase.DeleteAsset(MixerPath);
            SceneBuildUtils.EnsureFolder("Assets/Resources/Audio");

            Assembly editor = typeof(Editor).Assembly;
            Type controllerType = editor.GetType("UnityEditor.Audio.AudioMixerController", true);
            Type groupType = editor.GetType("UnityEditor.Audio.AudioMixerGroupController", true);
            Type pathType = editor.GetType("UnityEditor.Audio.AudioGroupParameterPath", true);
            Type exposedType = editor.GetType("UnityEditor.Audio.ExposedAudioParameter", true);

            object controller = controllerType.GetMethod("CreateMixerControllerAtPath", All).Invoke(null, new object[] { MixerPath });
            object master = controllerType.GetProperty("masterGroup", All).GetValue(controller);

            Expose(controller, controllerType, groupType, pathType, exposedType, master, AudioBus.Master);
            foreach (AudioBus bus in Children)
            {
                object group = Call(controller, "CreateNewGroup", bus.ToString(), false);
                Call(controller, "AddChildToParent", group, master);
                TryCall(controller, "AddGroupToCurrentView", group);
                Expose(controller, controllerType, groupType, pathType, exposedType, group, bus);
            }

            EditorUtility.SetDirty((UnityEngine.Object)controller);
            AssetDatabase.SaveAssets();
            AssetDatabase.ImportAsset(MixerPath, ImportAssetOptions.ForceSynchronousImport);

            var mixer = AssetDatabase.LoadAssetAtPath<AudioMixer>(MixerPath);
            bool complete = mixer != null && IsComplete(mixer);
            if (complete) Debug.Log("GameAudioMixerBuilder: built " + MixerPath);
            else Debug.LogError("GameAudioMixerBuilder: " + MixerPath + " is missing a group or exposed parameter.");
            return complete;
        }

        /// <summary>True when every group exists and every fader parameter is exposed.</summary>
        public static bool IsComplete(AudioMixer mixer)
        {
            if (mixer == null) return false;
            AudioMixerGroup[] groups = mixer.FindMatchingGroups(string.Empty);
            foreach (AudioBus bus in Enum.GetValues(typeof(AudioBus)))
            {
                if (!groups.Any(g => g != null && g.name == bus.ToString())) return false;
                if (!mixer.GetFloat(AudioMix.ParameterFor(bus), out _)) return false;
            }
            return true;
        }

        /// <summary>Exposes the group's volume (attenuation) and names the parameter "&lt;Bus&gt;Volume".</summary>
        private static void Expose(object controller, Type controllerType, Type groupType, Type pathType, Type exposedType,
            object group, AudioBus bus)
        {
            object guid = groupType.GetMethod("GetGUIDForVolume", All, null, Type.EmptyTypes, null).Invoke(group, null);
            object path = Activator.CreateInstance(pathType, All, null, new[] { group, guid }, null);
            Call(controller, "AddExposedParameter", path);

            PropertyInfo exposedProperty = controllerType.GetProperty("exposedParameters", All);
            var exposed = (Array)exposedProperty.GetValue(controller);
            FieldInfo guidField = exposedType.GetField("guid", All);
            FieldInfo nameField = exposedType.GetField("name", All);
            for (int i = 0; i < exposed.Length; i++)
            {
                object entry = exposed.GetValue(i);
                if (!Equals(guidField.GetValue(entry), guid)) continue;
                nameField.SetValue(entry, AudioMix.ParameterFor(bus));
                exposed.SetValue(entry, i);
            }
            exposedProperty.SetValue(controller, exposed);
        }

        private static object Call(object target, string name, params object[] args)
        {
            MethodInfo method = FindMethod(target, name, args.Length);
            if (method == null) throw new MissingMethodException(target.GetType().FullName, name);
            return method.Invoke(target, args);
        }

        private static void TryCall(object target, string name, params object[] args)
        {
            MethodInfo method = FindMethod(target, name, args.Length);
            if (method != null) method.Invoke(target, args);
        }

        private static MethodInfo FindMethod(object target, string name, int parameters) =>
            target.GetType().GetMethods(All).FirstOrDefault(m => m.Name == name && m.GetParameters().Length == parameters);
    }
}
