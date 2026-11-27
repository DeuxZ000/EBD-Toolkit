using Ubiq.Samples;
using UnityEngine;

/// <summary>
/// Hides the Ubiq avatar's hands for EVERY client (local and remote), leaving the
/// head and torso visible. Put this on the avatar prefab.
///
/// The hand GameObjects are deactivated (not just their renderers) because
/// FloatingAvatar re-enables the hand renderers whenever a pose arrives.
/// The local player's XR Toolkit controllers and ray are unaffected.
/// </summary>
public class HideAvatarHands : MonoBehaviour
{
    private void Start()
    {
        var floating = GetComponentInChildren<FloatingAvatar>(true);
        if (floating == null)
        {
            Debug.LogWarning("[HideAvatarHands] No FloatingAvatar found in children.");
            return;
        }

        if (floating.leftHand != null) floating.leftHand.gameObject.SetActive(false);
        if (floating.rightHand != null) floating.rightHand.gameObject.SetActive(false);

        Debug.Log("[HideAvatarHands] Avatar hands hidden.");
    }
}
