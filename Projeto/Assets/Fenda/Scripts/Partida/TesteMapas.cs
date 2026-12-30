using System.Collections;
using UnityEngine;
using UnityEngine.AI;

namespace Fenda
{
    /// <summary>-piloto -mapas N: monta N mapas de cada mundo e confere se dá para andar a pé até cada sala, beco e baú secreto.</summary>
    public sealed class TesteMapas : MonoBehaviour
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Start0() { if (Config.Argument("-mapas") != null) new GameObject("TesteMapas").AddComponent<TesteMapas>(); }

        IEnumerator Start()
        {
            int.TryParse(Config.Argument("-mapas"), out int count);
            yield return new WaitForSecondsRealtime(1f);
            int bad = 0;
            for (int world = 1; world <= Mundo.Mundos; world++)
            {
                int dead = 0, secrets = 0, noDead = 0;
                float slow = 0f;
                for (int seed = 1; seed <= count; seed++)
                {
                    float at = Time.realtimeSinceStartup;
                    Mundo.Montar(world, seed * 7919);
                    slow = Mathf.Max(slow, Time.realtimeSinceStartup - at);
                    yield return null;
                    void Check(string what, Vector3 to)
                    {
                        var path = new NavMeshPath();
                        if (NavMesh.SamplePosition(to, out NavMeshHit b, 2f, NavMesh.AllAreas) && NavMesh.SamplePosition(new Vector3(0f, 0.1f, 4f), out NavMeshHit a, 2f, NavMesh.AllAreas) && NavMesh.CalculatePath(a.position, b.position, NavMesh.AllAreas, path) && path.status == NavMeshPathStatus.PathComplete) return;
                        bad++;
                        Debug.Log($"[TESTE] FALHOU mundo {world} semente {seed * 7919}: não dá para chegar em {what} {to}");
                    }
                    foreach (Sala s in Mundo.Salas) { Check(s.Nome + " passo " + s.Passo, s.Entrada); if (s.Passo < Mundo.SalasPorMundo) Check("fim de " + s.Nome, s.Centro + Vector3.forward * (s.Comprimento * 0.5f - 2f)); if (s.Outra != null) { Check(s.Outra.Nome + " do outro lado, passo " + s.Passo, s.Outra.Entrada); Check("fim de " + s.Outra.Nome, s.Outra.Centro + Vector3.forward * (s.Outra.Comprimento * 0.5f - 2f)); } }
                    foreach (Sala s in Mundo.Becos) { Check(s.Nome, s.Entrada); Check("meio de " + s.Nome, s.Centro); }
                    foreach (Segredo s in Mundo.Segredos) Check("baú secreto", s.Bau + (s.Painel - s.Bau).normalized * 1.2f);
                    dead += Mundo.Becos.Count; secrets += Mundo.Segredos.Count;
                    if (Mundo.Becos.Count == 0) noDead++;
                }
                Debug.Log($"[TESTE] mapas do mundo {world}: {count} montados, {dead / (float)count:0.0} becos e {secrets / (float)count:0.0} secretas por mapa, {noDead} sem beco, montagem mais lenta {slow * 1000f:0} ms");
            }
            Debug.Log($"[TESTE] mapas: {(bad == 0 ? "TUDO CERTO" : bad + " FALHA(S)")}");
            Application.Quit();
        }
    }
}
