namespace P06X
{
    using UnityEngine;
    using Helpers;

    /// <summary>
    /// Sparks, ground streaks, light and sound of Sonic's drift. The colour shows the charge level.
    /// </summary>
    public class XDriftEffects : MonoBehaviour
    {
        private static readonly Color[] LevelColors =
        {
            new Color(0.75f, 0.9f, 1f),
            new Color(0.1f, 0.55f, 1f),
            new Color(1f, 0.5f, 0.05f),
            new Color(1f, 0.15f, 0.85f)
        };
        private static readonly float[] SparkRates = { 90f, 190f, 340f, 480f };

        private const float GroundOffset = -0.22f;
        private const float FootSpread = 0.16f;
        private const float SkidVolume = 0.45f;

        private SonicNew _sonic;
        private AudioSource _skidSource;
        private AudioSource _chargeSource;
        private ParticleSystem _sparks;
        private TrailRenderer[] _streaks;
        private Light _light;

        private bool _isDrifting;
        private int _level;
        private float _handSparks;
        private bool _isFollowingFeet;
        private Color _color;

        public static XDriftEffects Create(SonicNew sonic)
        {
            GameObject root = new GameObject("X_DriftFX");
            root.transform.SetParent(sonic.transform, false);
            root.transform.localPosition = new Vector3(0f, GroundOffset, 0f);

            XDriftEffects effects = root.AddComponent<XDriftEffects>();
            effects._sonic = sonic;
            effects.Build();
            return effects;
        }

        private void Build()
        {
            Shader shader = Shader.Find("Legacy Shaders/Particles/Additive") ??
                            Shader.Find("Legacy Shaders/Particles/Alpha Blended Premultiply");
            Texture2D texture = XSingleton<XFiles>.Instance.Particle;

            BuildSparks(new Material(shader) { mainTexture = texture });

            Material streakMaterial = new Material(shader);
            _streaks = new[] { BuildStreak(-1, streakMaterial), BuildStreak(1, streakMaterial) };

            _light = gameObject.AddComponent<Light>();
            _light.type = LightType.Point;
            _light.range = 5f;
            _light.intensity = 0f;
            _light.cullingMask = FloorOnly(_sonic);

            _skidSource = BuildSource(_sonic.BrakeSound, true);
            _chargeSource = BuildSource(null, false);
        }

        /// <summary>
        /// The light sits at his feet, so it lit him from below: orange over the chest, the muzzle and the arms (author 23 Dec:
        /// "these effects cover Sonic"). It lights the floor and everything else, but not the layers of his own meshes.
        /// TestLightOnBody puts the old light back for comparisons.
        /// </summary>
        public static bool TestLightOnBody;
        private static int FloorOnly(SonicNew sonic)
        {
            if (TestLightOnBody) return ~0;
            int mask = ~0;
            foreach (SkinnedMeshRenderer mesh in sonic.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                // the default layer is the world's too, so it can't be left out
                if (mesh.gameObject.layer != 0) mask &= ~(1 << mesh.gameObject.layer);
            }
            return mask;
        }

        private void BuildSparks(Material material)
        {
            GameObject holder = new GameObject("Sparks");
            holder.transform.SetParent(transform, false);
            _sparks = holder.AddComponent<ParticleSystem>();

            ParticleSystem.MainModule main = _sparks.main;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.15f, 0.45f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(4f, 12f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.15f);
            main.gravityModifier = 1.5f;
            main.maxParticles = 1000;

            ParticleSystem.EmissionModule emission = _sparks.emission;
            emission.rateOverTime = 0f;

            ParticleSystem.ShapeModule shape = _sparks.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 22f;
            shape.radius = 0.12f;

            ParticleSystem.SizeOverLifetimeModule size = _sparks.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0f));

