using DragonflyHunter.Adult;
using DragonflyHunter.Core;
using DragonflyHunter.Nymph;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace DragonflyHunter.UI
{
    /// <summary>
    /// Applies <see cref="GameSettings"/> live in every scene: the master, ambience, creature and effects sliders as
    /// the mixer's group faders (<see cref="GameAudio"/>; Vivox voice plays outside Unity audio and is set by the
    /// marsh menu), mouse and gamepad look sensitivity, the chase camera's base field of view, and the screen shake of
    /// both follow cameras. Created once at start-up and kept across scenes.
    /// </summary>
    public sealed class SettingsApplier : MonoBehaviour
    {
        private PlayerSettingsRepository repository;
        private ChaseCamera[] chaseCameras = new ChaseCamera[0];
        private TopDownCamera[] topDownCameras = new TopDownCamera[0];

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            var go = new GameObject("SettingsApplier");
            DontDestroyOnLoad(go);
            go.AddComponent<SettingsApplier>();
        }

        private void Awake()
        {
            repository = GameSettings.Repository;
            repository.Changed += Apply;
            SceneManager.sceneLoaded += OnSceneLoaded;
            FindCameras();
            Apply();
        }

        private void OnDestroy()
        {
            if (repository != null) repository.Changed -= Apply;
            SceneManager.sceneLoaded -= OnSceneLoaded;
        }

        private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            FindCameras();
            Apply();
        }

        private void FindCameras()
        {
            chaseCameras = FindObjectsByType<ChaseCamera>(FindObjectsInactive.Include);
            topDownCameras = FindObjectsByType<TopDownCamera>(FindObjectsInactive.Include);
        }

        private void Apply()
        {
            PlayerSettings settings = repository.Current;
            GameAudio.ApplyVolumes(settings);
            FlightInput.MouseSensitivity = settings.MouseSensitivity;
            FlightInput.StickSensitivity = settings.GamepadSensitivity;
            for (int i = 0; i < chaseCameras.Length; i++)
            {
                if (chaseCameras[i] == null) continue;
                chaseCameras[i].SetBaseFieldOfView(settings.FieldOfView);
                chaseCameras[i].ShakeScale = settings.ScreenShake;
            }
            for (int i = 0; i < topDownCameras.Length; i++)
            {
                if (topDownCameras[i] != null) topDownCameras[i].ShakeScale = settings.ScreenShake;
            }
        }
    }
}
