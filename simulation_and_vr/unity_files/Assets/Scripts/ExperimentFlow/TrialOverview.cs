using Assets.Scripts;
using TMPro;
using Ubiq.Avatars;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Assets.Scripts
{
    /// <summary>
    /// Session start / end page. The step flow itself lives on each PatientAgent;
    /// this page only unlocks controls when the session starts and finishes the
    /// condition once every patient has completed step 8.
    /// </summary>
    public class TrialOverview : SetupPage
    {
        public static TrialOverview Instance { get; private set; }

        public bool SessionStarted => sessionStarted;
        public bool CompletionHandled => completionHandled;

        // Kept for Inspector/backward compatibility. The task queue is no longer used.
        public int Repetitions = 1;
        public bool randomizeOrder = false;

        public TMP_Text HeaderText;
        public TMP_Text DescriptionText;
        public Image DescriptionImage;
        public TMP_Text HintText;
        public Image HintImage;

        [Header("Controller & Sync")]
        public PlayerMovement FPSController;
        public MouseTracker mouseTracker;
        public GameObject interactionDot;
        public ParticipantRecorder Recorder;
        public Transform Spawnpoint;
        public TrialSyncManager SyncManager;

        public string NextSceneName;

        [Header("Data Collection")]
        [Tooltip("Unchecked pauses position tracking and all data uploads while testing. Tick to record again.")]
        public bool collectData = false;

        [Header("Auto-advance")]
        public bool showPanelBetweenTasks = false;

        private bool sessionStarted;
        private bool completionHandled;

        private void Awake()
        {
            Instance = this;
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        public void RestartFlow()
        {
            completionHandled = false;
            sessionStarted = false;
            ResetPatientSpawns();
            gameObject.SetActive(true);
        }

        public void FinishExperiment()
        {
            if (!string.IsNullOrEmpty(NextSceneName))
                SceneManager.LoadScene(NextSceneName, LoadSceneMode.Single);
            else
                Debug.Log("[TrialOverview] All sessions finished (no NextSceneName).");
        }

        protected new void OnEnable()
        {
            Database.DataCollectionEnabled = collectData;

            if (HintText != null) HintText.gameObject.SetActive(false);
            if (HintImage != null) HintImage.gameObject.SetActive(false);

            if (UnityEngine.Object.FindAnyObjectByType<UnityEngine.EventSystems.EventSystem>() == null)
            {
                var eventSystem = new GameObject("EventSystem_AutoCreated");
                eventSystem.AddComponent<UnityEngine.EventSystems.EventSystem>();
                eventSystem.AddComponent<UnityEngine.EventSystems.StandaloneInputModule>();
            }

            base.OnEnable();

            sessionStarted = false;
            completionHandled = false;

            var player = ResolveRuntimePlayer();
            if (player != null) player.enabled = false;
            if (mouseTracker != null) mouseTracker.enabled = false;
            if (interactionDot != null) interactionDot.SetActive(false);

            Database.EndTrial();
            if (Recorder != null) Recorder.StopRecording();

            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;

            if (HeaderText != null) HeaderText.text = "Emergency Department";
            if (DescriptionText != null)
                DescriptionText.text = "Four patients arrive one per minute — each has 8 independent steps. Complete all four.";

            Debug.Log("[TrialOverview] Session page ready; waiting for Start.");
        }

        protected override void OnApplyPage()
        {
            if (SyncManager != null)
            {
                SyncManager.BroadcastTrialStart(0, "Session");
            }
            else
            {
                OnNetworkTrialStart(0, "Session");
            }
        }

        /// <summary>
        /// Called on every client when the session starts. The old targetId/material
        /// parameters are ignored; each patient tracks its own step.
        /// </summary>
        public void OnNetworkTrialStart(int targetId, string materialName)
        {
            if (sessionStarted) return;

            Database.DataCollectionEnabled = collectData;

            if (HintText != null)
            {
                HintText.gameObject.SetActive(true);
                HintText.text = "Patients arrive one per minute — 8 independent steps each. Use the button above a patient when they reach their bed.";
            }

            PlaceFPSController();

            var player = ResolveRuntimePlayer();
            if (player != null) player.enabled = true;
            if (mouseTracker != null) mouseTracker.enabled = true;
            if (interactionDot != null) interactionDot.SetActive(true);

            if (Recorder != null)
            {
                if (!Recorder.gameObject.activeSelf) Recorder.gameObject.SetActive(true);
                Recorder.enabled = true;
                if (Recorder.Camera == null) Recorder.Camera = Camera.main;
                Recorder.StartRecording();
            }

            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;

            gameObject.SetActive(false);
            sessionStarted = true;
            Database.StartNewTrial(0, "Session");
            BeginPatientSpawning();
        }

        private void Update()
        {
            if (!sessionStarted || completionHandled) return;
            if (PatientFlowCoordinator.AllPatientsComplete())
                CompleteSession();
        }

        public void CompleteSession()
        {
            if (completionHandled) return;
            completionHandled = true;

            if (Recorder != null) Recorder.StopRecording();
            var player = ResolveRuntimePlayer();
            if (player != null) player.enabled = false;
            if (SyncManager != null) SyncManager.BroadcastTrialEnd();
            else Database.EndTrial();

            if (CockpitConditionManager.Instance != null)
                CockpitConditionManager.Instance.ShowTransitionAndWait();
            else if (!string.IsNullOrEmpty(NextSceneName))
                SceneManager.LoadScene(NextSceneName, LoadSceneMode.Single);
        }

        /// <summary>Legacy hook kept so old callers compile; the concurrent flow never advances a task queue.</summary>
        public void AutoStartNextTrial()
        {
        }

        protected override bool CanApplyPage()
        {
            return true;
        }

        private static PatientSpawnScheduler FindSpawnScheduler()
        {
            if (PatientSpawnScheduler.Instance != null)
                return PatientSpawnScheduler.Instance;

            var all = UnityEngine.Resources.FindObjectsOfTypeAll<PatientSpawnScheduler>();
            for (var i = 0; i < all.Length; i++)
            {
                if (all[i] != null && all[i].gameObject.scene.IsValid())
                    return all[i];
            }
            return null;
        }

        private void ResetPatientSpawns()
        {
            var scheduler = FindSpawnScheduler();
            if (scheduler != null)
                scheduler.ResetSchedule();
        }

        private void BeginPatientSpawning()
        {
            var scheduler = FindSpawnScheduler();
            if (scheduler != null)
                scheduler.BeginSpawning();
        }

        /// <summary>
        /// Prefer the active local avatar. The serialized FPSController can point at an
        /// inactive scene copy or a prefab asset, while the actual player is the Ubiq
        /// local avatar instantiated at runtime.
        /// </summary>
        private PlayerMovement ResolveRuntimePlayer()
        {
            if (FPSController != null && FPSController.gameObject.scene.IsValid() &&
                FPSController.gameObject.activeInHierarchy)
                return FPSController;

            var manager = AvatarManager.Find(this);
            if (manager != null && manager.LocalAvatar != null)
            {
                var movement = manager.LocalAvatar.GetComponentInChildren<PlayerMovement>(true);
                if (movement != null && movement.gameObject.scene.IsValid() &&
                    movement.gameObject.activeInHierarchy)
                {
                    FPSController = movement;
                    return movement;
                }
            }

            if (FPSController != null && FPSController.gameObject.scene.IsValid())
                return FPSController;

            if (manager != null && manager.LocalAvatar != null)
            {
                var movement = manager.LocalAvatar.GetComponentInChildren<PlayerMovement>(true);
                if (movement != null && movement.gameObject.scene.IsValid())
                {
                    FPSController = movement;
                    return movement;
                }
            }

            return null;
        }

        private void PlaceFPSController()
        {
            var player = ResolveRuntimePlayer();
            if (player == null) return;

            var position = Spawnpoint != null
                ? Spawnpoint.position + Vector3.up * 0.9f
                : transform.position;
            var rotation = Spawnpoint != null
                ? Spawnpoint.rotation
                : Quaternion.identity;

            player.transform.SetPositionAndRotation(position, rotation);
            Debug.Log($"[TrialOverview] Player set to: {position}");
        }
    }
}
