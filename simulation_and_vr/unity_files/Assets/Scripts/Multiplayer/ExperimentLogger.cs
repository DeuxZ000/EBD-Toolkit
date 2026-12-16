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
        if (!Database.DataCollectionEnabled) return;

        var ms = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        var role = "None";
        if (RoleManager.Instance != null && RoleManager.Instance.RoleAssigned)
        {
            // Use the numbered label ("Doctor 1", "Nurse 2") so data from several
            // participants sharing a role can still be told apart.
            role = string.IsNullOrEmpty(RoleManager.Instance.LocalLabel)
                ? RoleManager.Instance.LocalRole.ToString()
                : RoleManager.Instance.LocalLabel;
        }
        var line = $"{ms},{Escape(SessionLabel())},{role},{eventType},{Escape(detail)}\n";
        try { File.AppendAllText(FilePath, line); }
        catch (Exception e) { Debug.LogWarning($"[ExperimentLogger] {e.Message}"); }
        Debug.Log($"[Event] {eventType} | {detail}");
    }

    private static string SessionLabel()
    {
        if (!string.IsNullOrEmpty(Database.SessionId)) return Database.SessionId;
        if (!string.IsNullOrEmpty(Database.ExperimentId)) return Database.ExperimentId;
        return "";
    }

    private static string Escape(string s)
    {
        if (string.IsNullOrEmpty(s)) return "";
        return s.Replace(",", ";").Replace("\n", " ").Replace("\r", " ");
    }
}
