using System.Collections.Generic;
using UnityEngine;

namespace Fenda
{
    /// <summary>
    /// A arma em peças, mudando de cara a cada nível do caminho. A mesma montagem serve para a tela do dono e para a mão do boneco.
    /// </summary>
    public sealed class ModeloArma
    {
        public Transform Root, Right, Left, Drum, Drum2, Barrels, Arrow, StringUp, StringDown, HandPull, Dome;
        public Transform Muzzle, Muzzle2;
        public readonly List<Transform> Orbit = new List<Transform>();
        public readonly List<Light> Lights = new List<Light>();
        public Vector3 BowTip = new Vector3(0f, 0.62f, -0.12f);
        public float Spin, SpinSpeed, Draw, BladeLength = 0.95f;
        Classe _class;
        int _path, _level;
        bool _fp;

        static Material Metal(float shade = 1f, float wear = 0.35f) => Mats.Var("arma_metal", new Color(shade, shade, shade * 1.02f), 2.5f, wear);
        static Material Leather(Color c) => Mats.Var("arma_couro", c, 3f, 0.7f);
        static Material Gold => Mats.Var("arma_metal", new Color(1.25f, 0.9f, 0.35f), 2.5f, 0.1f);

        public static ModeloArma Montar(Transform parent, Classe c, int path, int level, bool fp)
        {
            var m = new ModeloArma { _class = c, _path = path, _level = path < 0 ? 0 : level, _fp = fp };
            m.Root = Kit.Group(parent, "Arma" + c);
            m.Right = Kit.Group(m.Root, "Direita");
            m.Left = Kit.Group(m.Root, "Esquerda");
            switch (c)
            {
                case Classe.Pistoleiro when path == Dados.CaminhoDaArma: m.Escopeta(); break;
                case Classe.Cavaleiro when path == Dados.CaminhoDaArma: m.LancaEscudo(); break;
                case Classe.Soldado when path == Dados.CaminhoDaArma: m.LancaChamas(); break;
                case Classe.Cacadora when path == Dados.CaminhoDaArma: m.Facas(); break;
                case Classe.Pistoleiro: m.Revolveres(); break;
                case Classe.Cavaleiro: m.EspadaEscudo(); break;
                case Classe.Soldado: m.Fuzil(); break;
                case Classe.Cacadora: m.Arco(); break;
            }
            if (fp) Kit.NoShadow(m.Root);
            return m;
        }

        int L(int path) => _path == path ? _level : 0;

        void Light(Transform at, Color color, float power, float range)
        {
            if (!_fp) return;
            var light = Kit.Group(at, "Luz", new Vector3(0f, 0.2f, 0.1f)).gameObject.AddComponent<Light>();
            light.color = color; light.intensity = power; light.range = range; light.shadows = LightShadows.None;
            Lights.Add(light);
        }

        /// <summary>Braço em primeira pessoa: mão fechada no cabo e antebraço indo para fora da tela.</summary>
        void Arm(Transform group, Vector3 hand, Vector3 elbow)
        {
            if (!_fp) return;
            Color c = Dados.Cor[(int)_class];
            Material sleeve = Mats.Var("arma_couro", c * 0.75f, 2f, 0.8f), glove = Leather(new Color(0.42f, 0.27f, 0.17f)), trim = _class == Classe.Cavaleiro ? Metal(0.95f) : Mats.Flat(c * 0.45f);
            Transform arm = Kit.Group(group, "Braco", hand);
            Kit.Box(arm, Vector3.zero, new Vector3(0.085f, 0.095f, 0.1f), glove);
            for (int i = 0; i < 4; i++) Kit.Box(arm, new Vector3(-0.012f, 0.033f - i * 0.022f, 0.052f), new Vector3(0.08f, 0.02f, 0.035f), glove);
            Vector3 along = elbow - hand;
            Transform fore = Kit.Group(arm, "Antebraco");
            fore.localRotation = Quaternion.LookRotation(along);
            float len = along.magnitude;
            Kit.Tube(fore, Vector3.forward * (0.05f + len * 0.5f), 0.052f, len, sleeve, new Vector3(90f, 0f, 0f), 1.35f);
            Kit.Tube(fore, Vector3.forward * 0.075f, 0.062f, 0.05f, trim, new Vector3(90f, 0f, 0f));
            Kit.Tube(fore, Vector3.forward * (len * 0.6f), 0.07f, 0.045f, trim, new Vector3(90f, 0f, 0f));
        }

        // ---------- armas do quarto caminho ----------

