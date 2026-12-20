namespace P06X
{
    using System.Collections.Generic;
    using System.Linq;
    using Helpers;
    using UnityEngine;

    /// <summary>
    /// What the boost, the dodge and the second jump look like: streaks of light, rings and afterimages.
    /// Sits on the player and watches the moves by itself. All of it is made once and used again.
    /// </summary>
    public class XMoveEffects : MonoBehaviour
    {
        private const int StreakCount = 7;
        private const float StreakRadius = 0.42f;
        private const float StreakSpin = 160f;          // degrees per second around the player
        private const float StreakAlpha = 0.55f;

        private const int GhostCount = 8;
        private const float GhostTime = 0.28f;
        private const float GhostGap = 0.045f;
        private const float GhostAlpha = 0.05f;        // the parts of a model lie on top of each other and add up

        private const int RingCount = 4;
        private const float BodyHeight = 0.3f;

        private static readonly Color Blue = new Color(0.25f, 0.5f, 1f);
        private static readonly Color Gold = new Color(1f, 0.75f, 0.2f);
        private static readonly Color Orange = new Color(1f, 0.42f, 0.1f);

        private class Ghost
        {
            public GameObject Root;
            public readonly List<Mesh> Meshes = new List<Mesh>();
            public readonly List<MeshRenderer> Renderers = new List<MeshRenderer>();
            public float StartTime = -10f;
        }

        private class Ring
        {
            public MeshRenderer Renderer;
            public float StartTime = -10f;
            public float Size;
            public float Time;
            public Color Color;
        }

        private PlayerBase _player;
        private Transform _streakRoot;
        private readonly List<TrailRenderer> _streaks = new List<TrailRenderer>();
        private readonly List<Ghost> _ghosts = new List<Ghost>();
        private readonly List<Ring> _rings = new List<Ring>();
        private Light _light;
        private MaterialPropertyBlock _block;

        private bool _wasBoosting;
        private float _streakPower;
        private float _nextGhost;
        private int _ghostIndex;
        private int _ringIndex;

        private static Texture2D _ringTexture;
        private static Texture2D _streakTexture;

        public static XMoveEffects Of(PlayerBase player)
        {
            XMoveEffects effects = player.GetComponent<XMoveEffects>();
            return effects != null ? effects : player.gameObject.AddComponent<XMoveEffects>();
        }

        private Color MoveColor
        {
            get
            {
                if (_player is Shadow) return Orange;
                if (XSpinDashEffects.Colors.TryGetValue(_player.GetType(), out Color own)) return own;
                bool isSuper = _player is SonicNew && _player.Get<bool>("IsSuper") || _player is SonicFast && _player.Get<bool>("IsSuper");
                return isSuper ? Gold : Blue;
            }
        }

        private void Awake()
        {
            _player = GetComponent<PlayerBase>();
            _block = new MaterialPropertyBlock();
            Shader shader = Shader.Find("Legacy Shaders/Particles/Additive") ??
                            Shader.Find("Legacy Shaders/Particles/Alpha Blended Premultiply");

            Material streakMaterial = new Material(shader) { mainTexture = StreakTexture };
            BuildStreaks(streakMaterial);
            Material ringMaterial = new Material(shader) { mainTexture = RingTexture };
            for (int i = 0; i < RingCount; i++) _rings.Add(BuildRing(ringMaterial));
            Material ghostMaterial = new Material(shader);
            for (int i = 0; i < GhostCount; i++) _ghosts.Add(BuildGhost(ghostMaterial));
            _materials.Add(streakMaterial); _materials.Add(ringMaterial); _materials.Add(ghostMaterial);

            _light = new GameObject("X_MoveLight").AddComponent<Light>();
            _light.transform.SetParent(transform, false);
            _light.transform.localPosition = new Vector3(0f, 0.1f, -1.1f);
            _light.type = LightType.Point;
            _light.range = 6f;
            _light.intensity = 0f;
        }

        private readonly List<Material> _materials = new List<Material>();

        private void OnDestroy()
        {
            foreach (Material material in _materials) if (material != null) Destroy(material);
            foreach (Ghost ghost in _ghosts)
            {
                foreach (Mesh mesh in ghost.Meshes) Destroy(mesh);
                if (ghost.Root != null) Destroy(ghost.Root);
            }
            foreach (Ring ring in _rings)
            {
                if (ring.Renderer != null) Destroy(ring.Renderer.gameObject);
            }
        }

        // ---- streaks of the boost

        private void BuildStreaks(Material material)
        {
            _streakRoot = new GameObject("X_BoostStreaks").transform;
            _streakRoot.SetParent(transform, false);
            _streakRoot.localPosition = new Vector3(0f, BodyHeight, 0f);
            for (int i = 0; i < StreakCount; i++)
            {
                GameObject holder = new GameObject("Streak");
                holder.transform.SetParent(_streakRoot, false);
                float radius = StreakRadius * (i % 2 == 0 ? 1f : 0.65f);
                holder.transform.localPosition = Quaternion.Euler(0f, 0f, i * 360f / StreakCount) * Vector3.up * radius;

                TrailRenderer streak = holder.AddComponent<TrailRenderer>();
                streak.time = i % 2 == 0 ? 0.2f : 0.13f;
                streak.minVertexDistance = 0.25f;
                streak.widthCurve = new AnimationCurve(new Keyframe(0f, 0.02f), new Keyframe(0.12f, 0.075f), new Keyframe(1f, 0f));
                streak.material = material;
                streak.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                streak.receiveShadows = false;
                streak.emitting = false;
                _streaks.Add(streak);
            }
        }

        private void UpdateStreaks(bool isOn)
        {
            _streakPower = Mathf.MoveTowards(_streakPower, isOn ? 1f : 0f, Time.deltaTime * 6f);
            _streakRoot.Rotate(0f, 0f, StreakSpin * Time.deltaTime, Space.Self);

            Color color = MoveColor;
            Color head = Color.Lerp(color, Color.white, 0.55f);
            foreach (TrailRenderer streak in _streaks)
            {
                if (isOn && !streak.emitting) streak.Clear();
                streak.emitting = isOn;
                streak.startColor = new Color(head.r, head.g, head.b, StreakAlpha * _streakPower);
                streak.endColor = new Color(color.r, color.g, color.b, 0f);
            }
        }

        // ---- rings

        private static Ring BuildRing(Material material)
        {
            GameObject holder = GameObject.CreatePrimitive(PrimitiveType.Quad);
            holder.name = "X_Ring";
            Destroy(holder.GetComponent<Collider>());
            MeshRenderer renderer = holder.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.enabled = false;
            return new Ring { Renderer = renderer };
        }

        /// <summary>
        /// A ring that opens quickly and fades. It stays where it was made.
        /// </summary>
        public void PlayRing(Vector3 position, Vector3 normal, float size, float time)
        {
            PlayRing(position, normal, size, time, MoveColor);
        }

        private void PlayRing(Vector3 position, Vector3 normal, float size, float time, Color color)
        {
            if (!XDebug.Instance.Extra_MoveEffects.Value) return;
            Ring ring = _rings[_ringIndex++ % _rings.Count];
            ring.StartTime = Time.time;
            ring.Size = size;
            ring.Time = time;
            ring.Color = color;
            ring.Renderer.transform.SetPositionAndRotation(position, Quaternion.LookRotation(normal));
        }

        private void UpdateRings()
        {
            foreach (Ring ring in _rings)
            {
                if (ring.Renderer == null) continue;
                float t = ring.Time > 0f ? (Time.time - ring.StartTime) / ring.Time : 1f;
                ring.Renderer.enabled = t < 1f;
                if (t >= 1f) continue;

                float open = 1f - (1f - t) * (1f - t) * (1f - t);
                ring.Renderer.transform.localScale = Vector3.one * Mathf.Lerp(0.3f, ring.Size, open);
                Tint(ring.Renderer, Color.Lerp(Color.Lerp(ring.Color, Color.white, 0.2f), ring.Color, t), 0.26f * (1f - t));
            }
        }

        // ---- afterimages of the dodge

        private static Ghost BuildGhost(Material material)
        {
            Ghost ghost = new Ghost { Root = new GameObject("X_Afterimage") };
            ghost.Root.SetActive(false);
            ghost.Root.AddComponent<MaterialHolder>().Material = material;
            return ghost;
        }

        private class MaterialHolder : MonoBehaviour
        {
            public Material Material;
        }

        private void LeaveGhost()
        {
            Ghost ghost = _ghosts[_ghostIndex++ % _ghosts.Count];
            if (ghost.Root == null) return;

            SkinnedMeshRenderer[] skins = GetComponentsInChildren<SkinnedMeshRenderer>()
                .Where(skin => skin.enabled && skin.sharedMesh != null && skin.sharedMesh.vertexCount > 100).ToArray();
            while (ghost.Meshes.Count < skins.Length)
            {
                GameObject part = new GameObject("Part");
                part.transform.SetParent(ghost.Root.transform, false);
                Mesh mesh = new Mesh();
                part.AddComponent<MeshFilter>().sharedMesh = mesh;
                MeshRenderer renderer = part.AddComponent<MeshRenderer>();
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                renderer.receiveShadows = false;
                ghost.Meshes.Add(mesh);
                ghost.Renderers.Add(renderer);
            }
            Material material = ghost.Root.GetComponent<MaterialHolder>().Material;
            for (int i = 0; i < ghost.Meshes.Count; i++)
            {
                ghost.Renderers[i].enabled = i < skins.Length;
                if (i >= skins.Length) continue;
                skins[i].BakeMesh(ghost.Meshes[i]);
                ghost.Meshes[i].colors32 = null;   // the models carry colours for the game's own shaders
                ghost.Renderers[i].transform.SetPositionAndRotation(skins[i].transform.position, skins[i].transform.rotation);
                ghost.Renderers[i].sharedMaterials = Enumerable.Repeat(material, ghost.Meshes[i].subMeshCount).ToArray();
            }
            ghost.StartTime = Time.time;
            ghost.Root.SetActive(true);
        }

        private void UpdateGhosts(bool isDodging)
        {
            if (isDodging && Time.time >= _nextGhost)
            {
                _nextGhost = Time.time + GhostGap;
                LeaveGhost();
            }

            Color color = MoveColor;
            color *= color;   // deeper, so it glows in its own colour instead of white
            foreach (Ghost ghost in _ghosts)
            {
                if (ghost.Root == null || !ghost.Root.activeSelf) continue;
                float t = (Time.time - ghost.StartTime) / GhostTime;
                if (t >= 1f)
                {
                    ghost.Root.SetActive(false);
                    continue;
                }
                foreach (MeshRenderer renderer in ghost.Renderers) Tint(renderer, color, GhostAlpha * (1f - t) * (1f - t));
            }
        }

        // ---- all together

        /// <summary>
        /// A ring under the feet that the player pushes off from, and a smaller one that follows.
        /// </summary>
        public void PlaySecondJump()
        {
            if (!XDebug.Instance.Extra_MoveEffects.Value) return;
            Vector3 feet = transform.position - Vector3.up * 0.2f;
            PlayRing(feet, Vector3.up, 3.2f, 0.4f);
            PlayRing(feet - Vector3.up * 0.15f, Vector3.up, 1.9f, 0.55f);
            _light.color = MoveColor;
            _light.intensity = 2.2f;
        }

        /// <summary>
        /// The shock of a stomp that goes on running or rolling, where the big whirl of the standing landing would be too much.
        /// </summary>
        public void PlayLanding(Vector3 point, Vector3 normal)
        {
            if (!XDebug.Instance.Extra_MoveEffects.Value) return;
            if (normal == Vector3.zero) normal = Vector3.up;
            PlayRing(point + normal * 0.06f, normal, 6.5f, 0.45f);
            PlayRing(point + normal * 0.1f, normal, 3.4f, 0.35f);
            _light.intensity = 2.2f;
        }

        private void LateUpdate()
        {
            XPlayerBase mod = XPlayerBase.XI;
            bool isMine = mod != null && mod.gameObject == gameObject && XDebug.Instance.Extra_MoveEffects.Value;
            bool isBoosting = isMine && mod.BoostState.IsBoosting;
            bool isDodging = isMine && mod.VDodge.IsVDodging;

            if (isBoosting && !_wasBoosting)
            {
                // It stands across the way, so the player breaks through it
                Vector3 forward = transform.forward;
                PlayRing(transform.position + transform.up * BodyHeight + forward * 1.6f, forward, 2.8f, 0.3f);
                PlayRing(transform.position + transform.up * BodyHeight + forward * 3.4f, forward, 1.9f, 0.4f);
                _light.intensity = 2.4f;
            }
            _wasBoosting = isBoosting;

            // Sonic's and Shadow's own spin dash has a trail already
            bool isRolling = isMine && mod.SpinDashState.Active && mod.SpinDashState.Rolling;
            UpdateStreaks(isBoosting || isRolling);
            UpdateGhosts(isDodging);
            UpdateRings();

            _light.color = MoveColor;
            _light.intensity = Mathf.Lerp(_light.intensity, isBoosting ? 0.9f : 0f, Time.deltaTime * 7f);
            _light.enabled = _light.intensity > 0.02f;
        }

        private void Tint(Renderer renderer, Color color, float alpha)
        {
            color.a = alpha;
            _block.SetColor("_TintColor", color);
            renderer.SetPropertyBlock(_block);
        }

        // ---- pictures, drawn by code

        private static Texture2D RingTexture
        {
            get
            {
                if (_ringTexture == null)
                {
                    _ringTexture = Draw(256, 256, (x, y) =>
                    {
                        float r = new Vector2(x - 0.5f, y - 0.5f).magnitude * 2f;
                        float edge = Mathf.Exp(-Mathf.Pow((r - 0.88f) / 0.05f, 2f));
                        float inside = r < 0.88f ? Mathf.Pow(r / 0.88f, 5f) * 0.35f : 0f;
                        return Mathf.Clamp01(edge + inside) * Mathf.Clamp01((1f - r) * 14f);
                    });
                }
                return _ringTexture;
            }
        }

        private static Texture2D StreakTexture
        {
            get
            {
                if (_streakTexture == null)
                {
                    _streakTexture = Draw(8, 32, (x, y) => Mathf.Pow(Mathf.Sin(Mathf.PI * y), 2f));
                }
                return _streakTexture;
            }
        }

        private static Texture2D Draw(int width, int height, System.Func<float, float, float> alpha)
        {
            Texture2D texture = new Texture2D(width, height, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp };
            Color[] pixels = new Color[width * height];
            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    pixels[y * width + x] = new Color(1f, 1f, 1f, alpha((x + 0.5f) / width, (y + 0.5f) / height));
                }
            }
            texture.SetPixels(pixels);
            texture.Apply(true);
            return texture;
        }
    }
}
