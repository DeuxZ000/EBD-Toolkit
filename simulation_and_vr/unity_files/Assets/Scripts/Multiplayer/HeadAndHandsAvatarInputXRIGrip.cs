using Ubiq;
using Ubiq.Avatars;
using UnityEngine;
using UnityEngine.InputSystem.XR;
using Unity.XR.CoreUtils;

/// <summary>
/// Feeds the local Ubiq avatar the XR controller's GRIP (device) pose instead of the
/// controller transform, which in this project is driven by the aim/pointer pose and
/// makes the hands look like a "zombie".
///
/// Use this INSTEAD of Ubiq's HeadAndHandsAvatarInputXRI (disable that component).
/// </summary>
public class HeadAndHandsAvatarInputXRIGrip : MonoBehaviour, IHeadAndHandsInput
{
    [Tooltip("Higher priority wins if multiple inputs of the same type exist.")]
    [SerializeField] private int _priority = 10;

    public int priority
    {
        get => _priority;
        set => _priority = value;
    }

    [Tooltip("Optional. If null, found automatically at Start.")]
    public XROrigin xrOrigin;

    public bool active => isActiveAndEnabled;

    private AvatarManager avatarManager;
    private Camera cam;

    private void Start()
    {
        avatarManager = AvatarManager.Find(this);
        if (avatarManager == null)
        {
            Debug.LogWarning("[GripInput] No AvatarManager found; disabled.");
            enabled = false;
            return;
        }

        if (xrOrigin == null) xrOrigin = FindObjectOfType<XROrigin>();
        cam = xrOrigin != null ? xrOrigin.Camera : Camera.main;

        avatarManager.input.Add((IHeadAndHandsInput)this);
        Debug.Log("[GripInput] Added XR grip pose input to the AvatarManager.");
    }

    private void OnDestroy()
    {
        if (avatarManager != null)
            avatarManager.input.Remove((IHeadAndHandsInput)this);
    }

    public InputVar<Pose> head
    {
        get
        {
            if (cam == null) return InputVar<Pose>.invalid;
            cam.transform.GetPositionAndRotation(out var p, out var r);
            return new InputVar<Pose>(new Pose(p, r));
        }
    }

    public InputVar<Pose> leftHand => HandPose(XRController.leftHand);
    public InputVar<Pose> rightHand => HandPose(XRController.rightHand);

    // Grip/fist is not used by the floating avatar; keep it invalid.
    public InputVar<float> leftGrip => InputVar<float>.invalid;
    public InputVar<float> rightGrip => InputVar<float>.invalid;

    private static InputVar<Pose> HandPose(XRController device)
    {
        if (device == null || !device.added) return InputVar<Pose>.invalid;
        var pos = device.devicePosition.ReadValue();
        var rot = device.deviceRotation.ReadValue();
        return new InputVar<Pose>(new Pose(pos, rot));
    }
}