        void Escopeta()
        {
            Transform g = Right;
            bool cannon = _level >= 4, hot = _level >= 3;
            Material steel = Metal(0.8f), dark = Metal(0.4f), wood = Leather(new Color(0.55f, 0.28f, 0.14f));
            float fat = 1f + (_level - 1) * 0.14f + (cannon ? 0.35f : 0f), len = 0.42f;
            Kit.Box(g, new Vector3(0f, 0f, 0f), new Vector3(0.062f, 0.085f, 0.2f), dark);
            Kit.Box(g, new Vector3(0f, -0.035f, -0.2f), new Vector3(0.046f, 0.095f, 0.26f), wood, new Vector3(9f, 0f, 0f));
            Kit.Box(g, new Vector3(0f, -0.085f, -0.07f), new Vector3(0.036f, 0.1f, 0.045f), wood, new Vector3(20f, 0f, 0f));
            foreach (int s in new[] { -1, 1 })
            {
                Kit.Tube(g, new Vector3(s * 0.023f * fat, 0.02f, 0.1f + len * 0.5f), 0.023f * fat, len, steel, new Vector3(90f, 0f, 0f), cannon ? 1.6f : 1f);
                Kit.Tube(g, new Vector3(s * 0.023f * fat, 0.02f, 0.101f + len), 0.017f * fat * (cannon ? 1.6f : 1f), 0.004f, hot ? Mats.Glow(Fx.Fire, 4f) : Mats.Flat(Color.black), new Vector3(90f, 0f, 0f));
                Kit.Box(g, new Vector3(s * 0.02f, 0.055f, -0.07f), new Vector3(0.012f, 0.03f, 0.016f), steel, new Vector3(-30f, 0f, 0f));
            }
            Kit.Box(g, new Vector3(0f, -0.02f * fat, 0.27f), new Vector3(0.07f * fat, 0.045f, 0.2f), wood);
            for (int i = 0; i < _level; i++) Kit.Box(g, new Vector3(0f, 0.02f, 0.16f + i * 0.085f), new Vector3(0.1f * fat, 0.055f * fat, 0.016f), hot ? Mats.Glow(Fx.Fire, 1.8f) : Gold);
            if (_level >= 2) for (int i = 0; i < 4; i++) Kit.Tube(g, new Vector3(0.042f, 0.01f, -0.06f + i * 0.036f), 0.012f, 0.06f, Mats.Flat(new Color(0.75f, 0.1f, 0.07f)), default, 1f, 8);
            if (cannon) Light(g, Fx.Fire, 2f, 3f);
            Muzzle = Kit.Group(g, "Boca", new Vector3(0f, 0.02f, 0.14f + len));
            Arm(g, new Vector3(0f, -0.085f, -0.065f), new Vector3(0.16f, -0.32f, -0.5f));
            Arm(g, new Vector3(0f, -0.055f, 0.27f), new Vector3(-0.28f, -0.32f, -0.2f));
        }

        void LancaEscudo()
        {
            LancaVisual(Right, _level);
            Arm(Right, new Vector3(0f, 0f, -0.03f), new Vector3(0.1f, -0.3f, -0.45f));
            if (_level >= 4) Light(Right, Fx.Energy, 2.2f, 4f);
            Escudo(0);
        }

        /// <summary>Lança com a mão na origem e a ponta em +Z.</summary>
        public static void LancaVisual(Transform root, int level)
        {
            bool storm = level >= 4;
            Material shaft = Leather(new Color(0.42f, 0.24f, 0.14f)), tip = storm ? Mats.Glow(Fx.Energy, 2.8f) : Metal(1.2f, 0.1f);
            Kit.Tube(root, Vector3.forward * 0.3f, 0.019f, 1.9f, shaft, new Vector3(90f, 0f, 0f), 1f, 8);
            Kit.Tube(root, Vector3.forward * -0.66f, 0.028f, 0.1f, Gold, new Vector3(-90f, 0f, 0f), 0.3f, 8);
            foreach (float z in new[] { -0.1f, 0.1f, 1.12f }) Kit.Tube(root, Vector3.forward * z, 0.026f, 0.035f, Gold, new Vector3(90f, 0f, 0f), 1f, 8);
            Kit.Tube(root, Vector3.forward * 1.2f, 0.034f, 0.14f, Metal(0.7f), new Vector3(90f, 0f, 0f), 0.6f, 8);
            Kit.Blade(root, Vector3.forward * 1.22f, 0.1f + level * 0.022f, 0.035f, 0.36f + level * 0.05f, tip);
            // Uma ponta de lado a cada nível, até virar tridente do trovão.
            if (level >= 2) foreach (int s in new[] { -1, 1 }) Kit.Blade(root, new Vector3(s * 0.045f, 0f, 1.18f), 0.05f + level * 0.008f, 0.025f, 0.2f + level * 0.045f, tip, new Vector3(0f, s * (storm ? 22f : 42f), 0f));
            if (level >= 3) foreach (int s in new[] { -1, 1 }) Kit.Box(root, new Vector3(s * 0.035f, -0.09f, 1.02f), new Vector3(0.05f, 0.2f, 0.008f), Mats.Var("castelo_tecido", new Color(1f, 0.3f, 0.22f), 1f), new Vector3(12f, 0f, s * 14f));
            if (storm) for (int i = 0; i < 4; i++) Kit.Tube(root, Vector3.forward * (0.3f + i * 0.2f), 0.03f, 0.03f, Mats.Glow(Fx.Energy, 3f), new Vector3(90f, 0f, 0f), 1f, 8);
        }

