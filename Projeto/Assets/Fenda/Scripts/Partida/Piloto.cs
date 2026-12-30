using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace Fenda
{
    /// <summary>
    /// Piloto automático dos testes (-piloto): joga a run inteira pelos mesmos comandos de uma pessoa.
    /// -caminho 0..2 escolhe o caminho; -runs N joga N runs; -forte e -imortal ajudam a testar só o fluxo.
    /// </summary>
    public static class Piloto
    {
        public static bool NaoAjuda;
        public static readonly bool On = Config.Flag("-piloto");
        static readonly int Path = int.TryParse(Config.Argument("-caminho"), out int p) ? p : -1;
        static NavMeshPath s_path;
        static float s_repath, s_strafe = 1f, s_strafeAt, s_dash, s_pick, s_block, s_stuck, s_jump, s_ready, s_report;
        static Vector3 s_goal, s_last;
        static bool s_wasHeld;
        static Inimigo s_target;
        static float s_slide, s_altar, s_buy;
        static readonly int Deep = int.TryParse(Config.Argument("-fundo"), out int d) ? d : 0;

        public static Comando Decidir(Jogador me)
        {
            var cmd = new Comando();
            Partida match = Partida.Atual;
            if (match == null) return cmd;
            Fase phase = match.Fase.Value;
            if (phase == Fase.Conversa && Jogador.Todos.Find(p => p != me) is Jogador friend)
            {
                Vector3 d = friend.Olho - me.Olho;
                cmd.Look = new Vector2(Mathf.DeltaAngle(me.Yaw, Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg), -me.Pitch - 6f) * 0.15f;
                return cmd;
            }
            if (phase == Fase.Lobby)
            {
                s_ready += Time.deltaTime;
                if (s_ready > 1.2f && !me.Pronto.Value) { me.Pronto.Value = true; s_ready = 0f; }
                Walk(me, new Vector3(Mathf.Sin(Time.time) * 5f, 0f, Mathf.Cos(Time.time) * 5f), ref cmd);
                return cmd;
            }
            if (phase == Fase.Recompensa && me.Escolhendo.Value && match.MinhaOferta != null)
            {
                s_pick += Time.deltaTime;
                if (s_pick > 1f) { s_pick = 0f; me.EscolherRpc(Dados.EhReliquia(match.MinhaOferta[0]) ? Random.Range(0, 3) : me.Ficha.Path < 0 ? (Path >= 0 ? Path : Random.Range(0, Dados.Caminhos)) : Escolha(me, match.MinhaOferta)); }
                return cmd;
            }
            if (phase == Fase.Votacao && match.MeuVoto < 0) { match.MeuVoto = match.Decidindo ? match.Fundo.Value < Deep ? 1 : 0 : Random.Range(0, 3); me.VotarRpc(match.MeuVoto); return cmd; }
            if (phase == Fase.Loja && me.Escolhendo.Value && match.LojaPrecos != null)
            {
                s_buy += Time.deltaTime;
                if (s_buy < 0.7f) return cmd;
                s_buy = 0f;
                int[] price = match.LojaPrecos;
                int money = me.Cacos.Value, slot = 5;
                if (me.Hp.Value < me.Ficha.MaxHp * 0.6f && money >= price[3]) slot = 3;
                else for (int i = 2; i >= 0; i--) if (match.LojaCartas[i] != 255 && money >= price[i]) slot = i;
                me.ComprarRpc(slot);
                return cmd;
            }
            if (phase == Fase.Luta) s_altar = 0f;
            else if (phase == Fase.Caminho && match.Altar.Value != Vector3.zero && me.Vivo && me.OwnerClientId == 0 && (Config.Flag("-altar") || match.Sala.Value % 2 == 1) && (s_altar += Time.deltaTime) < 14f)
            {
                if (Vector3.Distance(match.Altar.Value, me.transform.position) < 2.6f) cmd.Use = true; else Walk(me, match.Altar.Value, ref cmd);
                return cmd;
            }
            if (me.EstadoNet.Value == Estado.Caido) { cmd.Use = true; return cmd; }
            if (NaoAjuda && phase == Fase.Luta) return cmd; // teste: fica olhando o amigo no chão
            if (!me.Vivo) return cmd;

            Jogador fallen = Jogador.Todos.Find(f => f != me && f.EstadoNet.Value == Estado.Caido);
            if (phase == Fase.Luta && me.Classe == Classe.Cavaleiro && Config.Flag("-duplas") && Jogador.Todos.Find(p => p.Classe == Classe.Cacadora) is Jogador hunter)
            {
                // Teste da dupla: escudo na frente da flecha.
                Vector3 front = hunter.transform.position + hunter.Frente * 1.4f;
                if (Vector3.Distance(front, me.transform.position) > 0.7f) Walk(me, front, ref cmd);
                cmd.AltHeld = true;
                return cmd;
            }
            s_target = Target(me);
            if (fallen != null && (s_target == null || Vector3.Distance(fallen.transform.position, me.transform.position) < 14f))
            {
                float d = Vector3.Distance(fallen.transform.position, me.transform.position);
                if (d < 2f) { cmd.Use = true; if (s_target != null) Fight(me, ref cmd, false); return cmd; }
                Walk(me, fallen.transform.position, ref cmd);
                return cmd;
            }
            if (s_target != null && Time.time > s_report) { s_report = Time.time + 12f; Debug.Log($"[PILOTO] em {me.transform.position} alvo {s_target.Kind} em {s_target.transform.position} vida {s_target.Hp.Value:0}, vejo {!Physics.Linecast(me.Olho, s_target.Centro, Camadas.Solido)}, meta {s_goal}, caminho {s_path?.status}"); }
            if (s_target != null) { Fight(me, ref cmd, true); return cmd; }
            if (s_wasHeld) { cmd.FireUp = true; s_wasHeld = false; }
            if (phase == Fase.Caminho && match.Sala.Value >= 0 && match.Sala.Value < Mundo.Salas.Count)
            {
                Sala next = Mundo.Salas[match.Sala.Value];
                if (Desvio(me, match, ref cmd)) return cmd;
                if (next.Outra != null && !next.Dentro(me.transform.position, 2.4f))
                {
                    // Todos os pilotos escolhem o mesmo lado; com -brigados, cada um vai para o seu.
                    int side = Config.Flag("-brigados") ? (int)me.OwnerClientId : Lado >= 0 ? Lado : (int)next.Z0 + match.Sala.Value;
                    if (side % 2 == 1) next = next.Outra;
                }
                Walk(me, next.Entrada + new Vector3((me.OwnerClientId % 4) * 1.4f - 2f, 0f, 1.5f), ref cmd);
            }
            return cmd;
        }

        static readonly int Lado = int.TryParse(Config.Argument("-lado"), out int side) ? side : -1;
        static float s_detour;
        static int s_detourAt = -1;

        /// <summary>Entra na sala sem saída e procura parede rachada na sala que acabou de limpar.</summary>
        static bool Desvio(Jogador me, Partida match, ref Comando cmd)
        {
            int key = match.Sala.Value + Mundo.Qual * 100 + match.Fundo.Value * 1000;
            if (s_detourAt != key) { s_detourAt = key; s_detour = 0f; }
            if (Config.Flag("-reto") || (s_detour += Time.deltaTime) > 45f) return false;
            for (int i = 0; i < Mundo.Segredos.Count; i++)
            {
                Segredo s = Mundo.Segredos[i];
                if (s.Passo != match.Sala.Value - 1 || (match.Abertos.Value & 1 << 16 + i) != 0) continue;
                if ((match.Abertos.Value & 1 << 8 + i) != 0) { Walk(me, s.Bau, ref cmd); return true; }
                Vector3 inside = (s.Painel - s.Parede.center).normalized, stand = s.Painel + inside * 1.6f; stand.y = 0.1f;
                if (Vector3.Distance(me.transform.position, stand) > 1.2f) { Walk(me, stand, ref cmd); return true; }
                Quaternion want = Quaternion.LookRotation(s.Painel - me.Olho);
                cmd.Look = new Vector2(Mathf.DeltaAngle(me.Yaw, want.eulerAngles.y), -Mathf.DeltaAngle(0f, want.eulerAngles.x) - me.Pitch) * 0.2f;
                // Metade do tempo batendo, metade empurrando: as duas formas ficam testadas.
                if (i % 2 == 0 && s_detour < 30f) { bool tap = Mathf.Repeat(Time.time, 1f) < 0.8f; cmd.FireHeld = tap; cmd.FireDown = tap && !s_wasHeld; cmd.FireUp = !tap && s_wasHeld; s_wasHeld = tap; }
                else cmd.Use = true;
                return true;
            }
            int dead = match.BecoLivre;
            bool well = me.Hp.Value > me.Ficha.MaxHp * 0.45f || Jogador.Todos.Count > 1;
            if (dead < 0 || !well || Config.Flag("-sembeco")) return false;
            Walk(me, Mundo.Becos[dead].Centro, ref cmd);
            return true;
        }

        /// <summary>Sobe o caminho primeiro, mas não deixa passar habilidade nova nem dupla.</summary>
        static int Escolha(Jogador me, Melhoria[] offer)
        {
            if (Dados.EhDupla(offer[2]) && Random.value < 0.6f) return 2;
            if (me.Ficha.Segunda < 0 && Dados.EhSegunda(offer[1])) return 1;
            return Dados.CaminhoDe(offer[0]) >= 0 || Random.value < 0.4f ? 0 : Random.Range(1, 3);
        }

        static Inimigo Target(Jogador me)
        {
            Inimigo best = null;
            float score = float.MaxValue;
            foreach (Inimigo e in Inimigo.Todos)
            {
                if (!e.Vivo) continue;
                float d = Vector3.Distance(e.Centro, me.Peito);
                if (Physics.Linecast(me.Olho, e.Centro, Camadas.Solido)) d += 25f;
                if (me.Classe == Classe.Cavaleiro && e.Kind == Bicho.Drone) d += 12f;
                if (e.Suporte && me.Classe != Classe.Cavaleiro) d *= 0.6f;
                if (e.Bomba && me.Classe != Classe.Cavaleiro) d *= d < 5f ? 0.4f : 0.8f;
                if (e == s_target) d *= 0.8f;
                if (d < score) { score = d; best = e; }
            }
            return best;
        }

        static void Fight(Jogador me, ref Comando cmd, bool move)
        {
            Inimigo e = s_target;
            bool knight = me.Classe == Classe.Cavaleiro, sees = !Physics.Linecast(me.Olho, e.Centro, Camadas.Solido);
            Vector3 aim = e.Centro;
            Alvo weak = e.Zonas.Find(z => z != null && z.Fraco);
            if (weak != null && (e.Chefe || Mathf.Repeat(Time.time, 3f) < 1.2f) && !Physics.Linecast(me.Olho, weak.transform.position, Camadas.Solido)) aim = weak.transform.position;
            float distance = Vector3.Distance(me.Peito, e.Centro) - e.Raio;
            bool swapped = me.Ficha.ArmaNova;
            if (me.Classe == Classe.Cacadora && !swapped) aim += Vector3.up * distance * 0.018f;
            Quaternion want = Quaternion.LookRotation(aim - me.Olho);
            float yaw = Mathf.DeltaAngle(me.Yaw, want.eulerAngles.y), pitch = -Mathf.DeltaAngle(0f, want.eulerAngles.x) - me.Pitch;
            float turn = 1f - Mathf.Exp(-13f * Time.deltaTime);
            cmd.Look = new Vector2(Mathf.Clamp(yaw * turn, -9f, 9f), Mathf.Clamp(pitch * turn, -7f, 7f));
            bool aimed = Mathf.Abs(yaw) < (knight ? 30f : swapped && me.Classe == Classe.Soldado ? 14f : 5f) && Mathf.Abs(pitch) < (knight ? 40f : 6f);

            // Lança, escopeta e lança-chamas têm cada um o seu alcance.
            float arm = swapped ? me.Classe switch { Classe.Cavaleiro => 4f, Classe.Soldado => 6.5f, Classe.Pistoleiro => 13f, _ => 30f } : 99f;
            bool reach = knight ? distance < (swapped ? arm : 2.6f) && Mathf.Abs(e.Centro.y - me.Peito.y) < 3.4f : sees && distance < arm;
            bool fire = reach && aimed;
            switch (me.Classe)
            {
                case Classe.Pistoleiro:
                    cmd.FireHeld = fire;
                    cmd.FireDown = fire && Time.time > s_block;
                    if (cmd.FireDown) s_block = Time.time + 0.2f;
                    break;
                case Classe.Cacadora when swapped:
                    cmd.FireHeld = fire;
                    cmd.AltDown = fire && distance < 9f;
                    break;
                case Classe.Cacadora:
                    cmd.FireHeld = sees && (me.Arma == null || me.Arma.Carga < 0.97f || !aimed);
                    cmd.FireDown = cmd.FireHeld && !s_wasHeld;
                    cmd.FireUp = !cmd.FireHeld && s_wasHeld;
                    s_wasHeld = cmd.FireHeld;
                    break;
                case Classe.Cavaleiro:
                    bool guard = Mathf.Repeat(Time.time, 3.4f) < 0.7f && distance < 9f;
                    cmd.AltHeld = guard;
                    cmd.AltDown = guard && Mathf.Repeat(Time.time, 3.4f) < Time.deltaTime * 1.5f;
                    bool ranged = me.Ficha.Is(1, 2) && sees && aimed && distance < 16f;
                    cmd.FireHeld = false;
                    if (swapped && !guard && !fire && sees && aimed && distance < 20f)
                    {
                        // Longe: carrega e arremessa a lança.
                        cmd.FireHeld = me.Arma.Carga < 0.97f;
                        cmd.AltHeld = cmd.AltDown = false;
                        break;
                    }
                    if (!guard && (fire || ranged) && Time.time > s_block) { cmd.FireDown = true; cmd.FireUp = true; s_block = Time.time + 0.12f; }
                    break;
                default: cmd.FireHeld = fire; cmd.FireDown = fire; break;
            }
            cmd.Ability = sees && aimed && distance < (knight ? 8f : 15f) && (!knight || distance > 3f || e.Chefe);
            cmd.Second = sees && aimed && (me.Classe != Classe.Cavaleiro && !(me.Classe == Classe.Cacadora && me.Ficha.Segunda == 1) || distance < (me.Ficha.Segunda == 3 ? 4f : 7f));
            if (!move) return;

            // Corre dos avisos no chão e fica de lado, como alguém jogando de verdade.
            if (Time.time > s_strafeAt) { s_strafeAt = Time.time + Random.Range(0.7f, 1.8f); s_strafe = Random.value < 0.5f ? -1f : 1f; }
            float near = knight ? (swapped ? 2.8f : 1.6f) : swapped && me.Classe != Classe.Cacadora ? arm * 0.6f : e.Chefe ? 11f : 8f;
            Vector3 flat = e.transform.position - me.transform.position; flat.y = 0f; flat.Normalize();
            Vector3 way;
            if (!sees && !knight || distance > near + (knight ? 0.6f : Mathf.Min(7f, arm * 0.35f))) way = Route(me, e.Kind == Bicho.Drone ? Mundo.NoChao(e.transform.position) : e.transform.position);
            else way = (Vector3.Cross(Vector3.up, flat) * s_strafe + (distance < near * 0.7f && !knight ? -flat : Vector3.zero)).normalized;
            if (Fx.PerigoEm(me.transform.position, out Vector3 away)) { way = away; if (Time.time > s_dash) { s_dash = Time.time + 1.4f; cmd.Dash = true; } }
            if (e.Kind == Bicho.Guindaste && Random.value < Time.deltaTime * 1.1f) cmd.Jump = true;
            // Movimento novo: desliza de vez em quando e, perto do inimigo, pula para despencar em cima.
            if (Time.time > s_slide)
            {
                if (me.Move.Grounded && distance < 4f && !e.Bomba && Random.value < 0.35f) { cmd.Jump = true; s_slide = Time.time + 0.28f; s_slam = true; }
                else if (s_slam) { cmd.Slide = true; s_slam = false; s_slide = Time.time + 2.5f; }
                else { cmd.Slide = me.Move.Grounded; s_slide = Time.time + Random.Range(2f, 5f); }
            }
            Move(me, way, ref cmd);
        }

        static bool s_slam;

        static void Walk(Jogador me, Vector3 to, ref Comando cmd)
        {
            Vector3 way = Route(me, to);
            if (way.sqrMagnitude > 0.01f)
            {
                float yaw = Mathf.DeltaAngle(me.Yaw, Quaternion.LookRotation(way).eulerAngles.y);
                cmd.Look = new Vector2(Mathf.Clamp(yaw * 0.12f, -8f, 8f), -me.Pitch * 0.1f);
            }
            Move(me, way, ref cmd);
        }

        static void Move(Jogador me, Vector3 way, ref Comando cmd)
        {
            Vector3 local = Quaternion.Euler(0f, -me.Yaw, 0f) * way;
            cmd.Move = Vector2.ClampMagnitude(new Vector2(local.x, local.z), 1f);
            if (way.sqrMagnitude < 0.1f) return;
            if ((me.transform.position - s_last).magnitude > 0.6f) { s_last = me.transform.position; s_stuck = Time.time; }
            if (Time.time - s_stuck > 20f) { s_stuck = Time.time; Debug.Log($"[PRESO] em {me.transform.position}, meta {s_goal}, caminho {s_path?.status}, encosta em: {string.Join(", ", System.Array.ConvertAll(Physics.OverlapCapsule(me.transform.position + Vector3.up * 0.5f, me.transform.position + Vector3.up * 1.4f, 0.75f, Camadas.Solido, QueryTriggerInteraction.Ignore), c => c.name + " " + c.bounds.center + c.bounds.size))}"); me.DestravarRpc(); }
            if (Time.time - s_stuck > 0.9f && Time.time > s_jump) { cmd.Jump = true; s_jump = Time.time + 0.6f; s_strafe = -s_strafe; }
        }

        static Vector3 Route(Jogador me, Vector3 to)
        {
            Vector3 at = me.transform.position;
            if (Time.time > s_repath || (s_goal - at).sqrMagnitude < 0.5f)
            {
                s_repath = Time.time + 0.35f;
                s_goal = to;
                s_path ??= new NavMeshPath();
                if (NavMesh.SamplePosition(at, out NavMeshHit a, 3f, NavMesh.AllAreas) && NavMesh.SamplePosition(to, out NavMeshHit b, 5f, NavMesh.AllAreas) && NavMesh.CalculatePath(a.position, b.position, NavMesh.AllAreas, s_path))
                    foreach (Vector3 corner in s_path.corners) { Vector3 flat = corner - at; flat.y = 0f; if (flat.magnitude > 0.8f) { s_goal = corner; break; } }
            }
            Vector3 way = s_goal - at; way.y = 0f;
            return way.magnitude < 0.3f ? Vector3.zero : way.normalized;
        }
    }
}
