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
        DuplaMarca, DuplaArmadilha, DuplaFogo,
        ArmaNova, SegundaA, SegundaB, Estouro, Couro, Desespero, Faisca, Total
    }

    public enum Bencao : byte { Casca, Raiva, Sede, Vento, Anjo, Relogio, Total }

    public struct Carta { public string Titulo, Texto, Selo; public Color Cor; }

    public static class Dados
    {
        public const int Classes = 4;
        public static readonly string[] Nome = { "Pistoleiro", "Cavaleiro", "Soldado", "Caçadora" };
        public static readonly string[] Chave = { "pistoleiro", "cavaleiro", "soldado", "cacadora" };
        static readonly string[] Arma = { "Revólver", "Espada e escudo", "Fuzil", "Arco" };
        /// <summary>O quarto caminho de cada classe troca a arma inteira.</summary>
        public const int CaminhoDaArma = 3, Caminhos = 4;
        static readonly string[] ArmaNova = { "Escopeta", "Lança e escudo", "Lança-chamas", "Facas" };
        public static string ArmaDe(Classe c, int path) => path == CaminhoDaArma ? ArmaNova[(int)c] : Arma[(int)c];

        // Habilidade secundária (tecla F): duas por classe, o jogador leva uma.
        public static readonly string[,] Segunda =
        {
            { "Dinamite", "Olho do duelo" }, { "Salto esmagador", "Grito de guerra" }, { "Ataque aéreo", "Kit médico" }, { "Chuva de flechas", "Bomba de fumaça" }
        };
        static readonly string[,] TextoDaSegunda =
        {
            { "arremessa uma dinamite que deixa tudo pegando fogo.", "acerta um tiro certeiro em cada inimigo que estiver na sua frente." },
            { "pula alto e esmaga quem estiver onde você cair.", "atordoa os inimigos em volta e cura o grupo." },
            { "chama seis mísseis no lugar que você está olhando.", "deixa no chão um círculo que cura todo mundo." },
            { "faz chover flecha no lugar que você está olhando.", "atordoa quem está perto e ninguém te acerta por 2 segundos." }
        };
        public static readonly float[,] RecargaDaSegunda = { { 13f, 16f }, { 10f, 17f }, { 17f, 22f }, { 15f, 15f } };
        public static readonly string[] Habilidade = { "Rajada", "Investida", "Carga explosiva", "Armadilha" };
        public static readonly string[] Dica =
        {
            "Esq.: atirar   R: recarregar   Q: Rajada",
            "Esq.: golpear (segure: golpe carregado)   Dir.: bloquear   Q: Investida",
            "Esq.: atirar   Dir.: mirar   R: recarregar   Q: Carga explosiva",
            "Esq.: segurar e soltar a flecha   Q: Armadilha"
        };
        static readonly string[] DicaDaArmaNova =
        {
            "Escopeta: chegue perto. Esq.: atirar   R: recarregar",
            "Lança: toque para estocar. Segure e solte para arremessar, ela volta sozinha.   Dir.: bloquear",
            "Lança-chamas: chegue perto e segure o botão esquerdo.   R: recarregar",
            "Facas: segure o botão esquerdo para arremessar sem parar.   Dir.: leque de facas"
        };
        public static string DicaDe(Classe c, int path) => path == CaminhoDaArma ? DicaDaArmaNova[(int)c] : Dica[(int)c];
        public static readonly Color[] Cor = { new Color(0.95f, 0.55f, 0.18f), new Color(0.4f, 0.62f, 1f), new Color(0.48f, 0.72f, 0.3f), new Color(0.92f, 0.32f, 0.42f) };
        public static readonly float[] Vida = { 100f, 165f, 115f, 95f };
        public static readonly float[] RecargaDaHabilidade = { 9f, 6.5f, 9f, 9f };

        public static readonly string[,] Caminho =
        {
            { "Ricochete", "Explosivo", "Duas pistolas", "Escopeta" },
            { "Sangramento", "Lâmina de energia", "Muralha", "Lança" },
            { "Metralhadora", "Tiro perfurante", "Engenheiro", "Lança-chamas" },
            { "Flecha tripla", "Veneno", "Tiro gigante", "Facas" }
        };

        static readonly string[,,] Nivel =
        {
            {
                { "A bala quica em 1 inimigo.", "Quica em 3 inimigos e também nas paredes.", "Quica em 5 e solta choque a cada quique.", "A bala atravessa a sala inteira: 14 quiques com raio em cada um." },
                { "A bala explode no impacto.", "Explosão maior, que deixa fogo no chão.", "Cada tiro solta mais 3 bombinhas.", "Mini bomba nuclear. Sim, por tiro." },
                { "Uma pistola em cada mão e o dobro de balas.", "Segure o gatilho: as duas atiram sem parar.", "Cano duplo: cada tiro vira dois.", "Quatro revólveres fantasmas atiram junto com você." },
                { "Troca o revólver por uma escopeta: 8 chumbos por tiro.", "Mais chumbo, seis tiros no pente, e o inimigo voa longe.", "Chumbo em brasa: estoura no impacto e queima.", "Boca de canhão: 24 chumbos que atravessam todo mundo." }
            },
            {
                { "Cortes fazem o inimigo sangrar.", "O sangramento acumula e pega em quem está perto.", "Inimigo sangrando que morre cura você.", "Cutelo colossal. Quem morre sangrando explode em sangue." },
                { "O terceiro golpe lança uma onda de energia.", "Todo golpe lança uma onda.", "Ondas maiores, que atravessam todo mundo.", "Três ondas gigantes por golpe, de parede a parede." },
                { "Bloquear na hora certa atordoa e contra-ataca.", "O escudo devolve tiros e o contra-ataque empurra.", "Escudo de energia protege o grupo atrás de você.", "Portão de castelo no braço: cada bloqueio vira um terremoto." },
                { "Troca a espada por uma lança: estocada longa que atravessa. Segure para arremessar.", "A lança arremessada treme o chão onde crava e fere de novo na volta.", "Cada estocada vira três.", "Lança do trovão: raios pulam de quem ela acerta." }
            },
            {
                { "Pente de 60 e cadência maior.", "Três canos: mais rápido ainda, com balas incendiárias.", "Rotativa de seis canos que aquece e acelera.", "Moedor: não recarrega nunca e cospe um rio de balas." },
                { "O tiro atravessa 2 inimigos.", "Atravessa todos e ganha dano a cada um.", "Cada tiro solta uma onda de choque onde acerta.", "Canhão elétrico: raio azul que atravessa inimigos e paredes." },
                { "A carga vem em dupla e explode mais forte.", "A habilidade também monta uma torreta.", "Duas torretas, com tiro duplo.", "As torretas disparam mísseis e um drone luta ao seu lado." },
                { "Troca o fuzil por um lança-chamas, que queima todos na sua frente.", "Mais alcance, e o chão fica pegando fogo.", "Fogo azul: queima bem mais, e quem morre queimando estoura.", "Dragão: um jato gigante que nunca acaba." }
            },
            {
                { "Dispara 3 flechas.", "Dispara 5 flechas, que perseguem de leve.", "Dispara 9 flechas, que perseguem de verdade.", "Vinte flechas por disparo. O céu fica escuro." },
                { "A flecha envenena.", "Deixa uma nuvem tóxica onde acerta.", "O veneno passa de um inimigo para outro.", "Pântano: nuvens enormes, e quem morre envenenado estoura." },
                { "Carga cheia atravessa e empurra.", "Flecha do tamanho de uma lança, com impacto em área.", "Flecha do tamanho de um poste. Derruba tudo no caminho.", "Você dispara uma ÁRVORE." },
                { "Troca o arco por facas: segure para arremessar sem parar. Botão direito: leque.", "Duas facas por vez, e cada corte sangra.", "Três facas que perseguem e pulam para o próximo inimigo.", "Cinco facas por arremesso. Você virou um liquidificador." }
            }
        };

        public static string TextoDoNivel(Classe c, int path, int level) => Nivel[(int)c, path, Mathf.Clamp(level, 1, 4) - 1];

        /// <summary>De qual caminho é a carta, ou -1.</summary>
        public static int CaminhoDe(Melhoria m) => m <= Melhoria.CaminhoC ? (int)m : m == Melhoria.ArmaNova ? CaminhoDaArma : -1;
        public static Melhoria CartaDoCaminho(int path) => path == CaminhoDaArma ? Melhoria.ArmaNova : (Melhoria)path;
        public static bool EhDupla(Melhoria m) => m is Melhoria.DuplaMarca or Melhoria.DuplaArmadilha or Melhoria.DuplaFogo;
        public static readonly Melhoria[] Gerais =
        {
            Melhoria.Vida, Melhoria.Velocidade, Melhoria.Recarga, Melhoria.Critico, Melhoria.CriticoForte, Melhoria.Dano, Melhoria.Vampiro, Melhoria.Esquiva,
            Melhoria.Estouro, Melhoria.Couro, Melhoria.Desespero, Melhoria.Faisca
        };

        public static Carta Descrever(Melhoria m, Classe classe, Ficha f)
        {
            int c = Mathf.Clamp((int)classe, 0, 3), path = f.Path, level = f.Level, mine = CaminhoDe(m);
            if (mine >= 0)
            {
                int next = path == mine ? level + 1 : 1;
                return new Carta { Titulo = Caminho[c, mine], Texto = TextoDoNivel(classe, mine, next), Selo = next >= 4 ? "NÍVEL MÁXIMO" : (mine == CaminhoDaArma ? "ARMA NOVA · NÍVEL " : "CAMINHO · NÍVEL ") + next, Cor = Cor[c] };
            }
            if (m is Melhoria.SegundaA or Melhoria.SegundaB)
            {
                int which = m - Melhoria.SegundaA;
                string more = f.Segunda < 0 ? "Tecla F: " : f.Segunda == which ? "40% mais forte. F: " : $"No lugar de {Segunda[c, f.Segunda]}. F: ";
                return new Carta { Titulo = Segunda[c, which], Texto = more + TextoDaSegunda[c, which], Selo = "HABILIDADE · NÍVEL " + (f.SegundaNivel + 1), Cor = new Color(0.3f, 0.85f, 0.95f) };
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
                Melhoria.Estouro => new Carta { Titulo = "Pavio curto", Texto = "20% de chance de quem você mata explodir.", Selo = "GERAL", Cor = general },
                Melhoria.Couro => new Carta { Titulo = "Couro de jacaré", Texto = "Você recebe 12% menos dano.", Selo = "GERAL", Cor = general },
                Melhoria.Desespero => new Carta { Titulo = "Agora é pessoal", Texto = "Com menos de 40% da vida, +40% de dano.", Selo = "GERAL", Cor = general },
                Melhoria.Faisca => new Carta { Titulo = "Fio desencapado", Texto = "15% de chance de um raio pular para outro inimigo.", Selo = "GERAL", Cor = general },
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
        /// <summary>Habilidade da tecla F: -1 nenhuma, senão 0 ou 1.</summary>
        public int Segunda = -1, SegundaNivel;
        public float Estouro, Couro = 1f, Desespero, Faisca;
        public float SegundaForca => 1f + 0.4f * Mathf.Max(0, SegundaNivel - 1);
        public bool ArmaNova => Path == Dados.CaminhoDaArma;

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
                    case Melhoria.CaminhoA: case Melhoria.CaminhoB: case Melhoria.CaminhoC: case Melhoria.ArmaNova:
                        f.Path = Dados.CaminhoDe((Melhoria)raw); f.Level = Mathf.Min(4, f.Level + 1); break;
                    case Melhoria.SegundaA: case Melhoria.SegundaB: f.Segunda = raw - (int)Melhoria.SegundaA; f.SegundaNivel++; break;
                    case Melhoria.Estouro: f.Estouro += 0.2f; break;
                    case Melhoria.Couro: f.Couro *= 0.88f; break;
                    case Melhoria.Desespero: f.Desespero += 0.4f; break;
                    case Melhoria.Faisca: f.Faisca += 0.15f; break;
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