        void LancaChamas()
        {
            Transform g = Right;
            bool blue = _level >= 3;
            Color fire = blue ? new Color(0.3f, 0.6f, 1f) : Fx.Fire;
            Material body = Metal(0.5f, 0.6f), green = Mats.Var("arma_metal", new Color(0.4f, 0.52f, 0.32f), 2f, 0.7f), red = Mats.Var("arma_metal", new Color(0.85f, 0.2f, 0.13f), 2f, 0.5f), grip = Leather(new Color(0.2f, 0.22f, 0.2f));
            float fat = 1f + (_level - 1) * 0.12f, len = 0.38f + _level * 0.03f;
            Kit.Box(g, Vector3.zero, new Vector3(0.06f, 0.075f, 0.26f), green);
            Kit.Box(g, new Vector3(0f, -0.09f, -0.09f), new Vector3(0.038f, 0.12f, 0.05f), grip, new Vector3(18f, 0f, 0f));
            foreach (int s in _level >= 2 ? new[] { -1, 1 } : new[] { 1 })
            {
                Kit.Tube(g, new Vector3(s * 0.075f, -0.035f, -0.06f), 0.045f * fat, 0.26f, red, new Vector3(90f, 0f, 0f), 1f, 12);
                Kit.Ball(g, new Vector3(s * 0.075f, -0.035f, 0.07f), 0.085f * fat, red);
                Kit.Box(g, new Vector3(s * 0.075f, 0.012f, -0.06f), new Vector3(0.012f, 0.006f, 0.16f), Mats.Glow(fire, 2.5f));
            }
            Kit.Tube(g, new Vector3(0f, 0.01f, 0.13f + len * 0.5f), 0.024f * fat, len, body, new Vector3(90f, 0f, 0f));
            for (int i = 0; i < 4; i++) Kit.Tube(g, new Vector3(0f, 0.01f, 0.2f + i * 0.07f), 0.032f * fat, 0.016f, i % 2 == 0 ? body : Metal(0.85f), new Vector3(90f, 0f, 0f));
            Kit.Tube(g, new Vector3(0f, 0.01f, 0.15f + len), 0.032f * fat, 0.09f, Metal(0.7f), new Vector3(90f, 0f, 0f), 1.5f);
            Kit.Ball(g, new Vector3(0f, -0.04f, 0.19f + len), 0.03f, Mats.Glow(fire, 5f));
            Kit.Tube(g, new Vector3(0f, -0.045f, 0.12f + len), 0.006f, 0.16f, body, new Vector3(90f, 0f, 0f), 1f, 6);
            if (_level >= 4)
            {
                // Focinho de dragão: dentes em volta da boca e dois chifres.
                for (int i = 0; i < 8; i++) Kit.Tube(g, new Vector3(0f, 0.01f, 0.21f + len) + Quaternion.Euler(0f, 0f, i * 45f) * Vector3.up * 0.065f, 0.012f, 0.07f, Mats.Flat(new Color(0.95f, 0.9f, 0.78f)), new Vector3(90f, 0f, 0f), 0.05f, 5);
                foreach (int s in new[] { -1, 1 }) { Kit.Tube(g, new Vector3(s * 0.05f, 0.09f, 0.08f + len), 0.016f, 0.16f, Mats.Flat(new Color(0.9f, 0.8f, 0.6f)), new Vector3(-50f, s * 16f, 0f), 0.05f, 6); Kit.Ball(g, new Vector3(s * 0.045f, 0.055f, 0.13f + len), 0.026f, Mats.Glow(new Color(1f, 0.85f, 0.2f), 5f)); }
            }
            Light(g, fire, 0.9f + _level * 0.3f, 3f);
            Muzzle = Kit.Group(g, "Boca", new Vector3(0f, 0.01f, 0.24f + len));
            Arm(g, new Vector3(0f, -0.09f, -0.085f), new Vector3(0.16f, -0.32f, -0.5f));
            Arm(g, new Vector3(-0.01f, -0.045f, 0.24f), new Vector3(-0.28f, -0.32f, -0.2f));
        }

        void Facas()
        {
            int each = _level >= 4 ? 3 : _level >= 2 ? 2 : 1;
            foreach (Transform hand in new[] { Right, Left })
            {
                for (int i = 0; i < each; i++) FacaVisual(Kit.Group(hand, "Faca", new Vector3(0f, 0.01f, 0.02f), new Vector3(0f, (i - (each - 1) * 0.5f) * 22f, 0f)), _level);
                Arm(hand, Vector3.zero, new Vector3(hand == Right ? 0.16f : -0.16f, -0.3f, -0.45f));
                if (_level >= 4) Light(hand, new Color(1f, 0.3f, 0.45f), 1f, 2.5f);
            }
        }

        /// <summary>Faca de arremesso com a ponta em +Z.</summary>
        public static void FacaVisual(Transform root, int level)
        {
            Material blade = level >= 4 ? Mats.Glow(new Color(1f, 0.3f, 0.45f), 2.4f) : Metal(1.2f, 0.1f);
            Kit.Tube(root, Vector3.back * 0.02f, 0.013f, 0.13f, Leather(new Color(0.4f, 0.16f, 0.12f)), new Vector3(90f, 0f, 0f), 1f, 6);
            Kit.Blade(root, Vector3.forward * 0.045f, 0.05f + level * 0.004f, 0.014f, 0.24f, blade);
        }

        // ---------- Pistoleiro ----------

        void Revolveres()
        {
            Drum = Gun(Right, out Muzzle);
            Arm(Right, new Vector3(0f, -0.07f, -0.045f), new Vector3(0.14f, -0.3f, -0.55f));
            if (L(2) < 1) return;
            Drum2 = Gun(Left, out Muzzle2);
            Arm(Left, new Vector3(0f, -0.07f, -0.045f), new Vector3(-0.14f, -0.3f, -0.55f));
            if (L(2) < 4) return;
            for (int i = 0; i < 4; i++)
            {
                Transform ghost = Kit.Group(Root, "Fantasma" + i);
                Gun(ghost, out _, true);
                Orbit.Add(ghost);
            }
        }

