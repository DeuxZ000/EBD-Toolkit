using System;
using Ubiq.Networking;
using UnityEngine;

/// <summary>
/// WebGL endpoint bootstrap.
///
/// A browser cannot use Ubiq's TCP connection, and a tunnel/domain changes its
/// hostname every time. This script rewrites every loaded ConnectionDefinition to
/// the page's own WSS endpoint before RoomClient starts:
///
///   https://abc.trycloudflare.com/          -> wss://abc.trycloudflare.com:443
///   https://page/?ws=other.example.com      -> wss://other.example.com:443
///   https://page/?ws=host:8443              -> wss://host:8443
///
/// It only runs in a WebGL player, so the Editor/Windows setup is untouched.
/// </summary>
public static class WebGLEndpointBootstrap
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Apply()
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        var page = Application.absoluteURL;
        var host = "";
        var port = "443";

        // Optional override: ?ws=host or ?ws=host:port or ?ws=wss://host:port
        var queryIndex = page.IndexOf('?');
        if (queryIndex >= 0)
        {
            var query = page.Substring(queryIndex + 1);
            foreach (var pair in query.Split('&'))
            {
                var kv = pair.Split('=');
                if (kv.Length != 2) continue;
                if (kv[0] != "ws" && kv[0] != "wss") continue;

                var value = Uri.UnescapeDataString(kv[1]);
                if (value.StartsWith("wss://", StringComparison.OrdinalIgnoreCase))
                    value = value.Substring(6);
                else if (value.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
                    value = value.Substring(8);

                var colon = value.LastIndexOf(':');
                if (colon > 0)
                {
                    host = value.Substring(0, colon);
                    port = value.Substring(colon + 1);
                }
                else
                {
                    host = value;
                }

                if (value.EndsWith("/"))
                    host = host.TrimEnd('/');
            }
        }

        // Default: same origin as the page.
        if (string.IsNullOrEmpty(host))
        {
            try { host = new Uri(page).Host; }
            catch { host = ""; }
        }

        if (string.IsNullOrEmpty(host))
        {
            Debug.LogError("[WebGLEndpoint] Could not determine the page host.");
            return;
        }

        var definitions = Resources.FindObjectsOfTypeAll<ConnectionDefinition>();
        foreach (var definition in definitions)
        {
            definition.type = ConnectionType.WebSocket;
            definition.sendToIp = host;
            definition.sendToPort = port;
            Debug.Log($"[WebGLEndpoint] {definition.name} -> wss://{host}:{port}");
        }

        if (definitions.Length == 0)
            Debug.LogWarning("[WebGLEndpoint] No ConnectionDefinition loaded; check RoomClient.servers.");
#endif
    }
}
