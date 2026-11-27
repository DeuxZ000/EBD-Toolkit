using UnityEngine;

/// <summary>
/// Emergency Department background ambience.
/// Assign an AudioClip to `clip` to use your own recording (recommended), or leave
/// it empty to generate a simple loop (room tone + monitor beeps + occasional chime).
/// Plays on a looping AudioSource at low volume (2D by default).
/// </summary>
public class EDAmbience : MonoBehaviour
{
    [Tooltip("Your own ambience clip (looping). Leave empty to use the generated placeholder.")]
    public AudioClip clip;

    [Range(0f, 1f)] public float volume = 0.15f;
    [Tooltip("When true the ambience is spatialised at this object's position.")]
    public bool spatial = false;
    public bool generateIfMissing = true;

    private AudioSource source;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        if (UnityEngine.Object.FindObjectOfType<EDAmbience>() != null) return;

        var ubiq = GameObject.Find("UbiqNetwork");
        if (ubiq != null)
            ubiq.AddComponent<EDAmbience>();
        else
            new GameObject("ED Ambience").AddComponent<EDAmbience>();
    }

    private void Start()
    {
        source = GetComponent<AudioSource>();
        if (source == null) source = gameObject.AddComponent<AudioSource>();
        source.loop = true;
        source.playOnAwake = false;
        source.volume = volume;
        source.spatialBlend = spatial ? 1f : 0f;

        var c = clip != null ? clip : (generateIfMissing ? Generate() : null);
        if (c == null)
        {
            Debug.LogWarning("[EDAmbience] No clip assigned and generation disabled.");
            return;
        }

        source.clip = c;
        source.Play();
    }

    private AudioClip Generate()
    {
        const int rate = 44100;
        const int seconds = 60;
        var samples = new float[rate * seconds];
        var rng = new System.Random(12345);

        // Low room tone (filtered noise).
        float brown = 0f;
        for (var i = 0; i < samples.Length; i++)
        {
            var white = (float)(rng.NextDouble() * 2.0 - 1.0);
            brown = (brown + 0.02f * white) / 1.02f;
            samples[i] = brown * 0.12f;
        }

        // Monitor beeps every 2-5 s.
        var t = rate * 2;
        while (t < samples.Length - rate)
        {
            var beepLen = rate / 8; // 0.125 s
            var freq = rng.Next(2) == 0 ? 880f : 660f;
            for (var i = 0; i < beepLen && t + i < samples.Length; i++)
            {
                var env = Mathf.Sin(Mathf.PI * i / beepLen);
                samples[t + i] += Mathf.Sin(2f * Mathf.PI * freq * i / rate) * 0.05f * env;
            }
            t += rate * (2 + rng.Next(4));
        }

        // Distant PA chime every ~30 s.
        for (var k = 0; k < seconds / 30; k++)
        {
            var start = k * 30 * rate + rate * 5 + rng.Next(rate * 5);
            var len = rate / 3;
            for (var i = 0; i < len && start + i < samples.Length; i++)
            {
                var env = Mathf.Sin(Mathf.PI * i / len);
                var f = i < len / 2 ? 523f : 659f;
                samples[start + i] += Mathf.Sin(2f * Mathf.PI * f * i / rate) * 0.035f * env;
            }
        }

        var generated = AudioClip.Create("ED Ambience (generated)", samples.Length, 1, rate, false);
        generated.SetData(samples, 0);
        return generated;
    }
}