        Transform Gun(Transform g, out Transform muzzle, bool ghost = false)
        {
            int ric = L(0), exp = L(1), duo = L(2);
            Material steel = ghost ? Mats.Glow(new Color(1f, 0.7f, 0.25f), 1.6f) : duo >= 2 ? Gold : Metal(0.85f), dark = ghost ? steel : Metal(0.4f), wood = ghost ? steel : Leather(new Color(0.55f, 0.28f, 0.14f));
            float fat = exp switch { 2 => 1.3f, 3 => 1.6f, 4 => 2.7f, _ => 1f }, len = 0.24f + duo * 0.02f + (ric >= 3 ? 0.07f : 0f) + (exp == 4 ? 0.06f : 0f);
            Kit.Box(g, new Vector3(0f, -0.07f, -0.05f), new Vector3(0.036f, 0.125f, 0.052f), wood, new Vector3(16f, 0f, 0f));
            Kit.Box(g, new Vector3(0f, 0.005f, 0.02f), new Vector3(0.04f, 0.055f, 0.12f), dark);
            Kit.Box(g, new Vector3(0f, 0.045f, -0.045f), new Vector3(0.014f, 0.035f, 0.02f), steel, new Vector3(-25f, 0f, 0f));
            Kit.Ring(g, new Vector3(0f, -0.045f, 0.025f), 0.028f, dark, 0.3f, new Vector3(0f, 0f, 90f));
            Transform drum = Kit.Group(g, "Tambor", new Vector3(0f, 0.012f, 0.03f));
            Kit.Tube(drum, Vector3.zero, 0.035f * Mathf.Sqrt(fat), 0.07f * Mathf.Sqrt(fat), steel, new Vector3(90f, 0f, 0f), 1f, 6);
            for (int i = 0; i < 6; i++) Kit.Tube(drum, Quaternion.Euler(0, 0, i * 60f) * Vector3.up * 0.022f * Mathf.Sqrt(fat), 0.007f, 0.074f * Mathf.Sqrt(fat), exp > 0 ? Mats.Glow(Fx.Fire, 2f) : ric > 0 ? Mats.Glow(Fx.Energy, 2f) : dark, new Vector3(90f, 0f, 0f), 1f, 6);
            float start = 0.08f;
            void Barrel(float x, float y)
            {
                Kit.Tube(g, new Vector3(x, y, start + len * 0.5f), 0.016f * fat, len, steel, new Vector3(90f, 0f, 0f), exp == 4 ? 1.5f : 1f);
                Kit.Tube(g, new Vector3(x, y, start + len), 0.011f * fat * (exp == 4 ? 1.5f : 1f), 0.004f, Mats.Flat(Color.black), new Vector3(90f, 0f, 0f));
            }
            if (duo >= 3) { Barrel(-0.02f, 0.025f); Barrel(0.02f, 0.025f); } else Barrel(0f, 0.025f);
            Kit.Box(g, new Vector3(0f, 0.05f * Mathf.Sqrt(fat), start + len - 0.015f), new Vector3(0.006f, 0.02f, 0.014f), steel);
            // Ricochete: anéis de energia no cano, um por nível; no 4, esferas em volta.
            for (int i = 0; i < ric; i++) Kit.Tube(g, new Vector3(0f, 0.025f, start + 0.04f + i * 0.065f), 0.027f + ric * 0.004f, 0.014f, Mats.Glow(Fx.Energy, 3f), new Vector3(90f, 0f, 0f));
            if (ric == 4 && !ghost)
            {
                Kit.Ball(g, new Vector3(0f, 0.025f, start + len + 0.05f), 0.075f, Mats.Glow(Fx.Energy, 4f));
                for (int i = 0; i < 3; i++) { Transform orb = Kit.Ball(g, Vector3.zero, 0.035f, Mats.Glow(Color.white, 3f)); Orbit.Add(orb); }
                Light(g, Fx.Energy, 1.5f, 3f);
            }
            // Explosivo: faixas quentes e, no 4, um canhão com boca em brasa.
            if (exp >= 1) for (int i = 0; i < exp; i++) Kit.Tube(g, new Vector3(0f, 0.025f, start + 0.03f + i * 0.05f), 0.0175f * fat * (1f + i * 0.08f), 0.018f, Mats.Glow(Fx.Fire, 2.4f), new Vector3(90f, 0f, 0f));
            if (exp == 4) { Kit.Tube(g, new Vector3(0f, 0.025f, start + len - 0.01f), 0.052f, 0.03f, Mats.Glow(Fx.Fire, 5f), new Vector3(90f, 0f, 0f)); Light(g, Fx.Fire, 2f, 3f); }
            muzzle = Kit.Group(g, "Boca", new Vector3(0f, 0.025f, start + len + 0.03f));
            return drum;
        }

        // ---------- Cavaleiro ----------

        void EspadaEscudo()
        {
            int blood = L(0), energy = L(1), wall = L(2);
            Material steel = Metal(1.15f, 0.12f), leather = Leather(new Color(0.35f, 0.16f, 0.1f));
            float grow = Mathf.Max(blood, energy), width = blood == 4 ? 0.3f : 0.085f + grow * 0.012f, length = 0.85f + grow * 0.07f + (grow >= 4 ? 0.4f : 0f);
            BladeLength = length;
            Kit.Tube(Right, new Vector3(0f, 0f, -0.02f), 0.02f, 0.2f, leather, new Vector3(90f, 0f, 0f));
            Kit.Ball(Right, new Vector3(0f, 0f, -0.14f), 0.055f, Gold);
            Kit.Box(Right, new Vector3(0f, 0f, 0.09f), new Vector3(0.3f + grow * 0.02f, 0.05f, 0.045f), Gold);
            Material blade = blood == 4 ? Mats.Glow(new Color(0.7f, 0.04f, 0.06f), 1.1f) : energy >= 3 ? Mats.Glow(Fx.Energy, 2.6f) : steel;
            Kit.Blade(Right, new Vector3(0f, 0f, 0.1f), width, 0.03f, length, blade);
            Kit.Box(Right, new Vector3(0f, 0f, 0.1f + length * 0.33f), new Vector3(0.014f, 0.034f, length * 0.62f), blood > 0 ? Mats.Glow(Fx.Blood, 2.5f) : energy > 0 ? Mats.Glow(Fx.Energy, 3.5f) : Metal(0.6f));
            for (int i = 0; i < blood * 2; i++)
            {
                float z = 0.25f + i * (length * 0.62f / Mathf.Max(1, blood * 2));
                foreach (int s in new[] { -1, 1 }) Kit.Blade(Right, new Vector3(s * width * 0.38f, 0f, z), 0.05f, 0.02f, 0.05f + blood * 0.024f, blade, new Vector3(0f, s * 62f, 0f));
            }
            if (blood == 4) { Kit.Box(Right, new Vector3(0.09f, 0f, 0.62f), new Vector3(0.2f, 0.05f, 0.62f), Mats.Glow(new Color(0.55f, 0.02f, 0.04f), 0.8f)); Light(Right, Color.red, 1.6f, 3f); }
            if (energy >= 1) Kit.Blade(Right, new Vector3(0f, 0f, 0.12f), width * (1.3f + energy * 0.15f), 0.008f, length * 1.05f, Mats.Add(new Color(0.2f, 0.75f, 1f, 0.25f + energy * 0.12f)));
            if (energy == 4) { for (int i = 0; i < 3; i++) Orbit.Add(Kit.Blade(Right, Vector3.zero, 0.07f, 0.02f, 0.42f, Mats.Glow(Fx.Energy, 3f))); Light(Right, Fx.Energy, 2.4f, 4f); }
            Arm(Right, new Vector3(0f, -0.005f, -0.03f), new Vector3(0.12f, -0.3f, -0.42f));

            Escudo(wall);
        }

