using Ubiq.Avatars;
using UnityEngine;
using Avatar = Ubiq.Avatars.Avatar;

/// <summary>
/// Adds an <see cref="AvatarNameTag"/> to every avatar (local + remote).
/// Auto-adds itself to UbiqNetwork if not present.
/// </summary>
public class AvatarNameTagManager : MonoBehaviour
{
    private AvatarManager manager;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        if (UnityEngine.Object.FindObjectOfType<AvatarNameTagManager>() != null) return;
        var ubiq = GameObject.Find("UbiqNetwork");
        if (ubiq != null) ubiq.AddComponent<AvatarNameTagManager>();
    }

    private void Start()
    {
        manager = AvatarManager.Find(this);
        if (manager == null)
        {
            Debug.LogWarning("[AvatarNameTagManager] No AvatarManager.");
            return;
        }

        manager.OnAvatarCreated.AddListener(OnAvatarCreated);
        foreach (var a in manager.Avatars) OnAvatarCreated(a);
    }

    private void OnAvatarCreated(Avatar avatar)
    {
        if (avatar == null) return;
        if (avatar.GetComponent<AvatarNameTag>() == null)
            avatar.gameObject.AddComponent<AvatarNameTag>();
    }
}
