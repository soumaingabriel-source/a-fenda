using Unity.Netcode;
using UnityEngine;

namespace Fenda
{
    /// <summary>
    /// XP do grupo. Antes toda sala dava uma carta e, no fim, os inimigos viravam papel. Agora a sala enche uma barra,
    /// e a carta só vem quando ela completa: mais ou menos uma a cada duas salas.
    /// </summary>
    public sealed partial class Partida
    {
        /// <summary>Quanto da barra já encheu, de 0 a 1.</summary>
        public readonly NetworkVariable<float> Xp = new NetworkVariable<float>();
        /// <summary>Quantas cartas de nível o grupo já ganhou.</summary>
        public readonly NetworkVariable<byte> NivelXp = new NetworkVariable<byte>();

        float _xp;

        /// <summary>O primeiro nível sai já na primeira sala, porque é ele que escolhe o caminho.</summary>
        static float Custo(int level) => level == 0 ? 1f : 2.1f + 0.08f * Mathf.Min(12, level);

        /// <summary>Quantas cartas de nível alguém tem ao chegar numa sala, contando desde o começo. Para os testes e para o menu de debug.</summary>
        public static int NiveisAte(int rooms)
        {
            float have = rooms * 1.12f;
            int level = 0;
            while (have >= Custo(level)) have -= Custo(level++);
            return level;
        }

        void ServerXp(float amount)
        {
            if (!IsServer) return;
            _xp += amount;
            Xp.Value = Mathf.Clamp01(_xp / Custo(_rewards));
        }

        bool SubiuDeNivel()
        {
            if (_xp < Custo(_rewards)) return false;
            _xp = Mathf.Min(_xp - Custo(_rewards), 1f);
            return true;
        }

        void MostraXp() { NivelXp.Value = (byte)Mathf.Min(255, _rewards); Xp.Value = Mathf.Clamp01(_xp / Custo(_rewards)); }

        /// <summary>O que a sala rende: a horda paga mais, o atalho paga menos.</summary>
        static float XpDaSala(Rota road) => road switch { Rota.Horda => 1.8f, Rota.Cacada => 1.15f, Rota.Calma => 0.6f, _ => 1f };
    }
}
