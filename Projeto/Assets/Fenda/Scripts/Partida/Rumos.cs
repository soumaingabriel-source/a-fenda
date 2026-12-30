using System.Collections;
using System.Collections.Generic;
using Unity.Collections;
using UnityEngine;

namespace Fenda
{
    /// <summary>A Fenda fica com mais raiva a cada sala e a cada minuto. Nunca desce, nem quando o grupo recomeça o ciclo.</summary>
    public static class Ameaca
    {
        public static readonly string[] Nome = { "Tranquilo", "Atento", "Perigoso", "Cruel", "Cabuloso", "Insano", "Pesadelo", "A Fenda te odeia" };
        public static readonly Color[] Cor =
        {
            new Color(0.45f, 0.95f, 0.55f), new Color(0.8f, 0.95f, 0.4f), new Color(1f, 0.8f, 0.25f), new Color(1f, 0.55f, 0.15f),
            new Color(1f, 0.3f, 0.15f), new Color(1f, 0.12f, 0.35f), new Color(0.85f, 0.15f, 1f), new Color(1f, 1f, 1f)
        };
        const float PorNivel = 6f;
        public static int Nivel(float threat) => Mathf.Clamp((int)(threat / PorNivel), 0, Nome.Length - 1);
        public static float Falta(float threat) => Nivel(threat) >= Nome.Length - 1 ? 1f : Mathf.Repeat(threat / PorNivel, 1f);

        /// <summary>Quanto de vida os inimigos ganham só por estarem naquele mundo, contando todos os ciclos.</summary>
        public static float Vida(int world) => world switch { <= 1 => 1f, 2 => 1.6f, _ => 3.2f * Mathf.Pow(1.95f, world - 3) };
        public static float Dano(float threat) => 1f + 0.03f * threat + 0.0007f * threat * threat;
        public static float Pressa(float threat) => 1f + 0.6f * Mathf.Clamp01(threat / 72f);
    }

    /// <summary>A parte da partida que cuida de escolher caminho, salas sem saída, paredes falsas e da raiva da Fenda.</summary>
    public sealed partial class Partida
    {
        /// <summary>Um bit por etapa: o grupo foi pelo lado direito da bifurcação.</summary>
        public readonly Unity.Netcode.NetworkVariable<int> Lados = new Unity.Netcode.NetworkVariable<int>();
        /// <summary>Bits 0 a 7: salas sem saída vencidas. 8 a 15: paredes falsas quebradas. 16 a 23: baús secretos pegos.</summary>
        public readonly Unity.Netcode.NetworkVariable<int> Abertos = new Unity.Netcode.NetworkVariable<int>();
        /// <summary>A sala sem saída onde o grupo está lutando agora, ou -1.</summary>
        public readonly Unity.Netcode.NetworkVariable<sbyte> Beco = new Unity.Netcode.NetworkVariable<sbyte>(-1);
        public readonly Unity.Netcode.NetworkVariable<float> Raiva = new Unity.Netcode.NetworkVariable<float>();

        public float PressaGeral => Ameaca.Pressa(Raiva.Value);
        public Rota RotaAtual => SalaAtual != null && Beco.Value < 0 ? SalaAtual.Rota : Rota.Nenhuma;
        /// <summary>Onde a luta está acontecendo.</summary>
        public Sala SalaAtual => Beco.Value >= 0 && Beco.Value < Mundo.Becos.Count ? Mundo.Becos[Beco.Value] : Sala.Value >= 0 && Sala.Value < Mundo.Salas.Count ? Mundo.Salas[Sala.Value] : null;
        /// <summary>A sala sem saída que dá para visitar agora, ou -1.</summary>
        public int BecoLivre
        {
            get
            {
                if (Fase.Value != Fenda.Fase.Caminho || Sala.Value <= 0) return -1;
                int i = Mundo.BecoDe(Sala.Value - 1);
                return i >= 0 && (Abertos.Value & 1 << i) == 0 ? i : -1;
            }
        }

        float _threatExtra, _angry;
        readonly float[] _cracks = new float[8];

        void ServerRaiva()
        {
            float now = _cleared + _threatExtra + Tempo.Value / 120f;
            if (Mathf.Abs(now - Raiva.Value) < 0.2f) return;
            int before = Ameaca.Nivel(Raiva.Value), after = Ameaca.Nivel(now);
            Raiva.Value = now;
            if (after > before && Time.time > _angry) { _angry = Time.time + 5f; RaivaRpc((byte)after); }
        }