        /// <summary>Escudo, virado para +Z.</summary>
        void Escudo(int wall)
        {
            Material steel = Metal(1.15f, 0.12f);
            float size = wall switch { 1 => 1.12f, 2 => 1.28f, 3 => 1.5f, 4 => 2.05f, _ => 1f };
            Material face = wall >= 4 ? Mats.Var("castelo_madeira", new Color(0.9f, 0.7f, 0.5f), 1.5f) : Mats.Var("arma_metal", new Color(0.35f, 0.5f, 0.95f), 2f, 0.4f);
            Transform shield = Kit.Group(Left, "Escudo");
            shield.localScale = Vector3.one * size;
            Kit.Box(shield, new Vector3(0f, 0.04f, 0f), new Vector3(0.44f, 0.42f, 0.035f), face);
            Kit.Box(shield, new Vector3(0f, -0.2f, 0f), new Vector3(0.31f, 0.31f, 0.034f), face, new Vector3(0f, 0f, 45f));
            Kit.Box(shield, new Vector3(0f, 0.24f, 0.004f), new Vector3(0.48f, 0.05f, 0.05f), wall >= 2 ? Gold : steel);
            foreach (int s in new[] { -1, 1 }) Kit.Box(shield, new Vector3(s * 0.22f, 0.04f, 0.004f), new Vector3(0.045f, 0.42f, 0.05f), wall >= 2 ? Gold : steel);
            Kit.Box(shield, new Vector3(0f, 0f, 0.022f), new Vector3(0.07f, 0.46f, 0.02f), wall > 0 ? Mats.Glow(Fx.Gold, 1f + wall) : steel);
            Kit.Box(shield, new Vector3(0f, 0.06f, 0.024f), new Vector3(0.32f, 0.07f, 0.02f), wall > 0 ? Mats.Glow(Fx.Gold, 1f + wall) : steel);
            Kit.Ball(shield, new Vector3(0f, 0.06f, 0.035f), new Vector3(0.12f, 0.12f, 0.07f), Gold);
            if (wall >= 4)
            {
                for (int i = -2; i <= 2; i++) Kit.Tube(shield, new Vector3(i * 0.095f, 0.33f, 0.01f), 0.02f, 0.16f, Metal(0.7f), default, 0.05f, 6);
                foreach (int s in new[] { -1, 1 }) Kit.Tube(shield, new Vector3(s * 0.27f, 0.02f, 0f), 0.05f, 0.62f, Mats.Var("castelo_parede", Color.white, 1.5f), default, 1f, 8);
                Light(Left, Fx.Gold, 2f, 4f);
            }
            if (wall >= 3)
            {
                Dome = Kit.Group(Left, "Campo", new Vector3(0f, 0f, 0.12f));
                Kit.Ball(Dome, Vector3.zero, new Vector3(1.9f, 1.7f, 0.35f) * (wall == 4 ? 1.5f : 1f), Mats.Add(new Color(1f, 0.75f, 0.25f, 0.16f)));
                Kit.Ring(Dome, Vector3.zero, wall == 4 ? 1.45f : 0.97f, Mats.Add(new Color(1f, 0.8f, 0.3f, 0.8f)), 0.05f, new Vector3(90f, 0f, 0f));
                Dome.gameObject.SetActive(false);
            }
            Arm(Left, new Vector3(0f, 0f, -0.07f), new Vector3(-0.12f, -0.28f, -0.45f));
        }

        // ---------- Soldado ----------

