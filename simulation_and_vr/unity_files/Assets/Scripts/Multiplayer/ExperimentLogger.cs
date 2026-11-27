using System;
using System.IO;
using UnityEngine;

/// <summary>
/// Minimal CSV event logger. Appends one line per event to
/// Application.persistentDataPath/experiment_events.csv.
/// </summary>
public static class ExperimentLogger
{
    private static string filePath;

    private static string FilePath
    {
        get
        {
            if (filePath == null)
            {
                filePath = Path.Combine(Application.persistentDataPath, "experiment_events.csv");
                if (!File.Exists(filePath))
                    File.AppendAllText(filePath, "timestamp_ms,session,role,event,detail\n");
            }
            return filePath;
        }
    }

    public static void Log(string eventType, string detail = "")
    {
        var ms = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        var role = RoleManager.Instance != null && RoleManager.Instance.RoleAssigned
            ? RoleManager.Instance.LocalRole.ToString()
            : "None";
        var line = $"{ms},{role},{eventType},{Escape(detail)}\n";
        try { File.AppendAllText(FilePath, line); }
        catch (Exception e) { Debug.LogWarning($"[ExperimentLogger] {e.Message}"); }
        Debug.Log($"[Event] {eventType} | {detail}");
    }

    private static string Escape(string s)
    {
        if (string.IsNullOrEmpty(s)) return "";
        return s.Replace(",", ";").Replace("\n", " ").Replace("\r", " ");
    }
}