        [Unity.Netcode.Rpc(Unity.Netcode.SendTo.Everyone, InvokePermission = Unity.Netcode.RpcInvokePermission.Server)]
        void RaivaRpc(byte level)
        {
            Hud.Avisar(Ameaca.Nome[level].ToUpper(), "A Fenda está ficando mais brava.", Ameaca.Cor[level]);
            Sfx.Flat(ProceduralAudio.Roar(), 0.3f);
            Conquistas.Raiva(level);
        }

        // ---------- andar entre as salas ----------

        void ZerarRumos()
        {
            Lados.Value = 0; Abertos.Value = 0; Beco.Value = -1;
            System.Array.Clear(_cracks, 0, _cracks.Length);
        }

        /// <summary>Que portas ficam abertas enquanto o grupo anda até a etapa r.</summary>
        int PortasDe(int r)
        {
            int mask = 1 << r;
            if (Mundo.Salas[r].Outra != null) mask |= 1 << 8 + r;
            if (r > 0 && Mundo.Salas[r - 1].Outra != null) mask |= (Lados.Value & 1 << r - 1) != 0 ? 1 << 8 + r : 1 << 24 + r;
            if (r > 0 && Mundo.BecoDe(r - 1) >= 0) mask |= 1 << 16 + r - 1;
            return mask;
        }

        static int Contar(Sala room, float margin)
        {
            int n = 0;
            foreach (Jogador p in Jogador.Todos) if (p.Vivo && room.Dentro(p.transform.position, margin)) n++;
            return n;
        }

        IEnumerator Caminhar(int r)
        {
            Fase.Value = Fenda.Fase.Caminho;
            Beco.Value = -1;
            Sala.Value = (sbyte)r;
            Restantes.Value = 0;
            Portas.Value = PortasDe(r);
            Sala room = Mundo.Salas[r], other = room.Outra;
            float first = -1f, split = -1f;
            while (true)
            {
                yield return null;
                ServerAltar();
                int dead = BecoLivre;
                if (dead >= 0 && Vivos() > 0 && Contar(Mundo.Becos[dead], 0f) == Vivos())
                {
                    yield return Emboscada(dead);
                    Voltar(r);
                    first = split = -1f;
                    continue;
                }
                int secret = BauPerto();
                if (secret >= 0)
                {
                    Abertos.Value |= 1 << 16 + secret;
                    AvisoRpc(new FixedString128Bytes("SALA SECRETA"), new FixedString128Bytes("O gnomo jura que isso aqui era dele."));
                    foreach (Jogador p in Jogador.Todos) p.ServerPontos(500);
                    Debug.Log($"[RUN] baú secreto {secret}: {Mundo.Segredos[secret].Premio}");
                    yield return new WaitForSeconds(1f);
                    yield return Pagar(Mundo.Segredos[secret].Premio);
                    Voltar(r);
                    first = split = -1f;
                    continue;
                }
                int alive = Vivos(), left = Contar(room, 2.4f), right = other != null ? Contar(other, 2.4f) : 0, inside = left + right;
                if (alive == 0) continue;
                if (inside > 0 && first < 0f) { first = Time.time; Prazo.Value = 30f; }
                if (inside == alive)
                {
                    if (left == 0 || right == 0) break;
                    // Cada um foi para um lado: alguns segundos para se entenderem, depois vale a maioria.
                    if (split < 0f) { split = Time.time; AvisoRpc(new FixedString128Bytes("E AGORA?"), new FixedString128Bytes("O grupo se dividiu. Em 6 segundos a maioria decide.")); }
                    if (Time.time < split + 6f) continue;
                }
                else { split = -1f; if (first < 0f || Time.time < first + 30f) continue; }
                break;
            }
            if (other != null)
            {
                int left = Contar(room, 2.4f), right = Contar(other, 2.4f);
                bool turn = right > left || right == left && Random.value < 0.5f;
                Lados.Value = turn ? Lados.Value | 1 << r : Lados.Value & ~(1 << r);
                Mundo.Escolher(Lados.Value);
                room = Mundo.Salas[r];
                Debug.Log($"[RUN] bifurcação na sala {r + 1}: {Rotas.Nome[(int)room.Rota]} ({(turn ? "direita" : "esquerda")})");
            }
            bool pulled = false;
            foreach (Jogador p in Jogador.Todos) if (p.Vivo && !room.Dentro(p.transform.position, 2.4f)) { p.TeleportRpc(room.Entrada, 0f); pulled = true; }
            if (pulled) yield return new WaitForSeconds(0.6f);
            Portas.Value = 0;
            string where = r < Mundo.SalasPorMundo ? $"Sala {r + 1} de {Mundo.SalasPorMundo}" : "Chefe";
            AvisoRpc(new FixedString128Bytes(room.Nome), new FixedString128Bytes(room.Rota != Rota.Nenhuma ? $"{where}  ·  {Rotas.Nome[(int)room.Rota]}" : where));
            yield return new WaitForSeconds(1f);
        }

