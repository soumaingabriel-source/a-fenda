using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace Fenda
{
    /// <summary>Conquistas e números da vida toda, guardados neste computador em conquistas.json.</summary>
    public static class Conquistas
    {
        public sealed class Item { public string Id, Nome, Texto; public Item(string id, string name, string text) { Id = id; Nome = name; Texto = text; } }

        [Serializable] sealed class Arquivo { public List<string> feitas = new List<string>(); public int runs, vitorias, abates, desafios, melhorCombo, tempo, melhorPontos, fundo, classes; }

        public static readonly Item[] Todas =
        {
            new Item("tombo", "Primeiro tombo", "Termine uma run, do jeito que der."),
            new Item("rei", "Cabeça a prêmio", "Derrote o Rei sem Cabeça."),
            new Item("guindaste", "Peso morto", "Derrote o Guindaste."),
            new Item("escorpiao", "Inseticida", "Derrote o Escorpião."),
            new Item("fechou", "Fechado para balanço", "Feche a Fenda."),
            new Item("fundo", "Mais embaixo", "Escolha ir mais fundo e chegue lá."),
            new Item("fundo3", "Fundo do poço", "Chegue ao fundo 3."),
            new Item("dificil", "Casca grossa", "Derrote o Escorpião no Difícil."),
            new Item("pesadelo", "Insônia", "Derrote o Escorpião no Pesadelo."),
            new Item("combo15", "Sem respirar", "20 abates seguidos."),
            new Item("combo40", "Linha de produção", "80 abates seguidos."),
            new Item("nivel4", "Especialista", "Leve um caminho até o nível 4."),
            new Item("reliquias", "Acumulador", "Tenha 8 relíquias na mesma run."),
            new Item("pacto", "Li e concordo", "Aceite o Pacto ruim."),
            new Item("desafios", "Exibido", "Cumpra 25 desafios."),
            new Item("segredo", "Amigo do gnomo", "Abra uma sala secreta."),
            new Item("beco", "Beco com saída", "Vença uma emboscada."),
            new Item("raiva", "Persona non grata", "Deixe a Fenda no nível \"A Fenda te odeia\"."),
            new Item("abates1000", "Cinco mil e um esqueletos", "5.000 abates somando todas as runs."),
            new Item("pontos", "Um quarto de milhão", "Faça 250.000 pontos numa run."),
            new Item("classes", "Crise de identidade", "Termine uma run com cada classe."),
            new Item("turma", "Ninguém solta a mão", "Feche a Fenda em grupo.")
        };

        static Arquivo s_file;
        static readonly Queue<Item> s_queue = new Queue<Item>();
        static Item s_now;
        static float s_since;

        static string FilePath => Config.Argument("-config") is string test ? test + ".conquistas.json" : Path.Combine(Ranking.Pasta, "conquistas.json");
        /// <summary>Onde a 0.3.0 guardava: serve de ponto de partida na primeira vez.</summary>
        static string Antigo => Path.Combine(Application.persistentDataPath, "conquistas.json");

        static Arquivo F
        {
            get
            {
                if (s_file != null) return s_file;
                s_file = new Arquivo();
                string from = File.Exists(FilePath) || Config.Argument("-config") != null ? FilePath : Antigo;
                try { if (File.Exists(from)) JsonUtility.FromJsonOverwrite(File.ReadAllText(from), s_file); }
                catch (Exception e) { Debug.LogWarning($"Conquistas ilegíveis, começando de novo: {e.Message}"); s_file = new Arquivo(); }
                s_file.feitas ??= new List<string>();
                return s_file;
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset() { s_file = null; s_queue.Clear(); s_now = null; }

        static void Salvar()
        {
            try { Directory.CreateDirectory(Path.GetDirectoryName(FilePath)); File.WriteAllText(FilePath, JsonUtility.ToJson(F, true)); }
            catch (Exception e) { Debug.LogWarning($"Não deu para salvar as conquistas: {e.Message}"); }
        }

        /// <summary>Run de teste (menu F1) não conta.</summary>
        static bool Vale => Partida.Atual != null && !Partida.Atual.DeTeste.Value;
        public static bool Tem(string id) => F.feitas.Contains(id);
        public static int Quantas => F.feitas.Count;

        static void Ganha(string id)
        {
            if (Tem(id)) return;
            Item item = Array.Find(Todas, i => i.Id == id);
            if (item == null) return;
            F.feitas.Add(id);
            s_queue.Enqueue(item);
            Debug.Log("[CONQUISTA] " + item.Nome);
            Salvar();
        }

        public static void Combo(int combo)
        {
            if (!Vale) return;
            F.melhorCombo = Mathf.Max(F.melhorCombo, combo);
            if (combo >= 20) Ganha("combo15");
            if (combo >= 80) Ganha("combo40");
        }

        public static void Abates(int count) { if (!Vale) return; F.abates += count; if (F.abates >= 5000) Ganha("abates1000"); }
        public static void Desafio() { if (!Vale) return; F.desafios++; if (F.desafios >= 25) Ganha("desafios"); }

        public static void Pegou(Melhoria m, Ficha f)
        {
            if (!Vale) return;
            if (m == Melhoria.Pacto) Ganha("pacto");
            if (f.Reliquias >= 8) Ganha("reliquias");
            if (f.Level >= 4) Ganha("nivel4");
        }

        public static void Entrou(int world, int deep)
        {
            if (!Vale) return;
            if (world == 2) Ganha("rei");
            if (world == 3) Ganha("guindaste");
            F.fundo = Mathf.Max(F.fundo, deep);
            if (deep >= 1) Ganha("fundo");
            if (deep >= 3) Ganha("fundo3");
        }

        /// <summary>Alguma coisa abriu no mapa: sala sem saída, parede falsa ou baú.</summary>
        public static void Abriu(int before, int now)
        {
            if (!Vale) return;
            int fresh = now & ~before;
            if ((fresh & 0xFF) != 0) Ganha("beco");
            if ((fresh & 0xFF0000) != 0) Ganha("segredo");
        }

        public static void Raiva(int level) { if (Vale && level >= Ameaca.Nome.Length - 1) Ganha("raiva"); }

        /// <summary>O Escorpião caiu.</summary>
        public static void Fechou()
        {
            if (!Vale) return;
            Ganha("escorpiao");
            if (Partida.Atual.Perigo.Value >= 1) Ganha("dificil");
            if (Partida.Atual.Perigo.Value >= 2) Ganha("pesadelo");
        }

        public static void Run(Registro r)
        {
            F.runs++;
            F.tempo += r.tempo;
            F.melhorPontos = Mathf.Max(F.melhorPontos, r.pontos);
            F.classes |= 1 << r.classe;
            Ganha("tombo");
            if (r.pontos >= 250000) Ganha("pontos");
            if (F.classes == 15) Ganha("classes");
            if (r.venceu) { F.vitorias++; Ganha("fechou"); if (r.jogadores > 1) Ganha("turma"); }
            Salvar();
        }

        public static string[,] Numeros() => new[,]
        {
            { "Runs", F.runs.ToString() }, { "Vitórias", F.vitorias.ToString() }, { "Abates", Pontuacao.Escreve(F.abates) }, { "Melhor combo", F.melhorCombo.ToString() },
            { "Desafios", F.desafios.ToString() }, { "Mais fundo", F.fundo.ToString() }, { "Recorde", Pontuacao.Escreve(F.melhorPontos) }, { "Tempo", $"{F.tempo / 3600} h {F.tempo / 60 % 60} min" }
        };

        /// <summary>O aviso que desliza pelo canto quando sai uma conquista.</summary>
        public static void Aviso()
        {
            if (Event.current.type != EventType.Repaint) return;
            if (s_now == null)
            {
                if (s_queue.Count == 0) return;
                s_now = s_queue.Dequeue();
                s_since = Time.unscaledTime;
                Sfx.Flat(ProceduralAudio.LevelMax(), 0.35f);
            }
            float t = Time.unscaledTime - s_since;
            if (t > 5f) { s_now = null; return; }
            float slide = Mathf.SmoothStep(0f, 1f, Mathf.Min(t * 3f, (5f - t) * 3f)), w = 430f, x = Ui.W - (w + 36f) * slide, y = Ui.H - 330f;
            Ui.Fill(new Rect(x - 4f, y - 4f, w + 8f, 96f), Ui.Accent, 12f);
            Ui.Fill(new Rect(x, y, w, 88f), new Color(0.05f, 0.04f, 0.08f, 1f), 9f);
            Ui.Text(new Rect(x + 16f, y, 60f, 88f), "★", 48f, Ui.Accent, TextAnchor.MiddleCenter);
            Ui.Text(new Rect(x + 88f, y + 8f, w - 100f, 24f), "CONQUISTA", 16f, Ui.Dim, TextAnchor.MiddleLeft, true);
            Ui.Text(new Rect(x + 88f, y + 28f, w - 100f, 34f), s_now.Nome, 26f, Color.white, TextAnchor.MiddleLeft, true);
            Ui.Text(new Rect(x + 88f, y + 58f, w - 100f, 24f), s_now.Texto, 16f, Ui.Dim);
        }
    }
}