        void Fuzil()
        {
            int mg = L(0), rail = L(1), eng = L(2);
            Material body = Metal(0.5f, 0.6f), grip = Leather(new Color(0.2f, 0.22f, 0.2f)), green = Mats.Var("arma_metal", new Color(0.4f, 0.52f, 0.32f), 2f, 0.7f), steel = Metal(0.85f);
            Transform g = Right;
            float bulk = mg >= 3 ? 1.5f : 1f + mg * 0.12f;
            Kit.Box(g, Vector3.zero, new Vector3(0.055f * bulk, 0.09f * bulk, 0.3f), green);
            Kit.Box(g, new Vector3(0f, 0.052f * bulk, 0f), new Vector3(0.03f, 0.015f, 0.34f), body);
            Kit.Box(g, new Vector3(0f, -0.01f, -0.25f), new Vector3(0.04f, 0.085f, 0.22f), grip);
            Kit.Box(g, new Vector3(0f, -0.095f, -0.09f), new Vector3(0.038f, 0.12f, 0.05f), grip, new Vector3(18f, 0f, 0f));
            Barrels = Kit.Group(g, "Canos", new Vector3(0f, 0.012f, 0.15f));
            float tip;
            if (rail >= 1)
            {
                float len = 0.4f + rail * 0.08f;
                foreach (int s in new[] { -1, 1 }) Kit.Box(Barrels, new Vector3(0f, s * (0.018f + rail * 0.004f), len * 0.5f), new Vector3(0.03f + rail * 0.004f, 0.018f, len), rail == 4 ? Metal(1.1f, 0.1f) : steel);
                for (int i = 0; i < rail * 2; i++) Kit.Box(Barrels, new Vector3(0f, 0f, 0.06f + i * len * 0.85f / (rail * 2)), new Vector3(0.05f + rail * 0.012f, 0.06f + rail * 0.013f, 0.02f), rail >= 3 ? Mats.Glow(new Color(0.35f, 0.5f, 1f), 2.4f) : body);
                Kit.Box(Barrels, new Vector3(0f, 0f, len * 0.5f), new Vector3(0.012f, 0.014f, len * 1.02f), Mats.Glow(rail == 4 ? new Color(0.6f, 0.8f, 1f) : Fx.Gold, 1f + rail));
                if (rail == 4) { Kit.Box(g, new Vector3(0f, 0.13f, 0.02f), new Vector3(0.09f, 0.07f, 0.2f), Mats.Glow(new Color(0.35f, 0.5f, 1f), 1.6f)); Light(g, new Color(0.4f, 0.6f, 1f), 2.2f, 4f); }
                tip = len;
            }
            else if (mg >= 2)
            {
                int count = mg == 2 ? 3 : mg == 3 ? 6 : 10;
                float ring = mg == 2 ? 0.024f : mg == 3 ? 0.042f : 0.075f, len = 0.36f + mg * 0.03f;
                for (int i = 0; i < count; i++) Kit.Tube(Barrels, Quaternion.Euler(0, 0, i * 360f / count) * Vector3.up * ring + Vector3.forward * len * 0.5f, mg == 4 ? 0.017f : 0.013f, len, steel, new Vector3(90f, 0f, 0f), 1f, 8);
                for (int i = 0; i < 3; i++) Kit.Tube(Barrels, Vector3.forward * (0.06f + i * len * 0.38f), ring + 0.022f, 0.02f, mg >= 3 ? Mats.Glow(new Color(1f, 0.35f + i * 0.1f, 0.08f), 1f + mg * 0.5f) : body, new Vector3(90f, 0f, 0f));
                tip = len;
                if (mg == 4)
                {
                    Kit.Box(g, new Vector3(0.12f, -0.05f, -0.02f), new Vector3(0.14f, 0.2f, 0.24f), green);
                    for (int i = 0; i < 9; i++) Kit.Tube(g, new Vector3(0.06f - i * 0.004f, 0.07f + Mathf.Sin(i * 0.4f) * 0.05f, -0.1f + i * 0.028f), 0.012f, 0.07f, Gold, new Vector3(0f, 0f, 80f), 0.6f, 6);
                    Light(g, Fx.Fire, 1.5f, 3f);
                }
            }
            else
            {
                Kit.Box(Barrels, new Vector3(0f, 0f, 0.1f), new Vector3(0.045f, 0.055f, 0.2f), body);
                Kit.Tube(Barrels, new Vector3(0f, 0.004f, 0.27f), 0.012f, 0.2f, steel, new Vector3(90f, 0f, 0f), 1f, 8);
                Kit.Tube(Barrels, new Vector3(0f, 0.004f, 0.36f), 0.018f, 0.05f, body, new Vector3(90f, 0f, 0f), 1f, 8);
                tip = 0.39f;
            }
            if (mg < 4) Kit.Box(g, new Vector3(0f, -0.12f - mg * 0.02f, 0.06f), new Vector3(0.032f + mg * 0.02f, 0.17f + mg * 0.03f, 0.065f + mg * 0.015f), body, new Vector3(-12f, 0f, 0f));
            // Mira simples, com o ponto na altura certa.
            Kit.Box(g, new Vector3(0f, 0.075f * bulk, -0.02f), new Vector3(0.034f, 0.03f, 0.05f), body);
            Kit.Box(g, new Vector3(0f, 0.105f * bulk, -0.02f), new Vector3(0.004f, 0.004f, 0.004f), Mats.Glow(Color.red, 4f));
            foreach (int s in new[] { -1, 1 }) Kit.Box(g, new Vector3(s * 0.02f, 0.105f * bulk, -0.02f), new Vector3(0.004f, 0.036f, 0.02f), body);
            // Engenheiro: antena, tela, bobinas e lança-mísseis.
            if (eng >= 1) { Kit.Box(g, new Vector3(-0.05f, 0.02f, -0.05f), new Vector3(0.05f, 0.07f, 0.12f), Mats.Var("robo_chapa", new Color(1f, 0.75f, 0.2f), 2f)); Kit.Tube(g, new Vector3(-0.055f, 0.13f, -0.09f), 0.004f, 0.18f, steel); Kit.Ball(g, new Vector3(-0.055f, 0.225f, -0.09f), 0.02f, Mats.Glow(Color.green, 4f)); }
            if (eng >= 2) Kit.Box(g, new Vector3(-0.055f, 0.075f, -0.02f), new Vector3(0.012f, 0.06f, 0.09f), Mats.Glow(new Color(0.2f, 1f, 0.5f), 1.8f), new Vector3(0f, 0f, 20f));
            if (eng >= 3) for (int i = 0; i < 4; i++) Kit.Tube(g, new Vector3(0.055f, 0.03f, -0.1f + i * 0.06f), 0.03f, 0.02f, Mats.Glow(new Color(1f, 0.75f, 0.2f), 2f), new Vector3(90f, 0f, 0f));
            if (eng >= 4)
            {
                foreach (int s in new[] { -1, 1 })
                    for (int i = 0; i < 3; i++) { Kit.Tube(g, new Vector3(s * 0.1f, 0.09f + i * 0.045f, 0.1f), 0.022f, 0.26f, green, new Vector3(90f, 0f, 0f)); Kit.Tube(g, new Vector3(s * 0.1f, 0.09f + i * 0.045f, 0.25f), 0.018f, 0.06f, Mats.Glow(Color.red, 1.6f), new Vector3(90f, 0f, 0f), 0.2f); }
                Light(g, new Color(0.3f, 1f, 0.5f), 1.4f, 3f);
            }
            Muzzle = Kit.Group(g, "Boca", new Vector3(0f, 0.014f, 0.16f + tip));
            Arm(Right, new Vector3(0f, -0.095f, -0.085f), new Vector3(0.16f, -0.32f, -0.5f));
            Arm(Right, new Vector3(-0.01f, -0.045f, 0.24f), new Vector3(-0.28f, -0.32f, -0.2f));
        }

