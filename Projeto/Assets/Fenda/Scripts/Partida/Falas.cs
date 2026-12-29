using System.Collections.Generic;
using System.IO;
using UnityEngine;
using Random = UnityEngine.Random;

namespace Fenda
{
    /// <summary>Falas curtas em texto, lidas de StreamingAssets/falas.txt.</summary>
    public static class Falas
    {
        const float PersonInterval = 7f, GroupInterval = 2.2f;

        public sealed class Balao { public string Texto; public float Desde, Dura; }

        static Dictionary<string, List<string>> s_lines;
        static readonly Dictionary<string, int> LastPick = new Dictionary<string, int>();
        public static readonly Dictionary<Jogador, Balao> Baloes = new Dictionary<Jogador, Balao>();
        static readonly Dictionary<ulong, float> LastBy = new Dictionary<ulong, float>();
        static readonly HashSet<string> Seen = new HashSet<string>();
        static float s_last = -10f, s_nextLook;

        static void Load()
        {
            s_lines = new Dictionary<string, List<string>>();
            string file = Path.Combine(Application.streamingAssetsPath, "falas.txt");
            if (!File.Exists(file)) { Debug.LogWarning("falas.txt não encontrado: o jogo segue sem falas."); return; }
            string who = "";
            foreach (string raw in File.ReadAllLines(file))
            {
                string line = raw.Trim();
                if (line.Length == 0 || line[0] == '#') continue;
                if (line[0] == '[') { who = line.Trim('[', ']', ' ').ToLowerInvariant(); continue; }
                int cut = line.IndexOf('|');
                if (cut < 1) continue;
                string key = who + "/" + line.Substring(0, cut).Trim().ToLowerInvariant();
                if (!s_lines.TryGetValue(key, out List<string> list)) s_lines[key] = list = new List<string>();
                string text = line.Substring(cut + 1).Trim();
                list.Add(text.Length > 160 ? text.Substring(0, 160) : text);
            }
        }

        public static int Quantas(Classe c)
        {
            if (s_lines == null) Load();
            int n = 0;
            foreach (KeyValuePair<string, List<string>> e in s_lines) if (e.Key.StartsWith(Dados.Chave[(int)c] + "/")) n += e.Value.Count;
            return n;
        }

        public static string Escolher(Classe c, string evento)
        {
            if (s_lines == null) Load();
            if (c == Classe.Nenhuma || !s_lines.TryGetValue(Dados.Chave[(int)c] + "/" + evento, out List<string> list) || list.Count == 0) return null;
            string key = c + evento;
            int pick = Random.Range(0, list.Count);
            if (list.Count > 1 && LastPick.TryGetValue(key, out int before) && before == pick) pick = (pick + 1) % list.Count;
            LastPick[key] = pick;
            return list[pick];
        }

        /// <summary>Intervalo mínimo entre falas. Nível 4 e chefe furam a fila.</summary>
        public static bool PodeFalar(Jogador p, string evento)
        {
            bool urgent = evento == "nivel4" || evento.StartsWith("chefe");
            if (!urgent && (Time.time - s_last < GroupInterval || LastBy.TryGetValue(p.OwnerClientId, out float mine) && Time.time - mine < PersonInterval)) return false;
            return true;
        }

        public static void Mostrar(Jogador p, string text)
        {
            if (p == null) return;
            s_last = Time.time;
            LastBy[p.OwnerClientId] = Time.time;
            Baloes[p] = new Balao { Texto = text, Desde = Time.time, Dura = 2.2f + text.Length * 0.045f };
            Sfx.At(p.Peito, ProceduralAudio.RadioTick(), 0.35f, 20f, 1f + (int)(byte)p.Classe * 0.12f);
        }

        /// <summary>Quem vê um tipo de inimigo pela primeira vez na run comenta.</summary>
        public static void Tick()
        {
            Partida match = Partida.Atual;
            if (match == null || match.Fase.Value == Fase.Lobby) { Seen.Clear(); return; }
            Jogador me = Jogador.Local;
            if (me == null || !me.Vivo || match.Fase.Value != Fase.Luta || Time.time < s_nextLook) return;
            s_nextLook = Time.time + 0.3f;
            foreach (Inimigo e in Inimigo.Todos)
            {
                string evento = "ver " + e.Dados.Fala;
                if (e.Chefe || Seen.Contains(evento) || !e.Vivo) continue;
                Vector3 to = e.Centro - me.Olho;
                if (to.magnitude > 28f || Vector3.Angle(me.Mira, to) > 32f || Physics.Linecast(me.Olho, e.Centro, Camadas.Solido)) continue;
                if (!PodeFalar(me, evento)) return;
                Seen.Add(evento);
                string text = Escolher(me.Classe, evento);
                if (text != null) me.FalarRpc(new Unity.Collections.FixedString512Bytes(text));
                return;
            }
        }
    }
}
