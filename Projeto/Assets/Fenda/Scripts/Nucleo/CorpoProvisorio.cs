using System.Collections.Generic;
using UnityEngine;

namespace Fenda
{
    /// <summary>Boneco provisório: formas simples presas nos ossos, até chegar o modelo do Meshy.</summary>
    public sealed class CorpoProvisorio : MonoBehaviour
    {
        public string Quem = "visitante";

        void Awake()
        {
            var b = new Dictionary<string, Transform>();
            foreach (Transform t in GetComponentsInChildren<Transform>()) b[t.name] = t;
            Color skin = new Color(0.86f, 0.62f, 0.46f);
            Material flesh = Mats.Flat(skin), bone = Mats.Flat(new Color(0.9f, 0.86f, 0.74f), 0f, 0.35f), iron = Mats.Var("castelo_ferro", new Color(1f, 1f, 1.08f), 1.5f, 0.35f), leather = Mats.Var("arma_couro", Color.white, 1.5f);
            Material Cloth(Color c) => Mats.Var("castelo_tecido", c, 1.5f);
            Material black = Mats.Flat(new Color(0.03f, 0.03f, 0.04f), 0f, 0.6f);

            void Body(Material torso, Material arm, Material hand, Material leg, Material boot, Material head, float bulk)
            {
                Kit.Box(b["Hips"], new Vector3(0f, 0.02f, 0f), new Vector3(0.32f * bulk, 0.2f, 0.21f * bulk), leg);
                Kit.Box(b["Spine"], new Vector3(0f, 0.07f, 0f), new Vector3(0.3f * bulk, 0.2f, 0.2f * bulk), torso);
                Kit.Box(b["Chest"], new Vector3(0f, 0.1f, 0f), new Vector3(0.4f * bulk, 0.3f, 0.25f * bulk), torso);
                Kit.Tube(b["Neck"], new Vector3(0f, 0.03f, 0f), 0.05f * bulk, 0.1f, head);
                Kit.Ball(b["Head"], new Vector3(0f, 0.11f, 0.01f), new Vector3(0.22f, 0.27f, 0.24f), head);
                foreach (int s in new[] { -1, 1 })
                {
                    string side = s < 0 ? "Left" : "Right";
                    Kit.Tube(b[side + "UpperArm"], new Vector3(s * 0.135f, 0f, 0f), 0.062f * bulk, 0.28f, arm, new Vector3(0f, 0f, 90f));
                    Kit.Tube(b[side + "LowerArm"], new Vector3(s * 0.125f, 0f, 0f), 0.05f * bulk, 0.26f, arm, new Vector3(0f, 0f, s * -90f), 0.85f);
                    Kit.Box(b[side + "Hand"], new Vector3(s * 0.05f, 0f, 0f), new Vector3(0.12f, 0.06f, 0.1f) * Mathf.Lerp(1f, bulk, 0.6f), hand);
                    Kit.Ball(b[side + "UpperArm"], Vector3.zero, 0.17f * bulk, torso);
                    Kit.Tube(b[side + "UpperLeg"], new Vector3(0f, -0.21f, 0f), 0.08f * bulk, 0.42f, leg, new Vector3(180f, 0f, 0f), 0.8f);
                    Kit.Tube(b[side + "LowerLeg"], new Vector3(0f, -0.19f, 0f), 0.062f * bulk, 0.38f, boot, new Vector3(180f, 0f, 0f), 0.85f);
                    Kit.Box(b[side + "Foot"], new Vector3(0f, -0.045f, 0.06f), new Vector3(0.1f * bulk, 0.09f, 0.26f), boot);
                }
            }

            void Eyes(Material m, float size = 0.035f) { foreach (int s in new[] { -1, 1 }) Kit.Ball(b["Head"], new Vector3(s * 0.045f, 0.12f, 0.115f), size, m); }

            switch (Quem)
            {
                case "pistoleiro":
                    Body(Cloth(new Color(0.75f, 0.4f, 0.2f)), Cloth(new Color(0.85f, 0.75f, 0.6f)), flesh, Mats.Flat(new Color(0.2f, 0.25f, 0.36f)), leather, flesh, 1f);
                    Kit.Tube(b["Head"], new Vector3(0f, 0.2f, 0f), 0.24f, 0.025f, leather, default, 1f, 16); Kit.Tube(b["Head"], new Vector3(0f, 0.28f, 0f), 0.13f, 0.16f, leather, default, 0.85f);
                    Kit.Box(b["Head"], new Vector3(0f, 0.04f, 0.1f), new Vector3(0.2f, 0.1f, 0.08f), Cloth(new Color(0.9f, 0.2f, 0.12f))); Kit.Ball(b["Chest"], new Vector3(-0.11f, 0.17f, 0.13f), 0.055f, Mats.Glow(new Color(1f, 0.75f, 0.25f), 0.8f));
                    Kit.Box(b["Hips"], new Vector3(0f, 0.08f, 0f), new Vector3(0.36f, 0.06f, 0.25f), leather); Eyes(black);
                    break;
                case "cavaleiro":
                    Body(iron, iron, iron, iron, iron, iron, 1.18f);
                    Kit.Box(b["Head"], new Vector3(0f, 0.13f, 0.02f), new Vector3(0.27f, 0.32f, 0.29f), iron); Kit.Box(b["Head"], new Vector3(0f, 0.14f, 0.17f), new Vector3(0.2f, 0.03f, 0.02f), black);
                    Kit.Box(b["Head"], new Vector3(0f, 0.36f, -0.03f), new Vector3(0.05f, 0.18f, 0.32f), Cloth(new Color(0.25f, 0.45f, 1f))); Kit.Box(b["Spine"], new Vector3(0f, -0.02f, 0.13f), new Vector3(0.26f, 0.5f, 0.03f), Cloth(new Color(0.25f, 0.45f, 1f)));
                    break;
                case "soldado":
                {
                    Material green = Cloth(new Color(0.42f, 0.55f, 0.32f)), vest = Mats.Flat(new Color(0.16f, 0.2f, 0.13f));
                    Body(green, green, black, green, leather, flesh, 1.05f);
                    Kit.Ball(b["Head"], new Vector3(0f, 0.18f, 0f), new Vector3(0.3f, 0.24f, 0.32f), vest); Kit.Box(b["Chest"], new Vector3(0f, 0.06f, 0.02f), new Vector3(0.38f, 0.36f, 0.32f), vest);
                    for (int i = -1; i <= 1; i++) Kit.Box(b["Spine"], new Vector3(i * 0.11f, 0.05f, 0.14f), new Vector3(0.09f, 0.13f, 0.06f), leather);
                    Kit.Box(b["Head"], new Vector3(0f, 0.12f, 0.12f), new Vector3(0.2f, 0.07f, 0.04f), Mats.Flat(new Color(0.1f, 0.3f, 0.2f), 0.3f, 0.9f)); Kit.Box(b["Chest"], new Vector3(0f, 0.08f, -0.2f), new Vector3(0.3f, 0.36f, 0.14f), green);
                    break;
                }
                case "cacadora":
                {
                    Material red = Cloth(new Color(0.75f, 0.2f, 0.26f));
                    Body(leather, flesh, leather, Mats.Flat(new Color(0.24f, 0.17f, 0.13f)), leather, flesh, 0.92f);
                    Kit.Ball(b["Head"], new Vector3(0f, 0.15f, -0.03f), new Vector3(0.29f, 0.32f, 0.29f), red); Kit.Box(b["Chest"], new Vector3(0f, -0.1f, -0.14f), new Vector3(0.38f, 0.75f, 0.03f), red, new Vector3(6f, 0f, 0f));
                    Kit.Tube(b["Chest"], new Vector3(0.1f, 0.1f, -0.2f), 0.06f, 0.5f, leather, new Vector3(0f, 0f, -24f)); for (int i = 0; i < 4; i++) Kit.Box(b["Chest"], new Vector3(0.2f + i * 0.02f, 0.4f, -0.2f - (i % 2) * 0.03f), new Vector3(0.02f, 0.12f, 0.05f), Mats.Flat(Color.white), new Vector3(0f, 0f, -24f));
                    Kit.Ball(b["Head"], new Vector3(0f, 0.1f, 0.07f), new Vector3(0.18f, 0.2f, 0.14f), flesh); Eyes(black, 0.03f);
                    break;
                }
                case "esqueleto": case "besteiro":
                {
                    bool archer = Quem == "besteiro";
                    foreach (string part in new[] { "Hips", "Spine", "Chest" }) Kit.Box(b[part], new Vector3(0f, 0.05f, 0f), new Vector3(part == "Hips" ? 0.24f : 0.07f, 0.16f, 0.08f), bone);
                    for (int i = 0; i < 4; i++) Kit.Box(b["Chest"], new Vector3(0f, -0.02f + i * 0.07f, 0.03f), new Vector3(0.32f - i * 0.02f, 0.03f, 0.2f), bone);
                    Kit.Tube(b["Neck"], new Vector3(0f, 0.03f, 0f), 0.03f, 0.1f, bone);
                    Kit.Ball(b["Head"], new Vector3(0f, 0.13f, 0f), new Vector3(0.22f, 0.24f, 0.24f), bone); Kit.Box(b["Head"], new Vector3(0f, 0.015f, 0.05f), new Vector3(0.13f, 0.06f, 0.12f), bone);
                    Eyes(Mats.Glow(archer ? new Color(1f, 0.25f, 0.1f) : new Color(1f, 0.6f, 0.15f), 4f), 0.055f);
                    foreach (int s in new[] { -1, 1 })
                    {
                        string side = s < 0 ? "Left" : "Right";
                        Kit.Ball(b[side + "UpperArm"], Vector3.zero, 0.1f, archer ? leather : iron);
                        Kit.Tube(b[side + "UpperArm"], new Vector3(s * 0.135f, 0f, 0f), 0.028f, 0.27f, bone, new Vector3(0f, 0f, 90f)); Kit.Tube(b[side + "LowerArm"], new Vector3(s * 0.125f, 0f, 0f), 0.024f, 0.25f, bone, new Vector3(0f, 0f, 90f));
                        Kit.Box(b[side + "Hand"], new Vector3(s * 0.05f, 0f, 0f), new Vector3(0.11f, 0.03f, 0.08f), bone);
                        Kit.Tube(b[side + "UpperLeg"], new Vector3(0f, -0.21f, 0f), 0.035f, 0.42f, bone); Kit.Tube(b[side + "LowerLeg"], new Vector3(0f, -0.19f, 0f), 0.03f, 0.38f, bone);
                        Kit.Box(b[side + "Foot"], new Vector3(0f, -0.05f, 0.06f), new Vector3(0.08f, 0.05f, 0.24f), bone);
                    }
                    if (archer) { Kit.Ball(b["Head"], new Vector3(0f, 0.17f, -0.03f), new Vector3(0.28f, 0.26f, 0.29f), Cloth(new Color(0.5f, 0.16f, 0.13f))); Kit.Box(b["Chest"], new Vector3(0f, 0f, -0.1f), new Vector3(0.34f, 0.6f, 0.03f), Cloth(new Color(0.5f, 0.16f, 0.13f))); }
                    else Kit.Tube(b["Head"], new Vector3(0f, 0.24f, 0f), 0.13f, 0.08f, iron, default, 0.7f);
                    break;
                }
                case "brutamontes":
                    Body(iron, iron, iron, iron, iron, iron, 1.5f);
                    Kit.Box(b["Head"], new Vector3(0f, 0.1f, 0.03f), new Vector3(0.29f, 0.28f, 0.3f), iron); Kit.Box(b["Head"], new Vector3(0f, 0.11f, 0.185f), new Vector3(0.2f, 0.035f, 0.02f), Mats.Glow(new Color(1f, 0.35f, 0.08f), 4f));
                    foreach (int s in new[] { -1, 1 }) { Kit.Ball(b[s < 0 ? "LeftUpperArm" : "RightUpperArm"], new Vector3(s * 0.03f, 0.04f, 0f), new Vector3(0.36f, 0.3f, 0.36f), iron); Kit.Tube(b["Head"], new Vector3(s * 0.17f, 0.24f, 0f), 0.05f, 0.26f, bone, new Vector3(0f, 0f, s * -38f), 0.05f); for (int i = 0; i < 2; i++) Kit.Tube(b[s < 0 ? "LeftUpperArm" : "RightUpperArm"], new Vector3(s * (0f + i * 0.09f), 0.2f, 0f), 0.04f, 0.14f, iron, new Vector3(0f, 0f, s * -20f), 0.05f, 6); }
                    Kit.Box(b["Chest"], new Vector3(0f, 0.08f, 0.17f), new Vector3(0.5f, 0.34f, 0.1f), iron);
                    break;
                case "rei":
                {
                    Material purple = Cloth(new Color(0.42f, 0.16f, 0.6f)), gold = Mats.Var("arma_metal", new Color(1.3f, 0.92f, 0.35f), 2f, 0.2f), beard = Mats.Flat(new Color(0.85f, 0.85f, 0.88f));
                    Body(purple, purple, gold, iron, gold, Mats.Flat(new Color(0.6f, 0.72f, 0.62f)), 1.22f);
                    Kit.Box(b["Chest"], new Vector3(0f, -0.25f, -0.18f), new Vector3(0.52f, 1.05f, 0.04f), Cloth(new Color(0.75f, 0.1f, 0.14f)), new Vector3(7f, 0f, 0f)); Kit.Ring(b["Chest"], new Vector3(0f, 0.24f, 0f), 0.24f, Mats.Flat(new Color(0.95f, 0.93f, 0.88f)), 0.4f);
                    Kit.Box(b["Chest"], new Vector3(0f, 0.08f, 0.16f), new Vector3(0.3f, 0.26f, 0.05f), gold); Kit.Ball(b["Chest"], new Vector3(0f, 0.1f, 0.19f), 0.08f, Mats.Glow(new Color(0.7f, 0.25f, 1f), 3f));
                    Kit.Ball(b["Head"], new Vector3(0f, 0.02f, 0.06f), new Vector3(0.2f, 0.24f, 0.16f), beard); Eyes(Mats.Glow(new Color(0.75f, 0.35f, 1f), 5f), 0.05f);
                    Kit.Tube(b["Head"], new Vector3(0f, 0.25f, 0f), 0.13f, 0.08f, gold, default, 1.05f); for (int i = 0; i < 6; i++) Kit.Tube(b["Head"], Quaternion.Euler(0f, i * 60f, 0f) * new Vector3(0f, 0f, 0.12f) + Vector3.up * 0.33f, 0.025f, 0.1f, gold, default, 0.05f, 4);
                    break;
                }
                case "saqueador":
                {
                    Material rust = Mats.Var("ermo_lata", Color.white, 1.4f), tan = Mats.Flat(new Color(0.78f, 0.5f, 0.36f));
                    Body(leather, tan, leather, Mats.Flat(new Color(0.3f, 0.26f, 0.24f)), leather, tan, 1.12f);
                    Kit.Box(b["Head"], new Vector3(0f, 0.05f, 0.1f), new Vector3(0.2f, 0.13f, 0.1f), rust); for (int i = -1; i <= 1; i++) Kit.Box(b["Head"], new Vector3(i * 0.05f, 0.05f, 0.155f), new Vector3(0.015f, 0.09f, 0.01f), black);
                    for (int i = 0; i < 6; i++) Kit.Tube(b["Head"], new Vector3(0f, 0.25f - Mathf.Abs(i - 2f) * 0.02f, 0.1f - i * 0.05f), 0.025f, 0.2f, Mats.Flat(new Color(0.95f, 0.25f, 0.1f)), new Vector3(-10f - i * 9f, 0f, 0f), 0.2f, 5);
                    Kit.Ball(b["RightUpperArm"], new Vector3(0.02f, 0.05f, 0f), new Vector3(0.28f, 0.22f, 0.28f), Mats.Flat(new Color(0.06f, 0.055f, 0.06f))); for (int i = 0; i < 3; i++) Kit.Tube(b["RightUpperArm"], new Vector3(0.02f + i * 0.05f, 0.18f, 0f), 0.025f, 0.12f, iron, new Vector3(0f, 0f, -20f * i), 0.05f, 5);
                    Kit.Box(b["Chest"], new Vector3(0f, 0.08f, 0.14f), new Vector3(0.05f, 0.44f, 0.03f), rust, new Vector3(0f, 0f, 34f)); Eyes(Mats.Glow(new Color(1f, 0.85f, 0.4f), 2f), 0.045f);
                    break;
                }
                case "bandoleiro":
                {
                    Material poncho = Cloth(new Color(0.72f, 0.3f, 0.2f)), stripe = Cloth(new Color(0.95f, 0.8f, 0.45f)), straw = Mats.Flat(new Color(0.88f, 0.72f, 0.42f)), tan = Mats.Flat(new Color(0.68f, 0.44f, 0.32f));
                    Body(poncho, Cloth(new Color(0.8f, 0.76f, 0.66f)), tan, Mats.Flat(new Color(0.36f, 0.28f, 0.22f)), leather, tan, 0.98f);
                    Kit.Tube(b["Chest"], new Vector3(0f, -0.02f, 0f), 0.36f, 0.5f, poncho, default, 0.42f, 10); Kit.Tube(b["Chest"], new Vector3(0f, -0.16f, 0f), 0.345f, 0.06f, stripe, default, 0.92f, 10); Kit.Tube(b["Chest"], new Vector3(0f, -0.03f, 0f), 0.285f, 0.05f, stripe, default, 0.92f, 10);
                    Kit.Tube(b["Head"], new Vector3(0f, 0.2f, 0f), 0.36f, 0.03f, straw, default, 1f, 16); Kit.Tube(b["Head"], new Vector3(0f, 0.3f, 0f), 0.13f, 0.2f, straw, default, 0.6f, 12); Kit.Ring(b["Head"], new Vector3(0f, 0.215f, 0f), 0.36f, poncho, 0.1f);
                    Kit.Tube(b["Head"], new Vector3(0f, 0.035f, 0.03f), 0.12f, 0.12f, Cloth(new Color(0.15f, 0.15f, 0.2f)), new Vector3(180f, 0f, 0f), 0.6f, 8); Eyes(Mats.Glow(new Color(1f, 0.3f, 0.15f), 3f), 0.04f);
                    break;
                }
                case "xerife":
                {
                    Material tin = Mats.Var("ermo_lata", new Color(0.8f, 0.9f, 0.95f), 1.4f), gold = Mats.Var("arma_metal", new Color(1.3f, 0.92f, 0.35f), 2f, 0.2f), coat = Cloth(new Color(0.3f, 0.2f, 0.16f)), hot = Mats.Glow(new Color(1f, 0.5f, 0.1f), 4f);
                    Body(coat, coat, tin, tin, leather, tin, 1.2f);
                    Kit.Box(b["Head"], new Vector3(0f, 0.11f, 0.02f), new Vector3(0.25f, 0.27f, 0.25f), tin); Kit.Box(b["Head"], new Vector3(0f, 0.14f, 0.15f), new Vector3(0.19f, 0.05f, 0.02f), hot);
                    foreach (int s in new[] { -1, 1 }) Kit.Tube(b["Head"], new Vector3(s * 0.065f, 0.045f, 0.155f), 0.03f, 0.14f, gold, new Vector3(0f, 0f, s * 70f), 0.2f, 6);
                    Kit.Tube(b["Head"], new Vector3(0f, 0.25f, 0f), 0.3f, 0.03f, leather, default, 1f, 16); Kit.Tube(b["Head"], new Vector3(0f, 0.34f, 0f), 0.15f, 0.18f, leather, default, 0.85f, 12);
                    for (int i = 0; i < 5; i++) Kit.Blade(b["Chest"], new Vector3(-0.12f, 0.17f, 0.17f), 0.05f, 0.03f, 0.1f, gold, Quaternion.LookRotation(Quaternion.Euler(0f, 0f, i * 72f) * Vector3.up, Vector3.forward).eulerAngles);
                    Kit.Box(b["Chest"], new Vector3(0f, -0.32f, -0.16f), new Vector3(0.44f, 0.8f, 0.04f), coat, new Vector3(8f, 0f, 0f)); Kit.Box(b["Hips"], new Vector3(0f, 0.09f, 0f), new Vector3(0.42f, 0.08f, 0.3f), leather); Kit.Box(b["Hips"], new Vector3(0f, 0.09f, 0.16f), new Vector3(0.1f, 0.09f, 0.03f), gold);
                    Kit.Ball(b["Chest"], new Vector3(0f, 0.06f, 0.14f), 0.12f, hot);
                    break;
                }
                default:
                    Body(Mats.Flat(new Color(0.55f, 0.56f, 0.64f)), Mats.Flat(new Color(0.42f, 0.42f, 0.5f)), flesh, Mats.Flat(new Color(0.25f, 0.25f, 0.32f)), black, flesh, 1f);
                    Eyes(black); Kit.Box(b["Chest"], new Vector3(0f, 0.1f, 0.13f), new Vector3(0.12f, 0.12f, 0.02f), Mats.Glow(new Color(0.65f, 0.35f, 1f), 3f));
                    break;
            }
        }
    }
}
