using Ubiq.Avatars;
using Ubiq.Samples;
using UnityEngine;
using Avatar = Ubiq.Avatars.Avatar;

/// <summary>
/// Hides the hands of every avatar (local and remote) while keeping the head and
/// torso visible. Independent of which prefab the AvatarManager uses.
///
/// The local avatar's head will be at the camera; if it blocks the view you can
/// disable showing it again by hiding the local head in this component.
/// </summary>
public class AvatarVisibilityManager : MonoBehaviour
{
    [Tooltip("Hide the hands of all avatars (local and remote). Head and torso stay visible.")]
    public bool hideHands = true;

    private AvatarManager manager;

    /// <summary>
    /// Fallback: if this component was not added to the scene, add it to the
    /// networked root automatically when entering Play.
    /// </summary>
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        if (Object.FindObjectOfType<AvatarVisibilityManager>() != null) return;

        var ubiq = GameObject.Find("UbiqNetwork");
        if (ubiq != null)
        {
            ubiq.AddComponent<AvatarVisibilityManager>();
            Debug.Log("[AvatarVisibilityManager] Auto-added to UbiqNetwork.");
        }
    }

    private void Start()
    {
        manager = AvatarManager.Find(this);
        if (manager == null)
        {
            Debug.LogWarning("[AvatarVisibilityManager] No AvatarManager found.");
            return;
        }

        manager.OnAvatarCreated.AddListener(OnAvatarCreated);

        foreach (var a in manager.Avatars) OnAvatarCreated(a);
        if (manager.LocalAvatar != null) OnAvatarCreated(manager.LocalAvatar);
    }

    private void OnAvatarCreated(Avatar avatar)
    {
        if (avatar == null || !hideHands) return;

        var floating = avatar.GetComponentInChildren<FloatingAvatar>(true);
        if (floating == null) return;

        // Deactivate the hand GameObjects (FloatingAvatar re-enables their renderers).
        if (floating.leftHand != null) floating.leftHand.gameObject.SetActive(false);
        if (floating.rightHand != null) floating.rightHand.gameObject.SetActive(false);
    }
}
