using UnityEngine;

/// <summary>
/// Central information-visibility policy.
///
/// The experiment depends on information asymmetry: doctors and nurses only see
/// their own task and their own clinical data, while the coordinator sees the
/// global board. Anything across roles has to be communicated by people.
/// </summary>
public static class RoleInfoPolicy
{
    /// <summary>Current local role, or null while roles have not been assigned.</summary>
    public static PlayerRole? LocalRole
    {
        get
        {
            var rm = RoleManager.Instance;
            if (rm == null || !rm.RoleAssigned) return null;
            return rm.LocalRole;
        }
    }

    public static bool IsCoordinator => LocalRole == PlayerRole.Coordinator;

    /// <summary>
    /// Only the coordinator sees the global bed/task overview. Before roles are
    /// assigned the board stays visible so the scene does not look broken.
    /// </summary>
    public static bool CanSeeGlobalOverview
    {
        get
        {
            var role = LocalRole;
            if (role == null) return true;
            return role == PlayerRole.Coordinator;
        }
    }

    /// <summary>Role responsible for a step. Step 5 is shared by doctor and nurse.</summary>
    public static PlayerRole OwnerOf(int step)
    {
        switch (step)
        {
            case 1: return PlayerRole.Nurse;
            case 2: return PlayerRole.Nurse;
            case 3: return PlayerRole.Doctor;
            case 4: return PlayerRole.Nurse;
            case 5: return PlayerRole.Doctor; // doctor gives the order; nurse executes
            case 6: return PlayerRole.Nurse;
            case 7: return PlayerRole.Doctor;
            case 8: return PlayerRole.Nurse;
            default: return PlayerRole.Nurse;
        }
    }

    public static bool StepIsShared(int step) => step == 5;

    /// <summary>Short owner label for HUD text: "Doctor", "Nurse", "Doctor + Nurse".</summary>
    public static string OwnerLabel(int step)
    {
        if (StepIsShared(step)) return "Doctor + Nurse";
        return OwnerOf(step) == PlayerRole.Doctor ? "Doctor" : "Nurse";
    }
}
