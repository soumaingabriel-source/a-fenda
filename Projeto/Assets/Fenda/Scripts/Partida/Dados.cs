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
        ArmaNova, SegundaA, SegundaB, SegundaC, SegundaD, Estouro, Couro, Desespero, Faisca,
        // Relíquias: só uma de cada, e cada uma muda uma regra.
        Brasa, Eco, Coracao, BolaDeNeve, Espelho, DedoLeve, Termico, Impressao, Guilhotina, Asas, Sola, Sobra, Dado, Colecionador, Pacto, ParaRaios, Adrenalina, Total
    }

    /// <summary>O que muda numa sala inteira. Sorteado pelo host.</summary>
    public enum Evento : byte { Nenhum, Lua, Apagao, Meteoros, Frenesi, Vidro, Invasao, Total }

    /// <summary>Aposta opcional da sala: cumpriu, ganha cacos.</summary>
    public enum Desafio : byte { Nenhum, Rapido, SemDano, Combo, PontoFraco, Total }

    public enum Elite : byte { Nenhum, Blindado, Explosivo, Veloz, Vampiro, Eletrico, Gigante, Total }

    /// <summary>Dificuldade escolhida pelo host na sala de espera.</summary>
    public static class Perigos
    {
        public static readonly string[] Nome = { "Normal", "Difícil", "Pesadelo" };
        public static readonly string[] Texto = { "Do jeito que a Fenda gosta.", "Inimigos mais fortes. Pontos x1,5.", "Boa sorte. Pontos x2,2." };
        public static readonly Color[] Cor = { new Color(0.55f, 0.9f, 0.6f), new Color(1f, 0.7f, 0.25f), new Color(1f, 0.25f, 0.3f) };
        public static readonly float[] Vida = { 1f, 1.2f, 1.45f }, Dano = { 1f, 1.15f, 1.35f }, Pontos = { 1f, 1.5f, 2.2f };
    }

    public static class Elites
    {
        public static readonly string[] Nome = { "", "blindado", "explosivo", "veloz", "vampiro", "elétrico", "gigante" };
        public static readonly Color[] Cor = { Color.white, new Color(0.7f, 0.8f, 0.95f), new Color(1f, 0.45f, 0.1f), new Color(0.4f, 1f, 0.5f), new Color(1f, 0.15f, 0.3f), new Color(0.3f, 0.8f, 1f), new Color(1f, 0.8f, 0.25f) };
    }

    public static class Eventos
    {
        public static readonly string[] Nome = { "", "GRAVIDADE DE FÉRIAS", "APAGÃO", "CHUVA DE PEDRA", "FRENESI", "TUDO DE VIDRO", "INVASÃO" };
        public static readonly string[] Texto =
        {
            "", "Pule alto. Desça com tudo.", "Alguém esqueceu de pagar a luz.", "Olhe para o chão, corra do vermelho.",
            "Eles vêm correndo e largam o dobro de cacos.", "Todo mundo causa e leva 50% mais dano.", "Os mundos se misturaram. Ninguém pediu isso."
        };
        public static readonly Color[] Cor = { Color.white, new Color(0.6f, 0.7f, 1f), new Color(0.6f, 0.45f, 0.9f), new Color(1f, 0.5f, 0.2f), new Color(1f, 0.25f, 0.3f), new Color(0.6f, 0.95f, 1f), new Color(0.8f, 0.45f, 1f) };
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

        // Habilidade secundária (tecla F): quatro por classe, o jogador leva uma.
        public static readonly string[,] Segunda =
        {
            { "Dinamite", "Olho do duelo", "Laço", "Velho parceiro" }, { "Salto esmagador", "Grito de guerra", "Espadona", "Pirueta" },
            { "Ataque aéreo", "Kit médico", "Satélite", "Buraco negro" }, { "Chuva de flechas", "Bomba de fumaça", "Falcão", "Raízes" }
        };
        static readonly string[,] TextoDaSegunda =
        {
            { "arremessa uma dinamite que deixa tudo pegando fogo.", "acerta um tiro certeiro em cada inimigo que estiver na sua frente.", "laça quem estiver na sua frente e arrasta para perto, tonto.", "chama o fantasma de um pistoleiro, que atira por 8 segundos." },
            { "pula alto e esmaga quem estiver onde você cair.", "atordoa os inimigos em volta e cura o grupo.", "derruba do céu uma espada gigante que fica dando choque.", "roda com a arma aberta por quase 3 segundos. Dá para andar." },
            { "chama seis mísseis no lugar que você está olhando.", "deixa no chão um círculo que cura todo mundo.", "um raio desce do céu e persegue os inimigos.", "puxa todo mundo para um ponto e depois explode." },
            { "faz chover flecha no lugar que você está olhando.", "atordoa quem está perto e ninguém te acerta por 2 segundos.", "um falcão ataca 9 vezes e deixa os inimigos marcados.", "raízes prendem e envenenam uma área grande." }
        };
        public static readonly float[,] RecargaDaSegunda = { { 13f, 16f, 14f, 20f }, { 10f, 17f, 17f, 14f }, { 17f, 22f, 19f, 17f }, { 15f, 15f, 16f, 17f } };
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
        public static string DicaDe(Classe c, int path) => Teclas(path == CaminhoDaArma ? DicaDaArmaNova[(int)c] : Dica[(int)c]);
        /// <summary>Troca as teclas de fábrica pelas que a pessoa usa, ou pelos botões do controle.</summary>
        static string Teclas(string text)
        {
            text = text.Replace("Q:", Entrada.Nome(Acao.Habilidade) + ":").Replace("R:", Entrada.Nome(Acao.Recarregar) + ":");
            return Entrada.NoControle ? text.Replace("Esq.:", "RT:").Replace("Dir.:", "LT:").Replace("o botão esquerdo", "RT") : text;
        }
        public static readonly Color[] Cor = { new Color(0.95f, 0.55f, 0.18f), new Color(0.4f, 0.62f, 1f), new Color(0.48f, 0.72f, 0.3f), new Color(0.92f, 0.32f, 0.42f) };
        public static readonly float[] Vida = { 100f, 165f, 115f, 120f };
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
        public static bool EhSegunda(Melhoria m) => m >= Melhoria.SegundaA && m <= Melhoria.SegundaD;
        public static bool EhDupla(Melhoria m) => m is Melhoria.DuplaMarca or Melhoria.DuplaArmadilha or Melhoria.DuplaFogo;
        public static readonly Melhoria[] Gerais =
        {
            Melhoria.Vida, Melhoria.Velocidade, Melhoria.Recarga, Melhoria.Critico, Melhoria.CriticoForte, Melhoria.Dano, Melhoria.Vampiro, Melhoria.Esquiva,
            Melhoria.Estouro, Melhoria.Couro, Melhoria.Desespero, Melhoria.Faisca
        };

        public static bool EhReliquia(Melhoria m) => m >= Melhoria.Brasa && m < Melhoria.Total;
        public static readonly Color CorDaReliquia = new Color(1f, 0.45f, 0.85f);

        static readonly string[,] Reliquias =
        {
            { "Chinelo em brasa", "Sua esquiva deixa um rastro de fogo." },
            { "Eco", "Suas habilidades têm 35% de chance de voltar na hora." },
            { "Coração reserva", "Uma vez por mundo, morrer vira só um susto: volta com 40% da vida e explode tudo em volta." },
            { "Bola de neve", "+2,5% de dano a cada abate, até +60%. Zera a cada sala." },
            { "Espelho quebrado", "Levar dano solta uma onda que machuca quem está perto." },
            { "Dedo leve", "+50% de cacos." },
            { "Choque térmico", "+30% de dano em quem está queimando, envenenado ou sangrando." },
            { "Primeira impressão", "O primeiro golpe em cada inimigo causa o dobro." },
            { "Guilhotina", "Inimigo com menos de 16% da vida morre na hora. Chefe não vale." },
            { "Asa de galinha", "Mais um pulo no ar. Galinha não voa, mas tenta." },
            { "Sola de ferro", "Sua pancada no chão fica enorme e causa 2,5 vezes o dano." },
            { "Sobra de vida", "Cura além do máximo não se perde: guarda até +40%." },
            { "Dado viciado", "Toda recompensa vem com uma carta a mais." },
            { "Colecionador", "+8% de dano para cada relíquia que você tem." },
            { "Pacto ruim", "+60% de dano. A sua vida máxima cai 40%. Ninguém leu o contrato." },
            { "Para-raios", "A cada 3,5 segundos raios caem nos três inimigos mais próximos." },
            { "Adrenalina", "Matou, correu: +25% de velocidade por 3 segundos." }
        };

        public static string NomeDaReliquia(Melhoria m) => Reliquias[m - Melhoria.Brasa, 0];

        /// <summary>Relíquias que a pessoa ainda não tem, embaralhadas.</summary>
        public static List<Melhoria> ReliquiasNovas(Ficha f)
        {
            var all = new List<Melhoria>();
            for (Melhoria m = Melhoria.Brasa; m < Melhoria.Total; m++) if (!f.Tem(m)) all.Add(m);
            for (int i = 0; i < all.Count; i++) { int j = Random.Range(i, all.Count); (all[i], all[j]) = (all[j], all[i]); }
            return all;
        }

        public static Carta Descrever(Melhoria m, Classe classe, Ficha f)
        {
            if (EhReliquia(m)) return new Carta { Titulo = Reliquias[m - Melhoria.Brasa, 0], Texto = Reliquias[m - Melhoria.Brasa, 1], Selo = "RELÍQUIA", Cor = CorDaReliquia };
            int c = Mathf.Clamp((int)classe, 0, 3), path = f.Path, level = f.Level, mine = CaminhoDe(m);
            if (mine >= 0)
            {
                int next = path == mine ? level + 1 : 1;
                return new Carta { Titulo = Caminho[c, mine], Texto = TextoDoNivel(classe, mine, next), Selo = next >= 4 ? "NÍVEL MÁXIMO" : (mine == CaminhoDaArma ? "ARMA NOVA · NÍVEL " : "CAMINHO · NÍVEL ") + next, Cor = Cor[c] };
            }
            if (EhSegunda(m))
            {
                int which = m - Melhoria.SegundaA;
                string more = f.Segunda < 0 ? "Tecla F: " : f.Segunda == which ? $"{f.Rende(Melhoria.SegundaA, 0.4f) * 100f:0}% mais forte. F: " : $"No lugar de {Segunda[c, f.Segunda]}. F: ";
                return new Carta { Titulo = Segunda[c, which], Texto = more + TextoDaSegunda[c, which], Selo = "HABILIDADE · NÍVEL " + (f.SegundaNivel + 1), Cor = new Color(0.3f, 0.85f, 0.95f) };
            }
            string road = path >= 0 ? Caminho[c, path] : "caminho";
            Color general = new Color(0.75f, 0.78f, 0.82f), duo = new Color(1f, 0.8f, 0.25f);
            return m switch
            {
                Melhoria.ForcaDoCaminho => new Carta { Titulo = "Mão pesada", Texto = $"+{f.Rende(m, 0.3f) * 100f:0}% de força nos efeitos de {road}.", Selo = road.ToUpper(), Cor = Cor[c] },
                Melhoria.AlcanceDoCaminho => new Carta { Titulo = "Braço comprido", Texto = $"+{f.Rende(m, 0.25f) * 100f:0}% de área e alcance nos efeitos de {road}.", Selo = road.ToUpper(), Cor = Cor[c] },
                Melhoria.Vida => new Carta { Titulo = "Feijoada", Texto = "+30 de vida máxima, e cura isso na hora.", Selo = "GERAL", Cor = general },
                Melhoria.Velocidade => new Carta { Titulo = "Tênis novo", Texto = $"+{f.Rende(m, 0.1f) * 100f:0}% de velocidade.", Selo = "GERAL", Cor = general },
                Melhoria.Recarga => new Carta { Titulo = "Mão ligeira", Texto = $"Arma e habilidade recarregam {f.Rende(m, 0.18f) * 100f:0}% mais rápido.", Selo = "GERAL", Cor = general },
                Melhoria.Critico => new Carta { Titulo = "Olho gordo", Texto = $"+{f.Rende(m, 0.1f) * 100f:0}% de chance de crítico.", Selo = "GERAL", Cor = general },
                Melhoria.CriticoForte => new Carta { Titulo = "Pancada certeira", Texto = $"Crítico causa +{f.Rende(m, 0.5f) * 100f:0}% de dano.", Selo = "GERAL", Cor = general },
                Melhoria.Dano => new Carta { Titulo = "Na maldade", Texto = $"+{f.Rende(m, 0.15f) * 100f:0}% de dano em tudo.", Selo = "GERAL", Cor = general },
                Melhoria.Vampiro => new Carta { Titulo = "Dente afiado", Texto = "Cada abate cura 4 de vida.", Selo = "GERAL", Cor = general },
                Melhoria.Esquiva => new Carta { Titulo = "Sebo nas canelas", Texto = "Mais uma esquiva seguida.", Selo = "GERAL", Cor = general },
                Melhoria.Estouro => new Carta { Titulo = "Pavio curto", Texto = $"{(f.Estouro > 0f ? "Mais " : "")}{f.Rende(m, 0.2f) * 100f:0}% de chance de quem você mata explodir.", Selo = "GERAL", Cor = general },
                Melhoria.Couro => new Carta { Titulo = "Couro de jacaré", Texto = $"Você recebe {f.Rende(m, 0.12f) * 100f:0}% menos dano.", Selo = "GERAL", Cor = general },
                Melhoria.Desespero => new Carta { Titulo = "Agora é pessoal", Texto = $"Com menos de 40% da vida, +{f.Rende(m, 0.4f) * 100f:0}% de dano.", Selo = "GERAL", Cor = general },
                Melhoria.Faisca => new Carta { Titulo = "Fio desencapado", Texto = $"{(f.Faisca > 0f ? "Mais " : "")}{f.Rende(m, 0.15f) * 100f:0}% de chance de um raio pular para outro inimigo.", Selo = "GERAL", Cor = general },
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
        /// <summary>Habilidade da tecla F: -1 nenhuma, senão 0 a 3.</summary>
        public int Segunda = -1, SegundaNivel;
        public float Estouro, Couro = 1f, Desespero, Faisca;
        uint _relics;
        public int Reliquias { get; private set; }
        public bool Tem(Melhoria relic) => (_relics & 1u << (relic - Melhoria.Brasa)) != 0;
        public float SegundaForca = 1f;
        readonly int[] _vezes = new int[(int)Melhoria.Total];

        /// <summary>Quanto a próxima cópia de uma carta soma. Cada repetição rende 20% menos que a anterior, para nenhuma carta sozinha quebrar o jogo.</summary>
        public float Rende(Melhoria m, float first) => Mathf.Max(0.01f, Mathf.Round(first * Mathf.Max(0.1f, Mathf.Pow(0.8f, _vezes[(int)m])) * 100f) * 0.01f);
        float Soma(Melhoria m, float first) { float v = Rende(m, first); _vezes[(int)m]++; return v; }
        public bool ArmaNova => Path == Dados.CaminhoDaArma;

        public bool Is(int path, int level = 1) => Path == path && Level >= level;

        public static Ficha De(Classe classe, IEnumerable<byte> picks, int blessings)
        {
            var f = new Ficha();
            if (classe == Classe.Nenhuma) return f;
            f.MaxHp = Dados.Vida[(int)classe];
            if (classe == Classe.Cavaleiro) f.KillHeal = 9f;
            foreach (byte raw in picks)
                if (Dados.EhReliquia((Melhoria)raw) && !f.Tem((Melhoria)raw)) { f._relics |= 1u << raw - (int)Melhoria.Brasa; f.Reliquias++; }
            foreach (byte raw in picks)
                switch ((Melhoria)raw)
                {
                    case Melhoria.CaminhoA: case Melhoria.CaminhoB: case Melhoria.CaminhoC: case Melhoria.ArmaNova:
                        f.Path = Dados.CaminhoDe((Melhoria)raw); f.Level = Mathf.Min(4, f.Level + 1); break;
                    case Melhoria.SegundaA: case Melhoria.SegundaB: case Melhoria.SegundaC: case Melhoria.SegundaD: f.Segunda = raw - (int)Melhoria.SegundaA; if (f.SegundaNivel++ > 0) f.SegundaForca += f.Soma(Melhoria.SegundaA, 0.4f); break;
                    case Melhoria.Estouro: f.Estouro += f.Soma(Melhoria.Estouro, 0.2f); break;
                    case Melhoria.Couro: f.Couro *= 1f - f.Soma(Melhoria.Couro, 0.12f); break;
                    case Melhoria.Desespero: f.Desespero += f.Soma(Melhoria.Desespero, 0.4f); break;
                    case Melhoria.Faisca: f.Faisca += f.Soma(Melhoria.Faisca, 0.15f); break;
                    case Melhoria.ForcaDoCaminho: f.Power += f.Soma(Melhoria.ForcaDoCaminho, 0.3f); break;
                    case Melhoria.AlcanceDoCaminho: f.Area += f.Soma(Melhoria.AlcanceDoCaminho, 0.25f); break;
                    case Melhoria.Vida: f.MaxHp += 30f; break;
                    case Melhoria.Velocidade: f.Speed += f.Soma(Melhoria.Velocidade, 0.1f); break;
                    case Melhoria.Recarga: f.Cooldown *= 1f - f.Soma(Melhoria.Recarga, 0.18f); break;
                    case Melhoria.Critico: f.Crit += f.Soma(Melhoria.Critico, 0.1f); break;
                    case Melhoria.CriticoForte: f.CritMul += f.Soma(Melhoria.CriticoForte, 0.5f); break;
                    case Melhoria.Dano: f.Damage += f.Soma(Melhoria.Dano, 0.15f); break;
                    case Melhoria.Vampiro: f.KillHeal += 4f; break;
                    case Melhoria.Esquiva: f.Dashes++; break;
                }
            bool Has(Bencao b) => (blessings & 1 << (int)b) != 0;
            if (Has(Bencao.Casca)) f.MaxHp += 50f;
            if (Has(Bencao.Raiva)) f.Damage += 0.25f;
            if (Has(Bencao.Sede)) f.KillHeal += 5f;
            if (Has(Bencao.Vento)) { f.Speed += 0.15f; f.Jumps = 2; }
            if (Has(Bencao.Relogio)) f.Cooldown *= 0.7f;
            if (f.Tem(Melhoria.Asas)) f.Jumps++;
            if (f.Tem(Melhoria.Colecionador)) f.Damage += 0.08f * f.Reliquias;
            if (f.Tem(Melhoria.Pacto)) { f.Damage += 0.6f; f.MaxHp *= 0.6f; }
            return f;
        }
    }
}