            ParticleSystemRenderer renderer = holder.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Stretch;
            renderer.velocityScale = 0.04f;
            renderer.lengthScale = 2f;
            renderer.material = material;
        }

        private TrailRenderer BuildStreak(int side, Material material)
        {
            GameObject holder = new GameObject("Streak");
            holder.transform.SetParent(transform, false);
            holder.transform.localPosition = new Vector3(side * FootSpread, 0.02f, 0f);
            holder.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);

            TrailRenderer streak = holder.AddComponent<TrailRenderer>();
            streak.alignment = LineAlignment.TransformZ;
            streak.time = 0.55f;
            streak.minVertexDistance = 0.15f;
            streak.widthCurve = AnimationCurve.Linear(0f, 0.15f, 1f, 0f);
            streak.material = material;
            streak.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            streak.emitting = false;
            return streak;
        }

        private AudioSource BuildSource(AudioClip clip, bool loop)
        {
            AudioSource playerSource = _sonic.Get<AudioSource>("Audio");
            AudioSource source = gameObject.AddComponent<AudioSource>();
            source.outputAudioMixerGroup = playerSource.outputAudioMixerGroup;
            source.spatialBlend = playerSource.spatialBlend;
            source.clip = clip;
            source.loop = loop;
            source.playOnAwake = false;
            source.volume = loop ? 0f : playerSource.volume;
            return source;
        }

        public void StartDrift(int side)
        {
            _isDrifting = true;
            _isFollowingFeet = false;
            SetLevel(0);
            foreach (TrailRenderer streak in _streaks)
            {
                streak.Clear();
                streak.emitting = true;
            }
            _skidSource.Play();
            _sonic.Get<AudioSource>("Audio").PlayOneShot(_sonic.SlideSound, _chargeSource.volume * 0.6f);
            Swing(side);
        }

        public void UpdateDrift(int side, float speed, float charge)
        {
            // Sparks fly backwards and to the outside of the corner
            _sparks.transform.localRotation = Quaternion.Euler(-22f, 180f + side * 35f, 0f);

            ParticleSystem.EmissionModule emission = _sparks.emission;
            emission.rateOverTime = SparkRates[_level] * Mathf.Clamp(speed / 25f, 0.5f, 1.5f);

            _skidSource.pitch = 0.9f + Mathf.Clamp01(charge / 2.4f) * 0.35f;
        }

        /// <summary>
        /// Puts the skid marks under the shoes, and the sparks at the outside one.
        /// </summary>
        public void FollowFeet(Vector3 left, Vector3 right, int side)
        {
            Vector3 up = _sonic.transform.up * 0.02f;
            _streaks[0].transform.position = left + up;
            _streaks[1].transform.position = right + up;
            _sparks.transform.position = (side > 0 ? left : right) + up;

            if (_isFollowingFeet) return;
            _isFollowingFeet = true;
            foreach (TrailRenderer streak in _streaks) streak.Clear();
        }

        // Called on every frame, so the number of sparks depends on the frame time
        public void DragHand(Vector3 position)
        {
            _handSparks += Time.deltaTime * (30f + _level * 35f);
            while (_handSparks >= 1f)
            {
                _handSparks -= 1f;
                ParticleSystem.EmitParams spark = new ParticleSystem.EmitParams
                {
                    position = position,
                    velocity = -_sonic.transform.forward * Random.Range(2f, 6f) +
                               _sonic.transform.up * Random.Range(1f, 3.5f) + Random.insideUnitSphere,
                    startSize = Random.Range(0.02f, 0.06f)
                };
                _sparks.Emit(spark, 1);
            }
        }

        public void Swing(int side)
        {
            _sparks.Emit(25);
        }

        public void LevelUp(int level)
        {
            SetLevel(level);
            _sparks.Emit(50 + level * 25);
            _light.intensity = 6f;

            _chargeSource.pitch = 1f + (level - 1) * 0.2f;
            _chargeSource.PlayOneShot(_sonic.SpinDashChargeAdventure, 0.8f);
        }

        public void Burst(int level)
        {
            _sparks.Emit(60 * level);
            _light.intensity = 8f;

            _chargeSource.pitch = 0.9f + level * 0.1f;
            _chargeSource.PlayOneShot(_sonic.SpinDashShoot, 0.9f);
        }

        public void StopDrift()
        {
            _isDrifting = false;
            ParticleSystem.EmissionModule emission = _sparks.emission;
            emission.rateOverTime = 0f;
            foreach (TrailRenderer streak in _streaks) streak.emitting = false;
        }

        private void SetLevel(int level)
        {
            _level = level;
            _color = LevelColors[level];
            _light.color = _color;

            ParticleSystem.MainModule main = _sparks.main;
            main.startColor = new ParticleSystem.MinMaxGradient(_color, Color.Lerp(_color, Color.white, 0.6f));

            foreach (TrailRenderer streak in _streaks)
            {
                streak.startColor = _color;
                streak.endColor = new Color(_color.r, _color.g, _color.b, 0f);
            }
        }

        private void Update()
        {
            float light = _isDrifting ? 1.5f + _level * 0.5f + Random.Range(-0.4f, 0.4f) : 0f;
            _light.intensity = Mathf.Lerp(_light.intensity, light, Time.deltaTime * 8f);

            _skidSource.volume = Mathf.MoveTowards(_skidSource.volume, _isDrifting ? SkidVolume : 0f, Time.deltaTime * 4f);
            if (!_isDrifting && _skidSource.isPlaying && _skidSource.volume <= 0f) _skidSource.Stop();
        }
    }
}
