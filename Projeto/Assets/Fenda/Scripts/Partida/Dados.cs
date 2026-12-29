using System.Collections.Generic;
using UnityEngine;

namespace Fenda
{
    public enum Classe : byte { Pistoleiro, Cavaleiro, Soldado, Cacadora, Nenhuma = 255 }

    /// <summary>A ordem vai pela rede: só acrescente no fim.</summary>
    public enum Melhoria : byte
    {
        CaminhoA, CaminhoB, CaminhoC, ForcaDoCaminho, AlcanceDoCaminho,
        Vida, Velocidade, Recarga, Critico, CriticoForte, Dano, Vampiro, Esquiva,
        DuplaMarca, DuplaArmadilha, DuplaFogo, Total
    }

    public enum Bencao : byte { Casca, Raiva, Sede, Vento, Anjo, Relogio, Total }

    public struct Carta { public string Titulo, Texto, Selo; public Color Cor; }

    public static class Dados
    {
        public const int Classes = 4;
        public static readonly string[] Nome = { "Pistoleiro", "Cavaleiro", "Soldado", "Caçadora" };
        public static readonly string[] Chave = { "pistoleiro", "cavaleiro", "soldado", "cacadora" };
        public static readonly string[] Arma = { "Revólver", "Espada e escudo", "Fuzil", "Arco" };
        public static readonly string[] Habilidade = { "Rajada", "Investida", "Carga explosiva", "Armadilha" };
        public static readonly string[] Dica =
        {
            "Esq.: atirar   R: recarregar   Q: Rajada",
            "Esq.: golpear (segure: golpe carregado)   Dir.: bloquear   Q: Investida",
            "Esq.: atirar   Dir.: mirar   R: recarregar   Q: Carga explosiva",
            "Esq.: segurar e soltar a flecha   Q: Armadilha"
        };
        public static readonly Color[] Cor = { new Color(0.95f, 0.55f, 0.18f), new Color(0.4f, 0.62f, 1f), new Color(0.48f, 0.72f, 0.3f), new Color(0.92f, 0.32f, 0.42f) };
        public static readonly float[] Vida = { 100f, 165f, 115f, 95f };
        public static readonly float[] RecargaDaHabilidade = { 9f, 6.5f, 9f, 9f };

        public static readonly string[,] Caminho =
        {
            { "Ricochete", "Explosivo", "Duas pistolas" },
            { "Sangramento", "Lâmina de energia", "Muralha" },
            { "Metralhadora", "Tiro perfurante", "Engenheiro" },
            { "Flecha tripla", "Veneno", "Tiro gigante" }
        };

        static readonly string[,,] Nivel =
        {
            {
                { "A bala quica em 1 inimigo.", "Quica em 3 inimigos e também nas paredes.", "Quica em 5 e solta choque a cada quique.", "A bala atravessa a sala inteira: 14 quiques com raio em cada um." },
                { "A bala explode no impacto.", "Explosão maior, que deixa fogo no chão.", "Cada tiro solta mais 3 bombinhas.", "Mini bomba nuclear. Sim, por tiro." },
                { "Uma pistola em cada mão e o dobro de balas.", "Segure o gatilho: as duas atiram sem parar.", "Cano duplo: cada tiro vira dois.", "Quatro revólveres fantasmas atiram junto com você." }
            },
            {
                { "Cortes fazem o inimigo sangrar.", "O sangramento acumula e pega em quem está perto.", "Inimigo sangrando que morre cura você.", "Cutelo colossal. Quem morre sangrando explode em sangue." },
                { "O terceiro golpe lança uma onda de energia.", "Todo golpe lança uma onda.", "Ondas maiores, que atravessam todo mundo.", "Três ondas gigantes por golpe, de parede a parede." },
                { "Bloquear na hora certa atordoa e contra-ataca.", "O escudo devolve tiros e o contra-ataque empurra.", "Escudo de energia protege o grupo atrás de você.", "Portão de castelo no braço: cada bloqueio vira um terremoto." }
            },
            {
                { "Pente de 60 e cadência maior.", "Três canos: mais rápido ainda, com balas incendiárias.", "Rotativa de seis canos que aquece e acelera.", "Moedor: não recarrega nunca e cospe um rio de balas." },
                { "O tiro atravessa 2 inimigos.", "Atravessa todos e ganha dano a cada um.", "Cada tiro solta uma onda de choque onde acerta.", "Canhão elétrico: raio azul que atravessa inimigos e paredes." },
                { "A carga vem em dupla e explode mais forte.", "A habilidade também monta uma torreta.", "Duas torretas, com tiro duplo.", "As torretas disparam mísseis e um drone luta ao seu lado." }
            },
            {
                { "Dispara 3 flechas.", "Dispara 5 flechas, que perseguem de leve.", "Dispara 9 flechas, que perseguem de verdade.", "Vinte flechas por disparo. O céu fica escuro." },
                { "A flecha envenena.", "Deixa uma nuvem tóxica onde acerta.", "O veneno passa de um inimigo para outro.", "Pântano: nuvens enormes, e quem morre envenenado estoura." },
                { "Carga cheia atravessa e empurra.", "Flecha do tamanho de uma lança, com impacto em área.", "Flecha do tamanho de um poste. Derruba tudo no caminho.", "Você dispara uma ÁRVORE." }
            }
        };