        void Voltar(int r)
        {
            Beco.Value = -1;
            Fase.Value = Fenda.Fase.Caminho;
            Portas.Value = PortasDe(r);
        }

        static int Vivos() { int n = 0; foreach (Jogador p in Jogador.Todos) if (p.Vivo) n++; return n; }

        int BauPerto()
        {
            for (int i = 0; i < Mundo.Segredos.Count && i < 8; i++)
            {
                if ((Abertos.Value & 1 << 8 + i) == 0 || (Abertos.Value & 1 << 16 + i) != 0) continue;
                Vector3 at = Mundo.Segredos[i].Bau;
                foreach (Jogador p in Jogador.Todos) if (p.Vivo && Vector2.Distance(new Vector2(p.transform.position.x, p.transform.position.z), new Vector2(at.x, at.z)) < 2f) return i;
            }
            return -1;
        }

        IEnumerator Pagar(Premio prize)
        {
            if (prize == Premio.Reliquia) yield return Premiar(OfertarReliquias, false);
            else if (prize == Premio.Carta) yield return Premiar(OfertarExtra, false);
            else
            {
                int shards = Mathf.RoundToInt(70f * Inflacao);
                foreach (Jogador p in Jogador.Todos) { p.ServerCacos(shards); FxRpc(FxKind.Cacos, p.Peito + p.Frente, default, 12f); }
                Fase.Value = Fenda.Fase.Caminho;
                yield return new WaitForSeconds(0.4f);
            }
        }

        /// <summary>Três cartas gerais ou de reforço, sem mexer no ritmo dos caminhos.</summary>
        Melhoria[] OfertarExtra(Jogador p)
        {
            var offer = new Melhoria[3];
            for (int i = 0; i < 3; i++)
                do offer[i] = i == 0 && p.Ficha.Path >= 0 ? (Random.value < 0.5f ? Melhoria.ForcaDoCaminho : Melhoria.AlcanceDoCaminho) : Dados.Gerais[Random.Range(0, Dados.Gerais.Length)];
                while (System.Array.IndexOf(offer, offer[i]) < i);
            return offer;
        }

        // ---------- sala sem saída ----------

        /// <summary>A porta bate, e a sala que parecia só um baú tem dono.</summary>
        IEnumerator Emboscada(int index)
        {
            Sala room = Mundo.Becos[index];
            Portas.Value = 0;
            Beco.Value = (sbyte)index;
            Altar.Value = Vector3.zero;
            AvisoRpc(new FixedString128Bytes("EMBOSCADA"), new FixedString128Bytes($"{room.Nome}. O baú paga {Rotas.Paga[(int)room.Premio]}."));
            Debug.Log($"[RUN] emboscada em {room.Nome}, paga {room.Premio}, sala {Sala.Value}");
            yield return new WaitForSeconds(0.8f);
            Fase.Value = Fenda.Fase.Luta;
            float since = Time.time;
            int players = Mathf.Max(1, Jogador.Todos.Count);
            float more = 1f + 0.5f * (players - 1), crowd = 1f + Mathf.Min(0.6f, Raiva.Value * 0.012f);
            Bicho[] kinds = Tipos(Tema(_world));
            Ondas.Value = 2;
            _elitesLeft = 99;
            for (int w = 0; w < 2; w++)
            {
                Onda.Value = (byte)(w + 1);
                var queue = new List<(Bicho Kind, bool Elite)>();
                void Add(int kind, float count, bool elite) { for (int i = 0; i < Mathf.RoundToInt(count * more * crowd); i++) queue.Add((kinds[kind], elite)); }
                if (w == 0) { Add(0, 4f, false); Add(1, 1f, false); Add(3, 1f, false); Add(0, 1f, true); }
                else { Add(0, 3f, false); Add(1, 2f, false); Add(2, 1f, _world > 1); Add(0, 1f, true); Add(1, 1f, true); }
                while (queue.Count > 0 || _spawning > 0 || InimigosVivos > (w == 0 ? 1 : 0))
                {
                    if (queue.Count > 0 && InimigosVivos + _spawning < 7 + players * 2)
                    {
                        ServerNasce(queue[0].Kind, Ponto(room), queue[0].Elite ? UmElite(queue[0].Kind) : Elite.Nenhum);
                        queue.RemoveAt(0);
                    }
                    Restantes.Value = queue.Count + _spawning + InimigosVivos;
                    if (queue.Count == 0 && _spawning == 0 && InimigosVivos <= 4) Desencalhar(room);
                    yield return new WaitForSeconds(0.2f);
                }
            }
            Restantes.Value = 0; Ondas.Value = 0;
            Abertos.Value |= 1 << index;
            foreach (Jogador p in Jogador.Todos) p.ServerPontos(400 + 40 * _cleared);
            ServerXp(0.35f);
            Debug.Log($"[RUN] emboscada vencida em {Time.time - since:0} s");
            yield return new WaitForSeconds(1.2f);
            Engenho.LimparTudo();
            foreach (Jogador p in Jogador.Todos) if (!p.Vivo) p.ServerRevive(0.4f);
            yield return Pagar(room.Premio);
        }