        // ---------- Caçadora ----------

        void Arco()
        {
            int fan = L(0), venom = L(1), giant = L(2);
            Material wood = Leather(new Color(0.75f, 0.45f, 0.22f)), bone = Mats.Flat(new Color(0.9f, 0.85f, 0.72f)), cord = Mats.Flat(new Color(0.95f, 0.92f, 0.85f));
            float scale = 1f + giant * 0.16f;
            Color glow = venom > 0 ? Fx.Venom : fan > 0 ? new Color(1f, 0.4f, 0.75f) : Fx.Gold;
            void Limbs(Transform root, float size)
            {
                foreach (int s in new[] { -1, 1 })
                {
                    Vector3 last = new Vector3(0f, s * 0.07f, 0f);
                    for (int i = 1; i <= 4; i++)
                    {
                        float t = i / 4f;
                        Vector3 next = new Vector3(0f, s * (0.07f + 0.55f * t), 0.06f * Mathf.Sin(t * 2.6f) - 0.12f * t * t) * size;
                        Vector3 along = next - last;
                        Transform limb = Kit.Box(root, (last + next) * 0.5f, new Vector3(0.036f * (1.25f - t * 0.6f) * size, 0.03f * size, along.magnitude * 1.08f), wood);
                        limb.localRotation = Quaternion.LookRotation(along);
                        if (i == 2) Kit.Box(root, next, new Vector3(0.05f, 0.03f, 0.05f) * size, bone);
                        last = next;
                    }
                    Kit.Tube(root, last + Vector3.up * s * 0.03f, 0.016f * size, 0.08f * size, bone, new Vector3(s > 0 ? 0f : 180f, 0f, 0f), 0.1f, 6);
                }
            }
            Kit.Box(Left, Vector3.zero, new Vector3(0.042f, 0.17f, 0.045f) * scale, Leather(new Color(0.4f, 0.2f, 0.12f)));
            Limbs(Left, scale);
            BowTip = new Vector3(0f, 0.62f, -0.06f) * scale;
            for (int i = 1; i < fan; i++) foreach (int s in new[] { -1, 1 }) { Transform extra = Kit.Group(Left, "Extra", Vector3.zero, new Vector3(0f, 0f, s * i * 21f)); Limbs(extra, 0.95f - i * 0.08f); }
            if (fan >= 1) for (int i = 0; i <= fan; i++) Kit.Ball(Left, Quaternion.Euler(0f, 0f, (i - fan * 0.5f) * 26f) * Vector3.up * 0.13f + Vector3.forward * 0.03f, 0.03f, Mats.Glow(glow, 3f));
            for (int i = 0; i < venom; i++) foreach (int s in new[] { -1, 1 }) { Kit.Tube(Left, new Vector3(0.04f, s * (0.14f + i * 0.1f), 0.03f), 0.018f, 0.07f, Mats.Glow(Fx.Venom, 1.4f + venom * 0.5f)); Kit.Tube(Left, new Vector3(0.04f, s * (0.14f + i * 0.1f) + 0.042f, 0.03f), 0.012f, 0.02f, bone); }
            for (int i = 0; i < giant * 2; i++) foreach (int s in new[] { -1, 1 }) Kit.Tube(Left, new Vector3(0f, s * (0.16f + i * 0.07f) * scale, 0.06f), 0.012f * scale, 0.1f * scale, bone, new Vector3(80f, 0f, 0f), 0.05f, 6);
            if (_level == 4) Light(Left, glow, 1.8f, 3.5f);

            StringUp = Kit.Box(Left, Vector3.zero, new Vector3(0.006f, 0.006f, 1f), cord);
            StringDown = Kit.Box(Left, Vector3.zero, new Vector3(0.006f, 0.006f, 1f), cord);
            Arrow = Kit.Group(Left, "Flecha");
            FlechaVisual(Arrow, _path, _level, !_fp);
            HandPull = Kit.Group(Left, "MaoDireita");
            Arm(HandPull, Vector3.zero, new Vector3(0.3f, -0.22f, -0.42f));
            Arm(Left, new Vector3(0f, 0f, -0.02f), new Vector3(-0.2f, -0.28f, -0.45f));
            PullBow(0f);
        }

