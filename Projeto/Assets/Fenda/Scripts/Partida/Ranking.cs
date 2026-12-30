using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace Fenda
{
    /// <summary>Quanto vale cada coisa. Mexa aqui para mudar o peso do ranking.</summary>
    public static class Pontuacao
    {
        public const int PontoFraco = 40, Queda = 300, Levantar = 250, SemCair = 150, Vitoria = 5000;
        public const float ComboSegundos = 4.5f;

        public static int Valor(Bicho b) => b switch { Bicho.Carcereiro or Bicho.Compactador or Bicho.Xerife => 1500, Bicho.Espectro or Bicho.Antena or Bicho.Totem => 220, Bicho.Barril or Bicho.Mina or Bicho.Dinamiteiro => 60, Bicho.Brutamontes => 350, Bicho.Besteiro or Bicho.Robo or Bicho.Bandoleiro => 130, Bicho.Drone or Bicho.Cao or Bicho.Tatu => 120, _ => 100 };

        /// <summary>Cada abate seguido vale 10% a mais, até o triplo.</summary>
        public static float Vezes(int combo) => 1f + 0.1f * Mathf.Clamp(combo - 1, 0, 20);

        /// <param name="total">Quantas salas o grupo já limpou, contando todos os mundos.</param>
        public static int Sala(int total) => 300 + 60 * total;
        public static int Chefe(int world) => 3000 * world;

        /// <summary>Quem fecha a Fenda em menos de 1 hora ganha 4 pontos por segundo que sobrou.</summary>
        public static int Pressa(float seconds) => Mathf.Max(0, Mathf.RoundToInt(3600f - seconds)) * 4;

        public static string Escreve(int points) => points.ToString("#,0", System.Globalization.CultureInfo.InvariantCulture).Replace(",", ".");
    }

    /// <summary>Uma linha do ranking: uma run de uma pessoa.</summary>
    [Serializable]
    public sealed class Registro
    {
        public string id = "", nome = "", data = "", versao = "";
        public int classe, caminho = -1, nivel, pontos, mundo = 1, sala = 1, tempo, abates, jogadores = 1, fundo, perigo;
        public bool venceu;

        public string FoiAte => venceu ? fundo > 0 ? $"Fechou no fundo {fundo}" : "Fechou a Fenda" : $"{(fundo > 0 ? $"Fundo {fundo}, " : "")}{Mundo.Lugar(mundo)}, {(sala > Mundo.SalasPorMundo ? Mundo.DonoDoLugar(mundo) : "sala " + sala)}";
        public string Tempo => $"{tempo / 60}:{tempo % 60:00}";
        public string Estilo => caminho >= 0 && caminho < Dados.Caminhos ? $"{Dados.Nome[classe]} · {Dados.Caminho[classe, caminho]} {nivel}" : Dados.Nome[classe];
    }

    /// <summary>Tudo que uma pessoa já fez, somando as runs dela em qualquer versão do jogo.</summary>
    public sealed class Placar
    {
        public string Nome;
        public int Melhor, Runs, Vitorias, Abates, Tempo, Classe;
        public long Total;
        public string Horas => Tempo >= 3600 ? $"{Tempo / 3600} h {Tempo % 3600 / 60:00} min" : $"{Tempo / 60} min";
    }

    /// <summary>
    /// Os melhores resultados deste computador. O arquivo fica numa pasta que todas as versões do jogo dividem (LocalLow\A Fenda\Ranking),
    /// então atualizar não zera nada, e os recordes das versões antigas entram sozinhos. Quem joga na mesma sala troca as listas:
    /// o ranking da turma se espalha sem precisar de servidor.
    /// </summary>
    public static class Ranking
    {
        [Serializable] sealed class Arquivo { public List<Registro> linhas = new List<Registro>(); }

        const int Keep = 3000, Share = 60;
        static Arquivo s_file;
        /// <summary>Linhas de uma versão mais nova que esta não entende: ficam guardadas, sem aparecer.</summary>
        static readonly List<Registro> Estranhas = new List<Registro>();
        static List<Placar> s_players;

        /// <summary>Pasta de cada versão: LocalLow\A Fenda\(nome da versão).</summary>
        static string Raiz => Config.Argument("-rankingpasta") ?? Path.GetDirectoryName(Application.persistentDataPath);
        static bool Teste => Config.Argument("-config") != null && Config.Argument("-rankingpasta") == null;
        /// <summary>Onde ficam as coisas que não podem sumir numa atualização.</summary>
        public static string Pasta => Path.Combine(Raiz, "Ranking");
        static string FilePath => Teste ? Config.Argument("-config") + ".ranking.json" : Path.Combine(Pasta, "ranking.json");

        static Arquivo Ler(string path)
        {
            if (!File.Exists(path)) return null;
            var file = new Arquivo();
            JsonUtility.FromJsonOverwrite(File.ReadAllText(path), file);
            return file.linhas != null ? file : null;
        }

        /// <summary>Soma as linhas de um arquivo. Só lê: o original nunca muda.</summary>
        static int Somar(string path)
        {
            Arquivo file;
            try { file = Ler(path); }
            catch (Exception e) { Debug.LogWarning($"[RANKING] não deu para ler {path}: {e.Message}"); return -1; }
            if (file == null) return 0;
            int added = 0;
            var known = new HashSet<string>(s_file.linhas.ConvertAll(r => r.id));
            foreach (Registro r in file.linhas)
            {
                if (r == null || string.IsNullOrEmpty(r.id) || known.Contains(r.id)) continue;
                if (Limpo(r)) { s_file.linhas.Add(r); known.Add(r.id); added++; }
                else if (!Estranhas.Exists(x => x.id == r.id)) Estranhas.Add(r);
            }
            return added;
        }

        static List<Registro> Linhas
        {
            get
            {
                if (s_file != null) return s_file.linhas;
                s_file = new Arquivo();
                Estranhas.Clear();
                if (Somar(FilePath) < 0)
                {
                    // Não joga fora os recordes: guarda o arquivo estragado ao lado e volta para a cópia anterior.
                    try { File.Copy(FilePath, FilePath + ".estragado", true); } catch (Exception) { }
                    Somar(FilePath + ".copia");
                    s_pending = true;
                }
                if (!Teste)
                {
                    // O que outras versões do jogo guardaram na pasta delas.
                    int found = 0;
                    try { foreach (string folder in Directory.GetDirectories(Raiz)) if (folder != Pasta) found += Mathf.Max(0, Somar(Path.Combine(folder, "ranking.json"))); }
                    catch (Exception e) { Debug.LogWarning($"[RANKING] {e.Message}"); }
                    if (found > 0) { s_pending = true; Debug.Log($"[RANKING] {found} resultado(s) de outras versões entraram"); }
                }
                Ordena();
                return s_file.linhas;
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset() { s_file = null; s_players = null; s_pending = false; }

        static void Ordena()
        {
            s_file.linhas.Sort((a, b) => a.pontos != b.pontos ? b.pontos.CompareTo(a.pontos) : a.tempo.CompareTo(b.tempo));
            if (s_file.linhas.Count > Keep) s_file.linhas.RemoveRange(Keep, s_file.linhas.Count - Keep);
            s_players = null;
        }

        /// <summary>O que veio de outro computador passa por aqui antes de entrar.</summary>
        static bool Limpo(Registro r)
        {
            if (r == null || string.IsNullOrEmpty(r.id) || r.id.Length > 40 || r.pontos <= 0 || r.pontos > 100000000) return false;
            if (r.classe < 0 || r.classe >= Dados.Classes || r.caminho < -1 || r.mundo < 1 || r.mundo > 99) return false;
            r.nome = Config.CleanName(r.nome);
            r.nivel = Mathf.Clamp(r.nivel, 0, 4);
            r.fundo = Mathf.Clamp(r.fundo, 0, 99);
            r.perigo = Mathf.Clamp(r.perigo, 0, 2);
            r.sala = Mathf.Clamp(r.sala, 1, Mundo.SalasPorMundo + 1);
            r.tempo = Mathf.Clamp(r.tempo, 0, 359999);
            r.abates = Mathf.Clamp(r.abates, 0, 999999);
            r.jogadores = Mathf.Clamp(r.jogadores, 1, 99);
            r.data = (r.data ?? "").Length > 10 ? r.data.Substring(0, 10) : r.data ?? "";
            r.versao = (r.versao ?? "").Length > 12 ? r.versao.Substring(0, 12) : r.versao ?? "";
            return true;
        }

        static bool Junta(Registro r)
        {
            if (!Limpo(r) || Linhas.Exists(x => x.id == r.id)) return false;
            Linhas.Add(r);
            Ordena();
            return Linhas.Contains(r);
        }

        static void Salva()
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(FilePath));
                // Outra versão aberta ao mesmo tempo pode ter gravado: soma antes de escrever por cima.
                if (Somar(FilePath) > 0) Ordena();
                var all = new Arquivo();
                all.linhas.AddRange(s_file.linhas);
                all.linhas.AddRange(Estranhas);
                // Escreve ao lado e troca, para uma queda no meio não apagar os recordes. A versão anterior fica como cópia.
                string spare = FilePath + ".novo";
                File.WriteAllText(spare, JsonUtility.ToJson(all, true));
                if (File.Exists(FilePath)) File.Replace(spare, FilePath, FilePath + ".copia"); else File.Move(spare, FilePath);
            }
            catch (Exception e) { Debug.LogWarning($"Não deu para salvar o ranking: {e.Message}"); }
        }

        public static void Registrar(Registro r) { if (Junta(r)) Salva(); }

        /// <param name="grupo">0 todos, 1 sozinho, 2 em grupo.</param>
        public static List<Registro> Lista(int grupo) => grupo == 0 ? Linhas : Linhas.FindAll(r => r.jogadores == 1 == (grupo == 1));

        /// <summary>Uma linha por pessoa, da melhor run para a pior.</summary>
        public static List<Placar> Jogadores()
        {
            List<Registro> rows = Linhas;
            if (s_players != null) return s_players;
            var all = new Dictionary<string, Placar>(StringComparer.OrdinalIgnoreCase);
            var classes = new Dictionary<string, int[]>(StringComparer.OrdinalIgnoreCase);
            foreach (Registro r in rows)
            {
                if (!all.TryGetValue(r.nome, out Placar p)) { all[r.nome] = p = new Placar { Nome = r.nome }; classes[r.nome] = new int[Dados.Classes]; }
                p.Melhor = Mathf.Max(p.Melhor, r.pontos);
                p.Total += r.pontos; p.Runs++; p.Abates += r.abates; p.Tempo += r.tempo;
                if (r.venceu) p.Vitorias++;
                int[] count = classes[r.nome];
                if (++count[r.classe] > count[p.Classe]) p.Classe = r.classe;
            }
            s_players = new List<Placar>(all.Values);
            s_players.Sort((a, b) => a.Melhor != b.Melhor ? b.Melhor.CompareTo(a.Melhor) : b.Total.CompareTo(a.Total));
            return s_players;
        }

        /// <summary>Melhor resultado de um nome, sem contar a run indicada.</summary>
        public static int Melhor(string nome, string menos = null)
        {
            Registro best = Linhas.Find(r => r.id != menos && string.Equals(r.nome, nome, StringComparison.OrdinalIgnoreCase));
            return best != null ? best.pontos : 0;
        }

        public static int Posicao(string id) => Linhas.FindIndex(r => r.id == id) + 1;

        public static List<string> Exportar() => Linhas.GetRange(0, Mathf.Min(Share, Linhas.Count)).ConvertAll(r => JsonUtility.ToJson(r));

        static bool s_pending;

        public static void Importar(string line)
        {
            if (string.IsNullOrEmpty(line) || line.Length > 1000) return;
            try { s_pending |= Junta(JsonUtility.FromJson<Registro>(line)); }
            catch (ArgumentException) { }
        }

        /// <summary>Grava de uma vez o que chegou pela rede ou de outra versão.</summary>
        public static void Tick() { if (!s_pending) return; s_pending = false; Salva(); }
    }
}