        // ---------- paredes falsas ----------

        /// <summary>Um golpe ou explosão pegou perto de uma parede rachada.</summary>
        public void ServerRacha(int secret, float force, Vector3 at)
        {
            if (secret < 0 || secret >= 8 || (Abertos.Value & 1 << 8 + secret) != 0) return;
            _cracks[secret] += force;
            FxRpc(FxKind.Block, at, (Mundo.Segredos[secret].Painel - Mundo.Segredos[secret].Parede.center).normalized, 1f);
            if (_cracks[secret] < 3f) return;
            Abertos.Value |= 1 << 8 + secret;
            Debug.Log($"[RUN] parede falsa {secret} quebrada");
        }

        /// <summary>Quem não quer gastar bala pode empurrar a parede segurando o botão de usar.</summary>
        void ServerEmpurrar()
        {
            for (int i = 0; i < Mundo.Segredos.Count && i < 8; i++)
            {
                if ((Abertos.Value & 1 << 8 + i) != 0) continue;
                Vector3 at = Mundo.Segredos[i].Painel;
                if (!Jogador.Todos.Exists(p => p.Vivo && p.Has(Pose.Usando) && Vector3.Distance(p.Peito, at) < 2.4f)) continue;
                _cracks[i] += Time.deltaTime * 2.4f;
                if (_cracks[i] >= 3f) ServerRacha(i, 0f, at);
            }
        }

        // ---------- ácido ----------

        sealed class Acido { public Inimigo By; public Vector3 At; public float Radius, Damage, Until, Next; }
        readonly List<Acido> _acid = new List<Acido>();

        /// <summary>Poça que só machuca jogadores: meio segundo parado nela já dói.</summary>
        public void ServerAcido(Inimigo by, Vector3 at, float radius, float damage, float seconds, Chao kind = Chao.Acido)
        {
            at = Mundo.NoChao(at);
            PocaRpc(at, radius, seconds, kind);
            if (_acid.Count > 36) _acid.RemoveAt(0);
            _acid.Add(new Acido { By = by, At = at, Radius = radius, Damage = damage, Until = Time.time + seconds, Next = Time.time + 0.35f });
        }

        void ServerPocas()
        {
            for (int i = _acid.Count - 1; i >= 0; i--)
            {
                Acido a = _acid[i];
                if (Time.time > a.Until || Fase.Value != Fenda.Fase.Luta) { _acid.RemoveAt(i); continue; }
                if (Time.time < a.Next) continue;
                a.Next = Time.time + 0.5f;
                foreach (Jogador p in Jogador.Todos.ToArray())
                {
                    Vector3 d = p.transform.position - a.At;
                    if (p.Vivo && d.y < 0.9f && new Vector2(d.x, d.z).magnitude < a.Radius) p.ServerHit(a.Damage * 0.5f, a.At, a.By, true);
                }
            }
        }

        static Bicho[] Tipos(int theme) => theme switch
        {
            1 => new[] { Bicho.Esqueleto, Bicho.Besteiro, Bicho.Brutamontes, Bicho.Barril, Bicho.Espectro },
            2 => new[] { Bicho.Robo, Bicho.Drone, Bicho.Cao, Bicho.Mina, Bicho.Antena },
            _ => new[] { Bicho.Saqueador, Bicho.Bandoleiro, Bicho.Tatu, Bicho.Dinamiteiro, Bicho.Totem }
        };
        static Bicho MiniDe(int theme) => theme switch { 1 => Bicho.Carcereiro, 2 => Bicho.Compactador, _ => Bicho.Xerife };
        static Bicho ChefeDe(int theme) => theme switch { 1 => Bicho.Rei, 2 => Bicho.Guindaste, _ => Bicho.Escorpiao };

        static Elite UmElite(Bicho kind)
        {
            var pick = (Elite)Random.Range(1, (int)Elite.Total);
            return kind is Bicho.Drone or Bicho.Tatu && pick is Elite.Eletrico or Elite.Gigante ? Elite.Veloz : pick;
        }
    }
}