        /// <summary>Flecha com a ponta em +Z e a rabeira na origem.</summary>
        public static void FlechaVisual(Transform root, int path, int level, bool flying = true)
        {
            int giant = path == 2 ? level : 0;
            Color tip = path == 1 ? Fx.Venom : path == 0 ? new Color(1f, 0.4f, 0.75f) : new Color(0.95f, 0.9f, 0.8f);
            Material shaft = Leather(new Color(0.8f, 0.55f, 0.3f)), point = path >= 0 ? Mats.Glow(tip, path == 2 ? 0.8f : 2.5f) : Metal(0.9f), feather = Mats.Flat(new Color(0.9f, 0.25f, 0.3f));
            if (giant == 4)
            {
                // Sim, é uma árvore.
                Material leaf = Mats.Flat(new Color(0.25f, 0.62f, 0.2f)), bark = Mats.Var("castelo_madeira", new Color(0.7f, 0.48f, 0.3f), 1f);
                Kit.Tube(root, Vector3.forward * 0.55f, 0.06f, 1.3f, bark, new Vector3(90f, 0f, 0f), 0.75f, 9);
                Kit.Tube(root, Vector3.forward * 1.3f, 0.055f, 0.3f, point, new Vector3(90f, 0f, 0f), 0.02f, 6);
                // No arco ela vai podada para não tapar a mira; a copa abre no voo.
                for (int i = 0; i < 5; i++) Kit.Ball(root, new Vector3(Mathf.Sin(i * 2.4f), Mathf.Cos(i * 2.4f), 0f) * (flying ? 0.1f : 0.05f) + Vector3.forward * (flying ? 0.02f + i * 0.07f : 0.6f + i * 0.09f), flying ? 0.24f - i * 0.025f : 0.07f, leaf);
                return;
            }
            float fat = 1f + giant * 0.9f, len = 0.72f + giant * 0.14f;
            Kit.Tube(root, Vector3.forward * len * 0.5f, 0.007f * fat, len, shaft, new Vector3(90f, 0f, 0f), 1f, 6);
            Kit.Tube(root, Vector3.forward * (len + 0.04f), 0.02f * fat, 0.09f + giant * 0.05f, point, new Vector3(90f, 0f, 0f), 0.02f, 6);
            for (int i = 0; i < 3; i++) Kit.Box(root, Quaternion.Euler(0, 0, i * 120f) * Vector3.up * 0.02f * fat + Vector3.forward * 0.06f, new Vector3(0.004f * fat, 0.035f * fat, 0.1f), feather, new Vector3(0f, 0f, i * 120f));
        }

        /// <param name="draw">0 solto, 1 puxado até o fim.</param>
        public void PullBow(float draw)
        {
            if (StringUp == null) return;
            Draw = draw;
            var nock = new Vector3(0f, 0f, -0.1f - draw * 0.42f);
            void Cord(Transform s, Vector3 from)
            {
                Vector3 along = nock - from;
                s.localPosition = from + along * 0.5f;
                s.localRotation = Quaternion.LookRotation(along);
                s.localScale = new Vector3(1f, 1f, along.magnitude);
            }
            Cord(StringUp, BowTip);
            Cord(StringDown, new Vector3(BowTip.x, -BowTip.y, BowTip.z));
            Arrow.localPosition = nock;
            HandPull.localPosition = nock + new Vector3(0.02f, 0f, -0.02f);
        }

        /// <summary>Peças que se mexem sozinhas.</summary>
        public void Idle()
        {
            Spin += SpinSpeed * Time.deltaTime;
            if (Barrels != null && _path == 0 && _level >= 2) Barrels.localRotation = Quaternion.Euler(0f, 0f, Spin);
            SpinSpeed = Mathf.MoveTowards(SpinSpeed, 0f, 1400f * Time.deltaTime);
            float t = Time.time;
            for (int i = 0; i < Orbit.Count; i++)
            {
                float a = t * 2.6f + i * Mathf.PI * 2f / Orbit.Count;
                if (_class == Classe.Pistoleiro && _path == 2)
                {
                    // Fantasmas flutuando dos dois lados.
                    float side = i % 2 == 0 ? 1f : -1f;
                    Orbit[i].localPosition = new Vector3(side * (0.42f + (i / 2) * 0.16f), 0.02f + (i / 2) * 0.2f + Mathf.Sin(t * 2f + i) * 0.02f, 0.62f + (_fp ? 0f : 0.2f));
                }
                else if (_class == Classe.Pistoleiro) Orbit[i].localPosition = new Vector3(Mathf.Cos(a) * 0.09f, 0.025f + Mathf.Sin(a) * 0.09f, 0.3f);
                else Orbit[i].SetLocalPositionAndRotation(new Vector3(Mathf.Cos(a) * 0.2f, Mathf.Sin(a) * 0.2f, 0.45f), Quaternion.identity);
            }
            if (Dome != null && Dome.gameObject.activeSelf) Dome.localRotation = Quaternion.Euler(0f, 0f, t * 25f);
        }

        /// <summary>Coloca a arma nas mãos do boneco visto pelos outros. A direção vem da mira, então serve para qualquer esqueleto.</summary>
        public void Follow(Boneco body, Quaternion facing, float pitch, bool blocking)
        {
            Quaternion aim = facing * Quaternion.Euler(-pitch, 0f, 0f);
            Vector3 right = body.MaoDireita, left = body.MaoEsquerda;
            Root.SetPositionAndRotation(right, aim);
            switch (_class)
            {
                case Classe.Cavaleiro:
                {
                    Vector3 fore = body.DirecaoDaMao;
                    if (_path == Dados.CaminhoDaArma) Right.SetPositionAndRotation(right, aim);
                    else Right.SetPositionAndRotation(right, Quaternion.LookRotation((fore * 0.7f + facing * Vector3.up * 0.55f).normalized, facing * Vector3.right));
                    Left.SetPositionAndRotation(left + facing * new Vector3(0f, 0f, 0.1f), facing * Quaternion.Euler(0f, blocking ? 0f : -35f, 0f));
                    if (Dome != null) Dome.gameObject.SetActive(blocking);
                    break;
                }
                case Classe.Cacadora:
                    Left.SetPositionAndRotation(left, aim);
                    if (_path == Dados.CaminhoDaArma) Right.SetPositionAndRotation(right, aim);
                    break;
                default:
                    Right.SetPositionAndRotation(right + aim * new Vector3(0f, 0.08f, 0.06f), aim);
                    if (Left.childCount > 0) Left.SetPositionAndRotation(left + aim * new Vector3(0f, 0.08f, 0.06f), aim);
                    break;
            }
        }
    }
}
