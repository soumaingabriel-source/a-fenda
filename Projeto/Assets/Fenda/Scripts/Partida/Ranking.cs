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

        public static int Valor(Bicho b) => b switch { Bicho.Carcereiro or Bicho.Compactador => 1500, Bicho.Espectro or Bicho.Antena => 220, Bicho.Barril or Bicho.Mina => 60, Bicho.Brutamontes => 350, Bicho.Besteiro or Bicho.Robo => 130, Bicho.Drone or Bicho.Cao => 120, _ => 100 };

        /// <summary>Cada abate seguido vale 10% a mais, até o triplo.</summary>
        public static float Vezes(int combo) => 1f + 0.1f * Mathf.Clamp(combo - 1, 0, 20);

        /// <param name="total">Quantas salas o grupo já limpou, contando os dois mundos.</param>
        public static int Sala(int total) => 300 + 60 * total;
        public static int Chefe(int world) => 3000 * world;

        /// <summary>Quem fecha a Fenda em menos de 30 minutos ganha 4 pontos por segundo que sobrou.</summary>
        public static int Pressa(float seconds) => Mathf.Max(0, Mathf.RoundToInt(1800f - seconds)) * 4;

        public static string Escreve(int points) => points.ToString("#,0", System.Globalization.CultureInfo.InvariantCulture).Replace(",", ".");
    }

    /// <summary>Uma linha do ranking: uma run de uma pessoa.</summary>
    [Serializable]
    public sealed class Registro
    {
        public string id = "", nome = "", data = "";
        public int classe, caminho = -1, nivel, pontos, mundo = 1, sala = 1, tempo, abates, jogadores = 1, fundo, perigo;
        public bool venceu;

        public string FoiAte => venceu ? fundo > 0 ? $"Fechou no fundo {fundo}" : "Fechou a Fenda" : $"{(fundo > 0 ? $"Fundo {fundo}, " : "")}{(mundo == 2 ? "Cidade" : "Castelo")}, {(sala > Mundo.SalasPorMundo ? mundo == 2 ? "Guindaste" : "Rei" : "sala " + sala)}";
        public string Tempo => $"{tempo / 60}:{tempo % 60:00}";
        public string Estilo => caminho >= 0 ? $"{Dados.Nome[classe]} · {Dados.Caminho[classe, caminho]} {nivel}" : Dados.Nome[classe];
    }

    /// <summary>
    /// Os melhores resultados, guardados neste computador em ranking.json. Quem joga na mesma sala troca as listas,
    /// então o ranking da turma se espalha sem precisar de servidor.
    /// </summary>
    public static class Ranking
    {
        [Serializable] sealed class Arquivo { public List<Registro> linhas = new List<Registro>(); }

        const int Keep = 300, Share = 40;
        static Arquivo s_file;
        static string FilePath => Config.Argument("-config") is string test ? test + ".ranking.json" : Path.Combine(Application.persistentDataPath, "ranking.json");

        static List<Registro> Linhas
        {
            get
            {
                if (s_file != null) return s_file.linhas;
                s_file = new Arquivo();
                try { if (File.Exists(FilePath)) JsonUtility.FromJsonOverwrite(File.ReadAllText(FilePath), s_file); }
                catch (Exception e)
                {
                    // Não joga fora os recordes: guarda o arquivo estragado ao lado.
                    Debug.LogWarning($"Ranking ilegível, começando outro: {e.Message}");
                    try { File.Copy(FilePath, FilePath + ".estragado", true); } catch (Exception) { }
                    s_file = new Arquivo();
                }
                s_file.linhas ??= new List<Registro>();
                s_file.linhas.RemoveAll(r => !Limpo(r));
                Ordena();
                return s_file.linhas;
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset() => s_file = null;

        static void Ordena() => s_file.linhas.Sort((a, b) => a.pontos != b.pontos ? b.pontos.CompareTo(a.pontos) : a.tempo.CompareTo(b.tempo));

        /// <summary>O que veio de outro computador passa por aqui antes de entrar.</summary>
        static bool Limpo(Registro r)
        {
            if (r == null || string.IsNullOrEmpty(r.id) || r.id.Length > 40 || r.pontos <= 0 || r.pontos > 10000000) return false;
            if (r.classe < 0 || r.classe >= Dados.Classes || r.caminho < -1 || r.caminho >= Dados.Caminhos || r.mundo < 1 || r.mundo > 2) return false;
            r.nome = Config.CleanName(r.nome);
            r.nivel = Mathf.Clamp(r.nivel, 0, 4);
            r.fundo = Mathf.Clamp(r.fundo, 0, 99);
            r.perigo = Mathf.Clamp(r.perigo, 0, 2);
            r.sala = Mathf.Clamp(r.sala, 1, Mundo.SalasPorMundo + 1);
            r.tempo = Mathf.Clamp(r.tempo, 0, 359999);
            r.jogadores = Mathf.Clamp(r.jogadores, 1, Sessao.MaxPlayers);
            r.data = (r.data ?? "").Length > 10 ? r.data.Substring(0, 10) : r.data ?? "";
            return true;
        }

        static bool Junta(Registro r)
        {
            if (!Limpo(r) || Linhas.Exists(x => x.id == r.id)) return false;
            Linhas.Add(r);
            Ordena();
            if (Linhas.Count > Keep) Linhas.RemoveRange(Keep, Linhas.Count - Keep);
            return Linhas.Contains(r);
        }

        static void Salva()
        {
            try
            {
                // Escreve ao lado e troca, para uma queda no meio não apagar os recordes.
                string spare = FilePath + ".novo";
                File.WriteAllText(spare, JsonUtility.ToJson(s_file, true));
                if (File.Exists(FilePath)) File.Replace(spare, FilePath, null); else File.Move(spare, FilePath);
            }
            catch (Exception e) { Debug.LogWarning($"Não deu para salvar o ranking: {e.Message}"); }
        }

        public static void Registrar(Registro r) { if (Junta(r)) Salva(); }

        /// <param name="grupo">0 todos, 1 sozinho, 2 em grupo.</param>
        public static List<Registro> Lista(int grupo) => grupo == 0 ? Linhas : Linhas.FindAll(r => r.jogadores == 1 == (grupo == 1));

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

        /// <summary>Grava de uma vez o que chegou pela rede.</summary>
        public static void Tick() { if (!s_pending) return; s_pending = false; Salva(); }
    }
}
