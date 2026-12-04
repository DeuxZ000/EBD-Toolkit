using System;
using UnityEngine;

/// <summary>
/// Test-time role composition override.
///
/// Lets you change the number of doctors / nurses / coordinators from the page
/// URL, without editing the scene or rebuilding:
///
///   ?roles=1,1,0        doctor,nurse,coordinator
///   ?participants=2     1 doctor + 1 nurse
///   ?participants=3     1 doctor + 1 nurse + 1 coordinator
///   ?participants=4     2 doctors + 2 nurses
///   ?participants=5     2 doctors + 2 nurses + 1 coordinator
///
/// Runs after the scene Awake (RoleManager.Instance is set) and before Start,
/// so the peer-count check uses the overridden composition.
/// </summary>
public static class RoleCountOverride
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Apply()
    {
        var manager = RoleManager.Instance;
        if (manager == null)
        {
            manager = UnityEngine.Object.FindObjectOfType<RoleManager>();
            if (manager == null) return;
        }

        var url = Application.absoluteURL;
        var roles = GetParam(url, "roles");
        var participants = GetParam(url, "participants");

        var d = manager.doctorCount;
        var n = manager.nurseCount;
        var c = manager.coordinatorCount;
        var changed = false;

        if (!string.IsNullOrEmpty(roles))
        {
            var parts = roles.Split(',');
            if (parts.Length >= 2 &&
                int.TryParse(parts[0], out d) &&
                int.TryParse(parts[1], out n))
            {
                c = parts.Length >= 3 && int.TryParse(parts[2], out var parsedC) ? parsedC : 0;
                changed = true;
            }
        }
        else if (!string.IsNullOrEmpty(participants) && int.TryParse(participants, out var total))
        {
            switch (total)
            {
                case 2: d = 1; n = 1; c = 0; break;
                case 3: d = 1; n = 1; c = 1; break;
                case 4: d = 2; n = 2; c = 0; break;
                case 5: d = 2; n = 2; c = 1; break;
                default:
                    if (total <= 0) return;
                    d = Mathf.Max(1, total / 2);
                    n = Mathf.Max(1, total - d);
                    c = 0;
                    break;
            }
            changed = true;
        }

        if (!changed) return;

        manager.doctorCount = d;
        manager.nurseCount = n;
        manager.coordinatorCount = c;

        Debug.Log($"[RoleCountOverride] composition = {d} doctors + {n} nurses + {c} coordinators " +
                  $"(required {manager.RequiredParticipants})");
    }

    private static string GetParam(string url, string key)
    {
        var q = url.IndexOf('?');
        if (q < 0) return null;

        foreach (var pair in url.Substring(q + 1).Split('&'))
        {
            var kv = pair.Split('=');
            if (kv.Length != 2) continue;
            if (!string.Equals(kv[0], key, StringComparison.OrdinalIgnoreCase)) continue;
            return Uri.UnescapeDataString(kv[1]);
        }

        return null;
    }
}
