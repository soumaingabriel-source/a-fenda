using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace Fenda.EditorTools
{
    /// <summary>
    /// O esqueleto humanoide provisório, o conjunto único de animações e o controlador que todos os personagens usam.
    /// As poses são escritas em termos de onde ficam mãos, pés e quadril; daí saem curvas de músculos, que servem em qualquer humanoide.
    /// </summary>
    public static class Humanoide
    {
        public const string Folder = "Assets/Fenda/Animacoes/", Characters = "Assets/Fenda/Resources/Personagens/";
        public const string ControllerPath = Folder + "Humanoide.controller";
        public static readonly string[] Keys = { "visitante", "pistoleiro", "cavaleiro", "soldado", "cacadora", "esqueleto", "besteiro", "brutamontes", "rei", "saqueador", "bandoleiro", "xerife" };

        // Esqueleto de 1,80 m em pose T, com os ossos alinhados aos eixos.
        public static readonly (string Bone, string Parent, Vector3 At)[] Rest =
        {
            ("Hips", null, new Vector3(0f, 0.95f, 0f)), ("Spine", "Hips", new Vector3(0f, 1.07f, 0f)), ("Chest", "Spine", new Vector3(0f, 1.24f, 0f)), ("Neck", "Chest", new Vector3(0f, 1.48f, 0f)), ("Head", "Neck", new Vector3(0f, 1.56f, 0f)),
            ("LeftShoulder", "Chest", new Vector3(-0.06f, 1.42f, 0f)), ("LeftUpperArm", "LeftShoulder", new Vector3(-0.2f, 1.42f, 0f)), ("LeftLowerArm", "LeftUpperArm", new Vector3(-0.47f, 1.42f, 0f)), ("LeftHand", "LeftLowerArm", new Vector3(-0.72f, 1.42f, 0f)),
            ("RightShoulder", "Chest", new Vector3(0.06f, 1.42f, 0f)), ("RightUpperArm", "RightShoulder", new Vector3(0.2f, 1.42f, 0f)), ("RightLowerArm", "RightUpperArm", new Vector3(0.47f, 1.42f, 0f)), ("RightHand", "RightLowerArm", new Vector3(0.72f, 1.42f, 0f)),
            ("LeftUpperLeg", "Hips", new Vector3(-0.1f, 0.91f, 0f)), ("LeftLowerLeg", "LeftUpperLeg", new Vector3(-0.1f, 0.49f, 0f)), ("LeftFoot", "LeftLowerLeg", new Vector3(-0.1f, 0.09f, 0f)), ("LeftToes", "LeftFoot", new Vector3(-0.1f, 0.02f, 0.14f)),
            ("RightUpperLeg", "Hips", new Vector3(0.1f, 0.91f, 0f)), ("RightLowerLeg", "RightUpperLeg", new Vector3(0.1f, 0.49f, 0f)), ("RightFoot", "RightLowerLeg", new Vector3(0.1f, 0.09f, 0f)), ("RightToes", "RightFoot", new Vector3(0.1f, 0.02f, 0.14f))
        };

        public static GameObject Skeleton(string name, out Dictionary<string, Transform> bones)
        {
            var root = new GameObject(name);
            bones = new Dictionary<string, Transform>();
            foreach (var r in Rest)
            {
                Transform t = new GameObject(r.Bone).transform;
                t.SetParent(r.Parent == null ? root.transform : bones[r.Parent], false);
                t.position = r.At;
                bones[r.Bone] = t;
            }
            return root;
        }

        /// <summary>Avatar humanoide a partir de um objeto já em pose T e do mapa osso humano → osso do modelo.</summary>
        public static Avatar MakeAvatar(GameObject root, Dictionary<string, Transform> map)
        {
            var human = new List<HumanBone>();
            foreach (KeyValuePair<string, Transform> e in map)
                human.Add(new HumanBone { humanName = e.Key, boneName = e.Value.name, limit = new HumanLimit { useDefaultValues = true } });
            var skeleton = new List<SkeletonBone>();
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
                skeleton.Add(new SkeletonBone { name = t.name, position = t.localPosition, rotation = t.localRotation, scale = t.localScale });
            var description = new HumanDescription
            {
                human = human.ToArray(), skeleton = skeleton.ToArray(), upperArmTwist = 0.5f, lowerArmTwist = 0.5f, upperLegTwist = 0.5f, lowerLegTwist = 0.5f,
                armStretch = 0.05f, legStretch = 0.05f, feetSpacing = 0f, hasTranslationDoF = false
            };
            Avatar avatar = AvatarBuilder.BuildHumanAvatar(root, description);
            avatar.name = root.name;
            return avatar;
        }

        // ---------- poses ----------

        sealed class Pose
        {
            public Vector3 Hips = new Vector3(0f, 0.93f, 0f), HipsTurn, Spine, Chest, Head;
            public Vector3 HandR = new Vector3(0.3f, 0.87f, 0.06f), HandL = new Vector3(-0.3f, 0.87f, 0.06f), ElbowR = new Vector3(0.5f, -0.2f, -1f), ElbowL = new Vector3(-0.5f, -0.2f, -1f);
            public Vector3 FootR = new Vector3(0.12f, 0.09f, 0f), FootL = new Vector3(-0.12f, 0.09f, 0f), Knee = Vector3.forward;
            public float ToeR, ToeL;
        }

        static void Set(Dictionary<string, Transform> b, Transform root, Pose p)
        {
            foreach (var r in Rest) b[r.Bone].localRotation = Quaternion.identity;
            b["Hips"].localPosition = p.Hips;
            b["Hips"].localRotation = Quaternion.Euler(p.HipsTurn);
            b["Spine"].localRotation = Quaternion.Euler(p.Spine);
            b["Chest"].localRotation = Quaternion.Euler(p.Chest);
            b["Neck"].localRotation = Quaternion.Euler(p.Head * 0.4f); b["Head"].localRotation = Quaternion.Euler(p.Head * 0.6f);
            Limb(b["RightUpperArm"], b["RightLowerArm"], b["RightHand"], p.HandR, p.ElbowR, Vector3.right, Vector3.down);
            Limb(b["LeftUpperArm"], b["LeftLowerArm"], b["LeftHand"], p.HandL, p.ElbowL, Vector3.left, Vector3.up);
            Limb(b["RightUpperLeg"], b["RightLowerLeg"], b["RightFoot"], p.FootR, p.Knee, Vector3.down, Vector3.right);
            Limb(b["LeftUpperLeg"], b["LeftLowerLeg"], b["LeftFoot"], p.FootL, p.Knee, Vector3.down, Vector3.right);
            b["RightFoot"].rotation = Quaternion.Euler(p.ToeR, 0f, 0f); b["LeftFoot"].rotation = Quaternion.Euler(p.ToeL, 0f, 0f);
        }

        /// <summary>Dobra um braço ou perna para a ponta chegar no alvo, com o joelho ou cotovelo para o lado pedido.</summary>
        static void Limb(Transform upper, Transform lower, Transform end, Vector3 target, Vector3 bend, Vector3 restDirection, Vector3 restNormal)
        {
            Vector3 from = upper.position, to = target - from;
            float a = lower.localPosition.magnitude, c = end.localPosition.magnitude, d = Mathf.Clamp(to.magnitude, 0.08f, (a + c) * 0.998f);
            Vector3 way = to.normalized, side = Vector3.ProjectOnPlane(bend, way).normalized;
            float cos = Mathf.Clamp((a * a + d * d - c * c) / (2f * a * d), -1f, 1f);
            Vector3 joint = from + way * (cos * a) + side * (Mathf.Sqrt(1f - cos * cos) * a), tip = from + way * d;
            Vector3 u = (joint - from).normalized, l = (tip - joint).normalized, normal = Vector3.Cross(u, l).normalized;
            Quaternion rest = Quaternion.Inverse(Quaternion.LookRotation(restDirection, restNormal));
            upper.rotation = Quaternion.LookRotation(u, normal) * rest;
            lower.rotation = Quaternion.LookRotation(l, normal) * rest;
        }

        static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);

        /// <summary>Mistura quadros-chave: (tempo, pose).</summary>
        static Func<float, Pose> Keyed(params (float T, Pose P)[] keys) => t =>
        {
            int i = 0;
            while (i < keys.Length - 2 && t > keys[i + 1].T) i++;
            float k = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(keys[i].T, keys[i + 1].T, t));
            Pose a = keys[i].P, b = keys[i + 1].P;
            Vector3 L(Vector3 x, Vector3 y) => Vector3.Lerp(x, y, k);
            return new Pose
            {
                Hips = L(a.Hips, b.Hips), HipsTurn = L(a.HipsTurn, b.HipsTurn), Spine = L(a.Spine, b.Spine), Chest = L(a.Chest, b.Chest), Head = L(a.Head, b.Head),
                HandR = L(a.HandR, b.HandR), HandL = L(a.HandL, b.HandL), ElbowR = L(a.ElbowR, b.ElbowR), ElbowL = L(a.ElbowL, b.ElbowL),
                FootR = L(a.FootR, b.FootR), FootL = L(a.FootL, b.FootL), Knee = L(a.Knee, b.Knee), ToeR = Mathf.Lerp(a.ToeR, b.ToeR, k), ToeL = Mathf.Lerp(a.ToeL, b.ToeL, k)
            };
        };

        static Func<float, Pose> Hold(Pose p) => t => { p.Chest.x += 0f; return p; };

        static Pose Stride(float phase, float reach, float lift, float bob, float lean, float swing)
        {
            float r = phase * Mathf.PI * 2f, l = r + Mathf.PI;
            Vector3 Foot(float a, float x) => V(x, 0.09f + Mathf.Max(0f, Mathf.Sin(a)) * lift, -Mathf.Cos(a) * reach);
            return new Pose
            {
                Hips = V(0f, 0.91f - reach * 0.08f + Mathf.Abs(Mathf.Sin(r)) * bob, 0f), HipsTurn = V(lean * 0.4f, Mathf.Cos(r) * 6f, 0f), Spine = V(lean * 0.6f, -Mathf.Cos(r) * 8f, 0f), Chest = V(lean * 0.3f, -Mathf.Cos(r) * 6f, 0f), Head = V(-lean * 0.9f, 0f, 0f),
                FootR = Foot(r, 0.1f), FootL = Foot(l, -0.1f), ToeR = Mathf.Max(0f, Mathf.Sin(r)) * 40f, ToeL = Mathf.Max(0f, Mathf.Sin(l)) * 40f,
                HandR = V(0.3f, 0.95f + swing * 0.3f, 0.08f + Mathf.Cos(r) * swing), HandL = V(-0.3f, 0.95f + swing * 0.3f, 0.08f - Mathf.Cos(r) * swing)
            };
        }

        static Dictionary<string, (float Length, bool Loop, Func<float, Pose> At)> Clips()
        {
            Pose gun = new Pose { HandR = V(0.13f, 1.3f, 0.42f), HandL = V(-0.03f, 1.28f, 0.5f), ElbowR = V(0.8f, -1f, -0.3f), ElbowL = V(-0.8f, -1f, 0f) };
            Pose bow = new Pose { HandL = V(-0.1f, 1.38f, 0.55f), HandR = V(0.12f, 1.36f, 0.2f), ElbowL = V(-0.8f, -0.6f, 0f), ElbowR = V(1f, 0.1f, -0.5f), Chest = V(0f, 24f, 0f), Head = V(0f, -20f, 0f) };
            Pose sword = new Pose { HandR = V(0.3f, 1.12f, 0.34f), HandL = V(-0.26f, 1.16f, 0.32f), ElbowR = V(0.8f, -0.8f, -0.5f), ElbowL = V(-0.8f, -0.8f, -0.4f), Chest = V(4f, -8f, 0f) };
            Pose Arm(Vector3 hand, Vector3 chest, Vector3? left = null, Vector3? spine = null) => new Pose { HandR = hand, HandL = left ?? sword.HandL, ElbowR = V(0.9f, -0.4f, -0.5f), ElbowL = sword.ElbowL, Chest = chest, Spine = spine ?? Vector3.zero, Head = -chest * 0.6f };
            Pose stand = new Pose();
            Pose down = new Pose { Hips = V(0f, 0.17f, -0.2f), HipsTurn = V(-82f, 10f, 0f), Spine = V(8f, 0f, 0f), Chest = V(6f, 0f, 0f), Head = V(18f, 20f, 0f), FootR = V(0.2f, 0.1f, 0.62f), FootL = V(-0.16f, 0.1f, 0.5f), Knee = V(0f, 1f, 0.3f), HandR = V(0.52f, 0.09f, -0.55f), HandL = V(-0.2f, 0.34f, -0.35f), ElbowR = V(1f, 0.2f, 0f), ElbowL = V(-1f, 0.2f, 0f), ToeR = -50f, ToeL = -40f };
            Pose buckle = new Pose { Hips = V(0f, 0.58f, -0.08f), HipsTurn = V(-14f, 0f, 0f), Spine = V(24f, 0f, 0f), Chest = V(16f, 8f, 0f), Head = V(16f, 0f, 0f), HandR = V(0.4f, 0.62f, 0.2f), HandL = V(-0.4f, 0.66f, 0.12f), FootL = V(-0.13f, 0.09f, 0.16f), FootR = V(0.13f, 0.09f, -0.08f) };
            Pose flung = new Pose { Hips = V(0f, 0.8f, -0.1f), HipsTurn = V(-32f, 14f, 0f), Spine = V(-14f, 0f, 0f), Chest = V(-14f, 0f, 0f), Head = V(-20f, 0f, 0f), HandR = V(0.62f, 1.3f, 0.1f), HandL = V(-0.62f, 1.2f, 0.15f), FootR = V(0.16f, 0.16f, 0.26f), FootL = V(-0.14f, 0.09f, 0.1f) };
            Pose flat = new Pose { Hips = V(0f, 0.15f, -0.5f), HipsTurn = V(-90f, 0f, 0f), Head = V(-6f, 26f, 0f), FootR = V(0.24f, 0.09f, 0.34f), FootL = V(-0.2f, 0.09f, 0.28f), Knee = V(0f, 1f, 0.2f), HandR = V(0.66f, 0.07f, -0.95f), HandL = V(-0.6f, 0.07f, -1.1f), ElbowR = V(1f, 0.1f, 0f), ElbowL = V(-1f, 0.1f, 0f), ToeR = -60f, ToeL = -60f };
            Pose kneel = new Pose { Hips = V(0f, 0.52f, 0f), Spine = V(18f, 0f, 0f), FootR = V(0.12f, 0.12f, -0.34f), ToeR = 50f, FootL = V(-0.14f, 0.09f, 0.26f), HandL = V(-0.2f, 0.6f, 0.34f), HandR = V(0.34f, 0.5f, 0.1f) };

            return new Dictionary<string, (float, bool, Func<float, Pose>)>
            {
                ["Parado"] = (2f, true, t => { float s = Mathf.Sin(t * Mathf.PI); return new Pose { Hips = V(0f, 0.925f + s * 0.006f, 0f), Chest = V(1.5f + s * 1.5f, 0f, 0f), FootR = V(0.13f, 0.09f, -0.04f), FootL = V(-0.13f, 0.09f, 0.06f), HandR = V(0.29f, 0.88f + s * 0.008f, 0.08f), HandL = V(-0.29f, 0.88f + s * 0.008f, 0.08f) }; }),
                ["Andar"] = (0.9f, true, t => Stride(t / 0.9f, 0.3f, 0.1f, 0.025f, 5f, 0.18f)),
                ["Correr"] = (0.56f, true, t => Stride(t / 0.56f, 0.5f, 0.3f, 0.06f, 16f, 0.3f)),
                ["Pular"] = (0.5f, false, Keyed((0f, new Pose { Hips = V(0f, 0.8f, 0f), Spine = V(14f, 0f, 0f) }), (0.12f, new Pose { Hips = V(0f, 0.96f, 0f), FootR = V(0.12f, 0.2f, -0.2f), FootL = V(-0.12f, 0.3f, 0.12f), HandR = V(0.45f, 1.2f, 0.15f), HandL = V(-0.45f, 1.2f, 0.15f), ToeR = 40f, ToeL = 20f }), (0.5f, new Pose { Hips = V(0f, 0.96f, 0f), FootR = V(0.12f, 0.24f, -0.12f), FootL = V(-0.12f, 0.34f, 0.18f), HandR = V(0.5f, 1.28f, 0.1f), HandL = V(-0.5f, 1.28f, 0.1f), ToeR = 30f, ToeL = 10f }))),
                ["Cair"] = (0.75f, false, Keyed((0f, stand), (0.28f, buckle), (0.6f, down), (0.75f, down))),
                ["Levantar"] = (0.8f, false, Keyed((0f, down), (0.4f, kneel), (0.8f, stand))),
                ["Morrer"] = (0.7f, false, Keyed((0f, stand), (0.18f, flung), (0.48f, flat), (0.7f, flat))),
                ["SegurarArma"] = (1f, true, _ => gun), ["SegurarArco"] = (1f, true, _ => bow), ["SegurarEspada"] = (1f, true, _ => sword),
                ["Tiro"] = (0.16f, false, Keyed((0f, gun), (0.035f, new Pose { HandR = V(0.13f, 1.35f, 0.33f), HandL = V(-0.03f, 1.33f, 0.41f), ElbowR = gun.ElbowR, ElbowL = gun.ElbowL, Chest = V(-5f, 0f, 0f) }), (0.16f, gun))),
                ["Mirar"] = (1f, false, Keyed((0f, gun), (0.2f, new Pose { HandR = V(0.1f, 1.4f, 0.4f), HandL = V(-0.02f, 1.36f, 0.52f), ElbowR = gun.ElbowR, ElbowL = gun.ElbowL, Head = V(6f, 0f, 6f) }), (1f, new Pose { HandR = V(0.1f, 1.4f, 0.4f), HandL = V(-0.02f, 1.36f, 0.52f), ElbowR = gun.ElbowR, ElbowL = gun.ElbowL, Head = V(6f, 0f, 6f) }))),
                ["Golpe1"] = (0.5f, false, Keyed((0f, Arm(V(0.6f, 1.4f, 0f), V(0f, 34f, 0f))), (0.13f, Arm(V(-0.22f, 1.06f, 0.5f), V(8f, -34f, 0f))), (0.5f, sword))),
                ["Golpe2"] = (0.5f, false, Keyed((0f, Arm(V(-0.3f, 1.36f, 0.32f), V(0f, -38f, 0f))), (0.13f, Arm(V(0.62f, 1.1f, 0.3f), V(6f, 36f, 0f))), (0.5f, sword))),
                ["Golpe3"] = (0.6f, false, Keyed((0f, Arm(V(0.18f, 1.86f, -0.05f), V(-18f, 6f, 0f), V(-0.1f, 1.7f, 0.05f), V(-8f, 0f, 0f))), (0.15f, Arm(V(0.06f, 0.72f, 0.56f), V(26f, 0f, 0f), V(-0.12f, 0.8f, 0.5f), V(18f, 0f, 0f))), (0.3f, Arm(V(0.06f, 0.72f, 0.56f), V(26f, 0f, 0f), V(-0.12f, 0.8f, 0.5f), V(18f, 0f, 0f))), (0.6f, sword))),
                ["GolpeForte"] = (0.6f, false, Keyed((0f, Arm(V(0.6f, 1.6f, -0.2f), V(-8f, 48f, 0f))), (0.16f, Arm(V(-0.4f, 0.9f, 0.4f), V(16f, -50f, 0f), null, V(8f, -16f, 0f))), (0.32f, Arm(V(-0.4f, 0.9f, 0.4f), V(16f, -50f, 0f), null, V(8f, -16f, 0f))), (0.6f, sword))),
                ["Dano"] = (0.28f, false, Keyed((0f, sword), (0.07f, new Pose { Spine = V(-14f, 10f, 0f), Chest = V(-14f, 14f, 0f), Head = V(-18f, 0f, 0f), HandR = V(0.5f, 1.2f, 0.1f), HandL = V(-0.45f, 1.2f, 0.18f) }), (0.28f, sword))),
                ["Preparar"] = (0.6f, false, Keyed((0f, sword), (0.22f, Arm(V(0.6f, 1.46f, -0.08f), V(-4f, 38f, 0f))), (0.6f, Arm(V(0.62f, 1.5f, -0.14f), V(-6f, 44f, 0f))))),
                ["Erguer"] = (1.1f, false, Keyed((0f, sword), (0.45f, Arm(V(0.2f, 1.84f, 0f), V(-14f, 6f, 0f), V(-0.1f, 1.72f, 0.06f))), (1.1f, Arm(V(0.18f, 1.9f, -0.08f), V(-20f, 6f, 0f), V(-0.1f, 1.76f, 0.02f), V(-8f, 0f, 0f))))),
                ["Invocar"] = (1.2f, false, Keyed((0f, sword), (0.35f, new Pose { HandR = V(0.6f, 1.75f, 0.2f), HandL = V(-0.6f, 1.75f, 0.2f), ElbowR = V(1f, -0.4f, 0f), ElbowL = V(-1f, -0.4f, 0f), Chest = V(-18f, 0f, 0f), Head = V(-20f, 0f, 0f) }), (0.95f, new Pose { HandR = V(0.64f, 1.8f, 0.16f), HandL = V(-0.64f, 1.8f, 0.16f), ElbowR = V(1f, -0.4f, 0f), ElbowL = V(-1f, -0.4f, 0f), Chest = V(-22f, 0f, 0f), Head = V(-24f, 0f, 0f) }), (1.2f, sword)))
            };
        }

        static AnimationClip Record(string name, float length, bool loop, Func<float, Pose> at, GameObject body, Dictionary<string, Transform> bones, HumanPoseHandler handler)
        {
            int frames = Mathf.Max(2, Mathf.RoundToInt(length * 30f)) + 1;
            var curves = new AnimationCurve[HumanTrait.MuscleCount + 7];
            for (int i = 0; i < curves.Length; i++) curves[i] = new AnimationCurve();
            var pose = new HumanPose();
            Quaternion last = Quaternion.identity;
            for (int f = 0; f < frames; f++)
            {
                float t = length * f / (frames - 1);
                Set(bones, body.transform, at(loop && f == frames - 1 ? 0f : t));
                handler.GetHumanPose(ref pose);
                for (int m = 0; m < HumanTrait.MuscleCount; m++) curves[m].AddKey(new Keyframe(t, pose.muscles[m]));
                Quaternion q = pose.bodyRotation;
                if (Quaternion.Dot(q, last) < 0f) q = new Quaternion(-q.x, -q.y, -q.z, -q.w);
                last = q;
                float[] root = { pose.bodyPosition.x, pose.bodyPosition.y, pose.bodyPosition.z, q.x, q.y, q.z, q.w };
                for (int i = 0; i < 7; i++) curves[HumanTrait.MuscleCount + i].AddKey(new Keyframe(t, root[i]));
            }
            string path = Folder + name + ".anim";
            var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
            bool fresh = clip == null;
            if (fresh) clip = new AnimationClip();
            clip.name = name; clip.frameRate = 30f;
            clip.ClearCurves();
            string[] roots = { "RootT.x", "RootT.y", "RootT.z", "RootQ.x", "RootQ.y", "RootQ.z", "RootQ.w" };
            var bindings = new List<EditorCurveBinding>();
            var all = new List<AnimationCurve>();
            for (int i = 0; i < curves.Length; i++)
            {
                string property = i < HumanTrait.MuscleCount ? HumanTrait.MuscleName[i] : roots[i - HumanTrait.MuscleCount];
                if (i < HumanTrait.MuscleCount && i >= 55) continue; // dedos ficam na posição natural
                for (int k = 0; k < curves[i].length; k++) curves[i].SmoothTangents(k, 0f);
                bindings.Add(EditorCurveBinding.FloatCurve("", typeof(Animator), property));
                all.Add(curves[i]);
            }
            AnimationUtility.SetEditorCurves(clip, bindings.ToArray(), all.ToArray());
            AnimationClipSettings settings = AnimationUtility.GetAnimationClipSettings(clip);
            settings.loopTime = loop;
            settings.loopBlendOrientation = settings.loopBlendPositionY = settings.loopBlendPositionXZ = true;
            settings.keepOriginalOrientation = settings.keepOriginalPositionY = settings.keepOriginalPositionXZ = true;
            settings.heightFromFeet = false;
            AnimationUtility.SetAnimationClipSettings(clip, settings);
            if (fresh) AssetDatabase.CreateAsset(clip, path); else EditorUtility.SetDirty(clip);
            return clip;
        }

        [MenuItem("Fenda/Recriar bonecos provisórios")]
        public static void Provisorios()
        {
            Directory.CreateDirectory(Folder); Directory.CreateDirectory(Characters);
            AssetDatabase.Refresh();
            GameObject body = Skeleton("Humanoide", out Dictionary<string, Transform> bones);
            Avatar avatar = MakeAvatar(body, bones);
            if (!avatar.isValid || !avatar.isHuman) throw new Exception("O esqueleto provisório não virou humanoide");
            const string avatarPath = Folder + "Humanoide.asset";
            var saved = AssetDatabase.LoadAssetAtPath<Avatar>(avatarPath);
            if (saved == null) { AssetDatabase.CreateAsset(avatar, avatarPath); saved = avatar; } else { EditorUtility.CopySerialized(avatar, saved); }
            var handler = new HumanPoseHandler(saved, body.transform);
            var clips = new Dictionary<string, AnimationClip>();
            foreach (KeyValuePair<string, (float Length, bool Loop, Func<float, Pose> At)> c in Clips()) clips[c.Key] = Record(c.Key, c.Value.Length, c.Value.Loop, c.Value.At, body, bones, handler);
            handler.Dispose();
            UnityEngine.Object.DestroyImmediate(body);
            Controller(clips);
            foreach (string key in Keys) Provisorio(key);
            AssetDatabase.SaveAssets();
        }

        static void Controller(Dictionary<string, AnimationClip> clips)
        {
            AssetDatabase.DeleteAsset(ControllerPath);
            AnimatorController c = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
            c.AddParameter("Vel", AnimatorControllerParameterType.Float);
            AnimatorStateMachine low = c.layers[0].stateMachine;
            AnimatorState walk = c.CreateBlendTreeInController("Andar", out BlendTree tree, 0);
            tree.blendParameter = "Vel"; tree.useAutomaticThresholds = false;
            tree.AddChild(clips["Parado"], 0f); tree.AddChild(clips["Andar"], 2.2f); tree.AddChild(clips["Correr"], 6.5f);
            low.defaultState = walk;
            foreach (string name in new[] { "Pular", "Cair", "Levantar", "Morrer" }) low.AddState(name).motion = clips[name];
            foreach (ChildAnimatorState s in low.states)
                if (s.state.name == "Levantar") { AnimatorStateTransition back = s.state.AddTransition(walk); back.hasExitTime = true; back.exitTime = 0.9f; back.duration = 0.15f; }

            var mask = new AvatarMask { name = "Tronco" };
            for (int i = 0; i < (int)AvatarMaskBodyPart.LastBodyPart; i++)
            {
                var part = (AvatarMaskBodyPart)i;
                mask.SetHumanoidBodyPartActive(part, part is AvatarMaskBodyPart.Body or AvatarMaskBodyPart.Head or AvatarMaskBodyPart.LeftArm or AvatarMaskBodyPart.RightArm or AvatarMaskBodyPart.LeftFingers or AvatarMaskBodyPart.RightFingers);
            }
            AssetDatabase.AddObjectToAsset(mask, c);
            var machine = new AnimatorStateMachine { name = "Tronco", hideFlags = HideFlags.HideInHierarchy };
            AssetDatabase.AddObjectToAsset(machine, c);
            c.AddLayer(new AnimatorControllerLayer { name = "Tronco", stateMachine = machine, avatarMask = mask, defaultWeight = 1f, blendingMode = AnimatorLayerBlendingMode.Override });
            machine.defaultState = machine.AddState("Vazio");
            foreach (string name in new[] { "SegurarArma", "SegurarArco", "SegurarEspada", "Tiro", "Mirar", "Golpe1", "Golpe2", "Golpe3", "GolpeForte", "Dano", "Preparar", "Erguer", "Invocar" }) machine.AddState(name).motion = clips[name];
            EditorUtility.SetDirty(c);
        }

        /// <summary>Prefab do personagem com as formas simples.</summary>
        public static void Provisorio(string key)
        {
            GameObject body = Skeleton(key, out _);
            var animator = body.AddComponent<Animator>();
            animator.avatar = AssetDatabase.LoadAssetAtPath<Avatar>(Folder + "Humanoide.asset");
            animator.runtimeAnimatorController = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(ControllerPath);
            animator.applyRootMotion = false;
            body.AddComponent<CorpoProvisorio>().Quem = key;
            PrefabUtility.SaveAsPrefabAsset(body, Characters + key + ".prefab");
            UnityEngine.Object.DestroyImmediate(body);
        }
    }
}
