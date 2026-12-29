using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Fenda
{
    /// <summary>
    /// Personagem humanoide visto em terceira pessoa. O prefab vem de Resources/Personagens: provisório ou importado do Meshy,
    /// os dois com o mesmo conjunto de animações.
    /// </summary>
    public sealed class Boneco : MonoBehaviour
    {
        static readonly int Vel = Animator.StringToHash("Vel");
        Animator _animator;
        Transform _right, _left, _rightElbow;
        string _hold = "Vazio";
        float _speed, _backAt = -1f, _air, _flash, _freeze;
        bool _downed, _jumping;
        Renderer[] _renderers;
        MaterialPropertyBlock _block;

        public Transform Cabeca { get; private set; }
        public Vector3 MaoDireita => _right != null ? _right.position : transform.position + transform.rotation * new Vector3(0.3f, 1.1f, 0.3f);
        public Vector3 MaoEsquerda => _left != null ? _left.position : transform.position + transform.rotation * new Vector3(-0.3f, 1.1f, 0.3f);
        public Vector3 DirecaoDaMao => _right != null && _rightElbow != null ? (_right.position - _rightElbow.position).normalized : transform.forward;

        public static Boneco Criar(Transform parent, string key, float scale = 1f)
        {
            GameObject prefab = Resources.Load<GameObject>("Personagens/" + key);
            GameObject host = prefab != null ? Instantiate(prefab, parent) : new GameObject(key);
            if (prefab == null) { host.transform.SetParent(parent, false); Debug.LogError("Falta o personagem " + key); }
            host.name = "Boneco " + key;
            host.transform.localPosition = Vector3.zero;
            host.transform.localRotation = Quaternion.identity;
            host.transform.localScale = prefab != null ? prefab.transform.localScale * scale : Vector3.one * scale;
            var body = host.AddComponent<Boneco>();
            body.Setup();
            return body;
        }

        void Setup()
        {
            _animator = GetComponentInChildren<Animator>();
            _renderers = GetComponentsInChildren<Renderer>(true);
            _block = new MaterialPropertyBlock();
            if (_animator == null || !_animator.isHuman) return;
            _animator.applyRootMotion = false;
            _animator.cullingMode = AnimatorCullingMode.CullUpdateTransforms;
            _right = _animator.GetBoneTransform(HumanBodyBones.RightHand);
            _left = _animator.GetBoneTransform(HumanBodyBones.LeftHand);
            _rightElbow = _animator.GetBoneTransform(HumanBodyBones.RightLowerArm);
            Cabeca = _animator.GetBoneTransform(HumanBodyBones.Head);
        }

        bool Ready => _animator != null && _animator.isActiveAndEnabled && _animator.runtimeAnimatorController != null;

        public void Hold(string state)
        {
            _hold = state;
            if (Ready && !_downed) _animator.CrossFadeInFixedTime(state, 0.15f, 1);
        }

        public void Play(string state, float speed = 1f)
        {
            if (!Ready) return;
            switch (state)
            {
                case "Cair": case "Morrer":
                    _downed = true;
                    _backAt = -1f;
                    _animator.CrossFadeInFixedTime(state, 0.08f, 0);
                    _animator.CrossFadeInFixedTime("Vazio", 0.08f, 1);
                    break;
                case "Levantar":
                    _downed = false;
                    _animator.CrossFadeInFixedTime(state, 0.1f, 0);
                    _animator.CrossFadeInFixedTime(_hold, 0.5f, 1);
                    break;
                default:
                    if (_downed) return;
                    _animator.speed = speed;
                    _animator.CrossFadeInFixedTime(state, 0.05f, 1, 0f);
                    _backAt = Time.time + (state == "Tiro" ? 0.16f : state == "Dano" ? 0.28f : state == "Invocar" ? 1.2f : 0.62f) / Mathf.Max(0.1f, speed);
                    break;
            }
        }

        public void Walk(float speed, bool grounded)
        {
            if (!Ready) return;
            _speed = Mathf.Lerp(_speed, speed, 1f - Mathf.Exp(-12f * Time.deltaTime));
            _animator.SetFloat(Vel, _speed);
            if (_downed) return;
            _air = grounded ? 0f : _air + Time.deltaTime;
            bool jumping = _air > 0.12f;
            if (jumping == _jumping) return;
            _jumping = jumping;
            _animator.CrossFadeInFixedTime(jumping ? "Pular" : "Andar", 0.12f, 0);
        }

        /// <summary>Clarão branco e um instante parado: a reação ao impacto.</summary>
        public void Impact(float freeze)
        {
            _flash = 0.09f;
            _freeze = Mathf.Max(_freeze, freeze);
        }

        void LateUpdate()
        {
            if (_backAt > 0f && Time.time > _backAt)
            {
                _backAt = -1f;
                if (Ready && !_downed) { _animator.speed = 1f; _animator.CrossFadeInFixedTime(_hold, 0.14f, 1); }
            }
            if (_freeze > 0f)
            {
                _freeze -= Time.deltaTime;
                if (_animator != null) _animator.speed = _freeze > 0f ? 0.02f : 1f;
            }
            if (_flash <= 0f) return;
            _flash -= Time.deltaTime;
            Paint(_renderers, _block, _flash > 0f);
        }

        public static void Paint(Renderer[] renderers, MaterialPropertyBlock block, bool hot)
        {
            block.SetColor("_BaseColor", new Color(5f, 4.4f, 4f));
            foreach (Renderer r in renderers) if (r != null) r.SetPropertyBlock(hot ? block : null);
        }

        public void ShadowsOnly() => ShadowsOnly(transform);

        public static void ShadowsOnly(Transform root)
        {
            foreach (Renderer r in root.GetComponentsInChildren<Renderer>(true))
                if (r.sharedMaterial != null && r.sharedMaterial.renderQueue >= 2900) r.enabled = false;
                else r.shadowCastingMode = ShadowCastingMode.ShadowsOnly;
            foreach (Light light in root.GetComponentsInChildren<Light>(true)) light.enabled = false;
        }

        /// <summary>
        /// Esconde a cabeça do corpo e devolve uma cópia solta dela: é a que o Rei carrega e arremessa.
        /// Serve tanto para o boneco de peças quanto para um modelo com pele.
        /// </summary>
        public Transform TirarCabeca(Transform parent)
        {
            Transform copy = Kit.Group(parent, "Cabeca");
            if (Cabeca == null) { Kit.Ball(copy, Vector3.zero, 0.3f, Mats.Flat(new Color(0.8f, 0.7f, 0.6f))); return copy; }
            Vector3 up = transform.up;
            Quaternion straight = Quaternion.Inverse(transform.rotation);
            Vector3 center = Cabeca.position + up * 0.1f * transform.lossyScale.y;
            foreach (MeshRenderer part in Cabeca.GetComponentsInChildren<MeshRenderer>())
            {
                Transform piece = new GameObject(part.name).transform;
                piece.SetParent(copy, false);
                piece.localPosition = straight * (part.transform.position - center) / transform.lossyScale.y;
                piece.localRotation = straight * part.transform.rotation;
                piece.localScale = part.transform.lossyScale / transform.lossyScale.y;
                piece.gameObject.AddComponent<MeshFilter>().sharedMesh = part.GetComponent<MeshFilter>().sharedMesh;
                piece.gameObject.AddComponent<MeshRenderer>().sharedMaterial = part.sharedMaterial;
            }
            foreach (SkinnedMeshRenderer skin in GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                Mesh mesh = CutHead(skin, center, straight);
                if (mesh == null) continue;
                Transform piece = Kit.Group(copy, "Pele");
                piece.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
                piece.gameObject.AddComponent<MeshRenderer>().sharedMaterials = skin.sharedMaterials;
            }
            Cabeca.localScale = Vector3.one * 0.0001f;
            return copy;
        }

        Mesh CutHead(SkinnedMeshRenderer skin, Vector3 center, Quaternion straight)
        {
            Mesh source = skin.sharedMesh;
            if (source == null || !source.isReadable) return null;
            var isHead = new bool[skin.bones.Length];
            for (int i = 0; i < isHead.Length; i++) isHead[i] = skin.bones[i] != null && skin.bones[i].IsChildOf(Cabeca);
            BoneWeight[] weights = source.boneWeights;
            if (weights.Length == 0) return null;
            var baked = new Mesh();
            skin.BakeMesh(baked, true);
            Vector3[] v = baked.vertices, n = baked.normals;
            Vector2[] uv = source.uv;
            var map = new Dictionary<int, int>();
            var nv = new List<Vector3>(); var nn = new List<Vector3>(); var nuv = new List<Vector2>();
            var made = new Mesh { name = "CabecaSolta", subMeshCount = source.subMeshCount, indexFormat = source.indexFormat };
            float scale = transform.lossyScale.y;
            var lists = new List<int>[source.subMeshCount];
            for (int s = 0; s < source.subMeshCount; s++)
            {
                lists[s] = new List<int>();
                int[] t = source.GetTriangles(s);
                for (int i = 0; i < t.Length; i += 3)
                {
                    if (!isHead[weights[t[i]].boneIndex0] || !isHead[weights[t[i + 1]].boneIndex0] || !isHead[weights[t[i + 2]].boneIndex0]) continue;
                    for (int k = 0; k < 3; k++)
                    {
                        int old = t[i + k];
                        if (!map.TryGetValue(old, out int now))
                        {
                            map[old] = now = nv.Count;
                            nv.Add(straight * (skin.transform.TransformPoint(v[old]) - center) / scale);
                            nn.Add(straight * skin.transform.TransformDirection(n[old]));
                            nuv.Add(uv.Length > old ? uv[old] : Vector2.zero);
                        }
                        lists[s].Add(now);
                    }
                }
            }
            Destroy(baked);
            if (nv.Count == 0) return null;
            made.SetVertices(nv); made.SetNormals(nn); made.SetUVs(0, nuv);
            for (int s = 0; s < lists.Length; s++) made.SetTriangles(lists[s], s);
            made.RecalculateBounds();
            return made;
        }

        /// <summary>Vira corpo caído: solta do dono, toca a morte e afunda.</summary>
        public void Corpse(Vector3 push)
        {
            transform.SetParent(null, true);
            Play("Morrer");
            if (_animator != null) _animator.speed = 1f;
            var fade = gameObject.AddComponent<Cadaver>();
            fade.Push = push;
            fade.Look = _renderers;
        }
    }

    /// <summary>Corpo sem dono: escorrega com o golpe, espera e some no chão.</summary>
    public sealed class Cadaver : MonoBehaviour
    {
        public Vector3 Push;
        public Renderer[] Look;
        public float Wait = 1.7f;
        float _t;

        void Update()
        {
            _t += Time.deltaTime;
            Vector3 step = Push * Time.deltaTime;
            if (Push.sqrMagnitude > 0.05f && !Physics.Raycast(transform.position + Vector3.up * 0.6f, step.normalized, 0.6f, Camadas.Solido)) transform.position += step;
            Push *= Mathf.Exp(-4.5f * Time.deltaTime);
            if (_t > Wait) transform.position += Vector3.down * Time.deltaTime * 1.1f;
            if (_t > Wait + 1.4f) Destroy(gameObject);
        }
    }
}