        public static string TextoDoNivel(Classe c, int path, int level) => Nivel[(int)c, path, Mathf.Clamp(level, 1, 4) - 1];

        public static Carta Descrever(Melhoria m, Classe classe, int path, int level)
        {
            int c = Mathf.Clamp((int)classe, 0, 3);
            if (m <= Melhoria.CaminhoC)
            {
                int next = path == (int)m ? level + 1 : 1;
                return new Carta { Titulo = Caminho[c, (int)m], Texto = TextoDoNivel(classe, (int)m, next), Selo = next == 4 ? "NÍVEL MÁXIMO" : "CAMINHO · NÍVEL " + next, Cor = Cor[c] };
            }
            string road = path >= 0 ? Caminho[c, path] : "caminho";
            Color general = new Color(0.75f, 0.78f, 0.82f), duo = new Color(1f, 0.8f, 0.25f);
            return m switch
            {
                Melhoria.ForcaDoCaminho => new Carta { Titulo = "Mão pesada", Texto = $"+30% de força nos efeitos de {road}.", Selo = road.ToUpper(), Cor = Cor[c] },
                Melhoria.AlcanceDoCaminho => new Carta { Titulo = "Braço comprido", Texto = $"+25% de área e alcance nos efeitos de {road}.", Selo = road.ToUpper(), Cor = Cor[c] },
                Melhoria.Vida => new Carta { Titulo = "Feijoada", Texto = "+30 de vida máxima, e cura isso na hora.", Selo = "GERAL", Cor = general },
                Melhoria.Velocidade => new Carta { Titulo = "Tênis novo", Texto = "+10% de velocidade.", Selo = "GERAL", Cor = general },
                Melhoria.Recarga => new Carta { Titulo = "Mão ligeira", Texto = "Arma e habilidade recarregam 18% mais rápido.", Selo = "GERAL", Cor = general },
                Melhoria.Critico => new Carta { Titulo = "Olho gordo", Texto = "+10% de chance de crítico.", Selo = "GERAL", Cor = general },
                Melhoria.CriticoForte => new Carta { Titulo = "Pancada certeira", Texto = "Crítico causa +50% de dano.", Selo = "GERAL", Cor = general },
                Melhoria.Dano => new Carta { Titulo = "Na maldade", Texto = "+15% de dano em tudo.", Selo = "GERAL", Cor = general },
                Melhoria.Vampiro => new Carta { Titulo = "Dente afiado", Texto = "Cada abate cura 4 de vida.", Selo = "GERAL", Cor = general },
                Melhoria.Esquiva => new Carta { Titulo = "Sebo nas canelas", Texto = "Mais uma esquiva seguida.", Selo = "GERAL", Cor = general },
                Melhoria.DuplaMarca => new Carta { Titulo = "Alvo pintado", Texto = "A espada do Cavaleiro marca o inimigo. O tiro do Pistoleiro nele explode.", Selo = "DUPLA", Cor = duo },
                Melhoria.DuplaArmadilha => new Carta { Titulo = "Pato sentado", Texto = "Inimigo preso na armadilha da Caçadora recebe o dobro de dano do Soldado.", Selo = "DUPLA", Cor = duo },
                _ => new Carta { Titulo = "Churrasco", Texto = "Flechas da Caçadora que passam pelo escudo do Cavaleiro pegam fogo.", Selo = "DUPLA", Cor = duo }
            };
        }

