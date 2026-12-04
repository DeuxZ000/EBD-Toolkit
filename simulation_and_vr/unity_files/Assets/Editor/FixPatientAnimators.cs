#if UNITY_EDITOR
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Builds one clean locomotion controller per gender and assigns it to the
/// matching patient models.
///
/// Why this exists: the original PatientAnim.controller is mis-wired. Its default
/// idle state is called "idle_f_1_190f" but points at idle_m_1_200f (a MALE clip),
/// while only the walk state is female. That made the female patient look male
/// while standing/stopping and made the male model play female locomotion.
///
/// Female controller: idle_m_1_200f  -> locom_f_basicWalk_30f  (blend by Speed)
/// Male controller:   idle_m_2_220f  -> locom_m_basicWalk_30f  (blend by Speed)
///
/// Run: Tools > Patients > Fix Patient Animators (Female + Male)
/// </summary>
public static class FixPatientAnimators
{
    private const string FemaleControllerPath = "Assets/PatientAnim_Female.controller";
    private const string MaleControllerPath = "Assets/PatientAnim_Male.controller";

    private const string FemaleIdleFbx =
        "Assets/manual_assets/DenysAlmaral/CityPeople/Animations/idle_m_1_200f.fbx";
    private const string FemaleWalkFbx =
        "Assets/manual_assets/DenysAlmaral/CityPeople/Animations/locom_f_basicWalk_30f.fbx";

    private const string MaleIdleFbx =
        "Assets/manual_assets/DenysAlmaral/CityPeople/Animations/idle_m_2_220f.fbx";
    private const string MaleWalkFbx =
        "Assets/manual_assets/DenysAlmaral/CityPeople/Animations/locom_m_basicWalk_30f.fbx";

    private const string FemaleModelFbx =
        "Assets/manual_assets/CityPeople_Free/Meshes/Female_Adult.fbx";
    private const string MaleModelFbx =
        "Assets/manual_assets/DenysAlmaral/CityPeople/Meshes/downtown/casual_Male_K.fbx";

    private const float WalkThreshold = 1.5f; // NavMeshAgent speed is 1.5

    [MenuItem("Tools/Patients/Fix Patient Animators (Female + Male)")]
    public static void Fix()
    {
        var female = BuildController(FemaleControllerPath, FemaleIdleFbx, FemaleWalkFbx);
        var male = BuildController(MaleControllerPath, MaleIdleFbx, MaleWalkFbx);
        if (female == null || male == null) return;

        var femaleAvatar = LoadAvatar(FemaleModelFbx);
        var maleAvatar = LoadAvatar(MaleModelFbx);

        var patients = Object.FindObjectsOfType<PatientAgent>(true);
        var fixedCount = 0;

        foreach (var patient in patients)
        {
            foreach (var animator in patient.GetComponentsInChildren<Animator>(true))
            {
                var n = animator.gameObject.name.ToLowerInvariant();
                var isFemale = n.Contains("female");
                var isMale = n.Contains("male");

                if (!isFemale && !isMale)
                {
                    // Unknown model: leave it alone rather than guessing.
                    continue;
                }

                var controller = isFemale ? female : male;
                var fallbackAvatar = isFemale ? femaleAvatar : maleAvatar;

                animator.runtimeAnimatorController = controller;

                // Keep the model's own humanoid avatar. Only fill in a fallback
                // when the Animator has none, otherwise a new character would get
                // the stock Female/Male avatar and may deform or slide.
                var keptOwnAvatar = animator.avatar != null;
                if (!keptOwnAvatar && fallbackAvatar != null)
                    animator.avatar = fallbackAvatar;

                if (animator.avatar == null || !animator.avatar.isHuman)
                {
                    Debug.LogWarning($"[FixPatientAnimators] {patient.name}/{animator.gameObject.name} " +
                                     "has no Humanoid avatar. The PatientAnim controllers will not animate it.");
                }

                EditorUtility.SetDirty(animator);
                fixedCount++;

                Debug.Log($"[FixPatientAnimators] {patient.name}/{animator.gameObject.name} -> " +
                          $"{(isFemale ? "Female" : "Male")} controller" +
                          (keptOwnAvatar ? " (kept its own avatar)" : " (fallback avatar)"));
            }

            // Make sure the agent drives the right Animator.
            var anim = patient.GetComponentInChildren<Animator>(true);
            if (anim != null) patient.animator = anim;
            EditorUtility.SetDirty(patient);
        }

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        EditorSceneManager.MarkSceneDirty(UnityEngine.SceneManagement.SceneManager.GetActiveScene());

        Debug.Log($"[FixPatientAnimators] Done. {fixedCount} animator(s) updated. " +
                  "Press Play and check idle + walk for both models.");
    }

    private static AnimatorController BuildController(string path, string idleFbx, string walkFbx)
    {
        var idle = LoadClip(idleFbx);
        var walk = LoadClip(walkFbx);
        if (idle == null || walk == null)
        {
            Debug.LogError($"[FixPatientAnimators] Missing clip. idle={idle}, walk={walk} ({idleFbx} / {walkFbx})");
            return null;
        }

        var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(path);
        if (controller == null)
            controller = AnimatorController.CreateAnimatorControllerAtPath(path);

        if (!controller.parameters.Any(p => p.name == "Speed"))
            controller.AddParameter("Speed", AnimatorControllerParameterType.Float);

        var sm = controller.layers[0].stateMachine;
        var state = sm.states.Select(s => s.state).FirstOrDefault(s => s.name == "Locomotion");
        if (state == null)
        {
            state = sm.AddState("Locomotion");
            sm.defaultState = state;
        }

        var tree = state.motion as BlendTree;
        if (tree == null)
        {
            tree = new BlendTree
            {
                name = "LocomotionBlend",
                blendType = BlendTreeType.Simple1D,
                blendParameter = "Speed",
                useAutomaticThresholds = false
            };
            AssetDatabase.AddObjectToAsset(tree, controller);
            state.motion = tree;
        }

        tree.children = new[]
        {
            new ChildMotion { motion = idle, threshold = 0f, timeScale = 1f },
            new ChildMotion { motion = walk, threshold = WalkThreshold, timeScale = 1f }
        };

        EditorUtility.SetDirty(controller);
        Debug.Log($"[FixPatientAnimators] Built {path} (idle={idle.name}, walk={walk.name})");
        return controller;
    }

    private static AnimationClip LoadClip(string fbxPath)
    {
        return AssetDatabase.LoadAllAssetsAtPath(fbxPath)
            .OfType<AnimationClip>()
            .FirstOrDefault(c => !c.name.StartsWith("__preview__"));
    }

    private static Avatar LoadAvatar(string fbxPath)
    {
        return AssetDatabase.LoadAllAssetsAtPath(fbxPath).OfType<Avatar>().FirstOrDefault();
    }
}
#endif
