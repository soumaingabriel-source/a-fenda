using System.Collections.Generic;
using UnityEngine;

namespace Fenda
{
    /// <summary>Várias gravações do mesmo som. Sorteia sem repetir a última e iguala o volume entre elas.</summary>
    public sealed class Recording
    {
        const float Target = 0.16f; // volume médio desejado, para um piso não soar mais alto que o outro

        static readonly Dictionary<string, Recording> Cache = new Dictionary<string, Recording>();

        readonly AudioClip[] _clips;
        readonly float[] _gains;
        int _last = -1;

        public int Count => _clips.Length;

        Recording(AudioClip[] clips, bool level)
        {
            _clips = clips;
            _gains = new float[clips.Length];
            for (int i = 0; i < clips.Length; i++) _gains[i] = level ? Mathf.Clamp(Target / Loudest(clips[i]), 0.1f, 6f) : 1f;
        }

        /// <param name="path">Pasta em Resources/Sons.</param>
        /// <param name="prefix">Começo do nome dos arquivos; vazio para a pasta toda.</param>
        public static Recording Get(string path, string prefix = "", bool level = false)
        {
            string key = path + "/" + prefix;
            if (Cache.TryGetValue(key, out Recording found)) return found;
            var clips = new List<AudioClip>(Resources.LoadAll<AudioClip>("Sons/" + path));
            clips.RemoveAll(clip => !clip.name.StartsWith(prefix, System.StringComparison.Ordinal));
            if (clips.Count == 0) Debug.LogError("Sem gravação em Sons/" + key);
            return Cache[key] = new Recording(clips.ToArray(), level);
        }

        public AudioClip Next(out float gain)
        {
            gain = 1f;
            if (_clips.Length == 0) return null;
            int pick = Random.Range(0, _clips.Length);
            if (pick == _last) pick = (pick + 1) % _clips.Length;
            _last = pick;
            gain = _gains[pick];
            return _clips[pick];
        }

        /// <summary>O trecho de 30 ms mais alto, que é o que o ouvido julga num som curto.</summary>
        static float Loudest(AudioClip clip)
        {
            var data = new float[clip.samples * clip.channels];
            if (!clip.GetData(data, 0)) return Target;
            int window = Mathf.Max(1, clip.frequency * clip.channels * 30 / 1000);
            float best = 1e-4f, sum = 0f;
            for (int i = 0; i < data.Length; i++)
            {
                sum += data[i] * data[i];
                if (i >= window) sum -= data[i - window] * data[i - window];
                if (i >= window - 1) best = Mathf.Max(best, sum / window);
            }
            return Mathf.Sqrt(best);
        }
    }
}