        public static Carta Descrever(Bencao b)
        {
            Carta Make(string title, string text) => new Carta { Titulo = title, Texto = text, Selo = "BÊNÇÃO DO GRUPO", Cor = new Color(0.72f, 0.45f, 1f) };
            return b switch
            {
                Bencao.Casca => Make("Casca grossa", "Todo mundo ganha +50 de vida."),
                Bencao.Raiva => Make("Raiva da Fenda", "+25% de dano para o grupo."),
                Bencao.Sede => Make("Sede de sangue", "Cada abate cura 5 de quem matou."),
                Bencao.Vento => Make("Pé de vento", "+15% de velocidade e pulo duplo."),
                Bencao.Anjo => Make("Anjo da guarda", "Levantar um amigo leva 1 segundo, e quem joga só ganha mais uma chance."),
                _ => Make("Relógio quebrado", "Habilidades recarregam 35% mais rápido.")
            };
        }
    }

    /// <summary>Tudo que as melhorias mudam num jogador, já somado.</summary>
    public sealed class Ficha
    {
        public int Path = -1, Level;
        public float Power = 1f, Area = 1f, Damage = 1f, Speed = 1f, Cooldown = 1f, Crit = 0.05f, CritMul = 1.8f, MaxHp = 100f, KillHeal;
        public int Dashes = 1, Jumps = 1;

        public bool Is(int path, int level = 1) => Path == path && Level >= level;

        public static Ficha De(Classe classe, IEnumerable<byte> picks, int blessings)
        {
            var f = new Ficha();
            if (classe == Classe.Nenhuma) return f;
            f.MaxHp = Dados.Vida[(int)classe];
            if (classe == Classe.Cavaleiro) f.KillHeal = 9f;
            foreach (byte raw in picks)
                switch ((Melhoria)raw)
                {
                    case Melhoria.CaminhoA: case Melhoria.CaminhoB: case Melhoria.CaminhoC: f.Path = raw; f.Level = Mathf.Min(4, f.Level + 1); break;
                    case Melhoria.ForcaDoCaminho: f.Power += 0.3f; break;
                    case Melhoria.AlcanceDoCaminho: f.Area += 0.25f; break;
                    case Melhoria.Vida: f.MaxHp += 30f; break;
                    case Melhoria.Velocidade: f.Speed += 0.1f; break;
                    case Melhoria.Recarga: f.Cooldown *= 0.82f; break;
                    case Melhoria.Critico: f.Crit += 0.1f; break;
                    case Melhoria.CriticoForte: f.CritMul += 0.5f; break;
                    case Melhoria.Dano: f.Damage += 0.15f; break;
                    case Melhoria.Vampiro: f.KillHeal += 4f; break;
                    case Melhoria.Esquiva: f.Dashes++; break;
                }
            bool Has(Bencao b) => (blessings & 1 << (int)b) != 0;
            if (Has(Bencao.Casca)) f.MaxHp += 50f;
            if (Has(Bencao.Raiva)) f.Damage += 0.25f;
            if (Has(Bencao.Sede)) f.KillHeal += 5f;
            if (Has(Bencao.Vento)) { f.Speed += 0.15f; f.Jumps = 2; }
            if (Has(Bencao.Relogio)) f.Cooldown *= 0.7f;
            return f;
        }
    }
}
