namespace P06X
{
    using HarmonyLib;
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Reflection;
    using UnityEngine;
    using Helpers;

    /// <summary>
    /// A spin dash for the characters that don't have one. It works like Sonic's: hold the button to charge, let go to roll.
    /// Sonic, Shadow and Metal Sonic keep their own; Mach Speed Sonic and the snowboard are always moving and don't get one.
    /// </summary>
    public partial class XPlayerBase : MonoBehaviour
    {
        public class SpinDash
        {
            // Sonic charges up to 1.8 times his running speed, so everyone gets the same share of their own
            public const float FullCharge = 1.8f;
            public const float StartCharge = 0.96f;
            public const float ChargeTime = 0.6f;
            public const float KeptSpeed = 0.6f;
            public const float MaxRoll = 2f;
            public const float MinRoll = 3f;
            public const float JumpDelay = 0.1f;

            public bool Active;
            public bool Rolling;
            public float StartTime;
            public float Charge;
            public float Speed;
            public float Turn;
        }

        public SpinDash SpinDashState = new SpinDash();
        private XSpinDashEffects _spinDashEffects;

        /// <summary>
        /// The button that this character has free on the ground, or null for characters without this spin dash.
        /// </summary>
        public static string GetSpinDashButton(PlayerBase player)
        {
            if (player is Tails || player is Knuckles || player is Rouge || player is Silver || player is Amy) return XInput.REWIRED_Y;
            if (player is Blaze || player is Omega) return XInput.REWIRED_RIGHT_TRIGGER;
            if (player is Princess) return XInput.REWIRED_X;
            return null;
        }

        private static bool IsSpinDashing(PlayerBase player)
        {
            return XI != null && I != null && I.I == player && XI.SpinDashState.Active;
        }

        // These two have no ball to roll into
        private static bool HasBall => !(I.I is Omega) && !(I.I is Princess);

        private float SpinDashMultiplier => XDebug.Instance.SM[XDebug.CustomSpeedMultiplier.LUASpeedType.Spindash].Value;

        private void HandleSpinDashInput()
        {
            string button = GetSpinDashButton(I.I);
            if (button == null || !CheckGameState()) return;

            if (!SpinDashState.Active)
            {
                if (XDebug.Instance.Moveset_SpinDash.Value && XInput.Controls.GetButtonDown(button) && I.I.GetState() == "Ground" &&
                    !I.Boo["LockControls"] && !I.Boo["IsSinking"] && I.I.IsGrounded() &&
                    !WaterSlideState.active && !VDodge.IsVDodging)
                {
                    I.I.StateMachine.ChangeState(StateSpinRoll);
                }
                return;
            }

            if (XInput.Controls.GetButtonDown(XInput.REWIRED_A) && Time.time - SpinDashState.StartTime > SpinDash.JumpDelay)
            {
                I.I.StateMachine.ChangeState(I.I.GetState("StateJump"));
            }
            else if (SpinDashState.Rolling)
            {
                if (XInput.Controls.GetButtonDown(button)) I.I.StateMachine.ChangeState(I.I.GetState("StateGround"));
            }
            else if (!XInput.Controls.GetButton(button))
            {
                SpinDashState.Rolling = true;
                SpinDashState.Speed = Mathf.Min(SpinDashState.Charge + SpinDashState.Speed * SpinDash.KeptSpeed,
                                                I.Flt["TopSpeed"] * SpinDash.MaxRoll * SpinDashMultiplier);
                _spinDashEffects.Shoot();
            }
        }

        public void StateSpinRollStart()
        {
            float top = I.Flt["TopSpeed"] * SpinDashMultiplier;
            SpinDashState.Active = true;
            SpinDashState.Rolling = false;
            SpinDashState.StartTime = Time.time;
            SpinDashState.Speed = I.Flt["CurSpeed"];
            SpinDashState.Charge = Mathf.Clamp(SpinDashState.Speed, top * SpinDash.StartCharge, top * SpinDash.FullCharge);
            SpinDashState.Turn = 0f;

            // Braking is a state on the ground that every character has and that allows no other moves
            I.I.SetState("Brake");
            if (_spinDashEffects == null) _spinDashEffects = XSpinDashEffects.Create(I.I);
            _spinDashEffects.Charge();
        }

        public void StateSpinRoll()
        {
            float step = Time.fixedDeltaTime;
            float top = I.Flt["TopSpeed"] * SpinDashMultiplier;
            Transform body = I.I.transform;
            Vector3 ground = I.RcH["RaycastHit"].normal;

            I.I.SetState("Brake");
            PlaySpinDashPose(step);
            body.rotation = Quaternion.FromToRotation(body.up, ground) * body.rotation;

            if (!SpinDashState.Rolling)
            {
                SpinDashState.Speed = Mathf.MoveTowards(SpinDashState.Speed, 0f, step * 75f);
                SpinDashState.Charge = Mathf.MoveTowards(SpinDashState.Charge, top * SpinDash.FullCharge,
                                                         top * (SpinDash.FullCharge - SpinDash.StartCharge) / SpinDash.ChargeTime * step);
            }
            else
            {
                // Faster downhill, slower uphill, as in Sonic's
                SpinDashState.Speed += (Vector3.Dot(Vector3.down * 0.4f, body.forward) - 0.05f) * 2f;
                SpinDashState.Speed = Mathf.Clamp(SpinDashState.Speed, 0f, top * SpinDash.MaxRoll);
            }

            // The game would pull the speed back to running speed, so the spin dash keeps its own
            I.Flt["CurSpeed"] = SpinDashState.Speed;
            I.I._Rigidbody.velocity = Vector3.ProjectOnPlane(body.forward, ground) * SpinDashState.Speed;
            I.I.PositionToPoint();
            I.I.AttackSphere(body.position, 1.1f, I.I._Rigidbody.velocity.normalized * 10f + I.I._Rigidbody.velocity, 1);

            if (!I.I.IsGrounded() || SpinDashState.Speed <= 9f && I.I.InvokeFunc<bool>("ShouldAlignOrFall", true))
            {
                I.I.StateMachine.ChangeState(I.I.GetState("StateAir"));
            }
            else if (SpinDashState.Rolling && (SpinDashState.Speed < SpinDash.MinRoll || I.Boo["FrontalCollision"]))
            {
                I.I.StateMachine.ChangeState(I.I.GetState("StateGround"));
            }
        }

        public void StateSpinRollEnd()
        {
            SpinDashState.Active = false;
            SpinDashState.Rolling = false;
            _spinDashEffects.Stop();
        }

        private void PlaySpinDashPose(float step)
        {
            Quaternion facing = Quaternion.LookRotation(I.Vec["ForwardMeshRotation"], I.Vec["UpMeshRotation"]);
            if (I.I is Omega)
            {
                // He turns around himself like a top
                SpinDashState.Turn += step * (SpinDashState.Rolling ? 1500f : 900f);
                facing *= Quaternion.Euler(0f, SpinDashState.Turn, 0f);
                I.I.PlayAnimation("Crouch", "On Crouch");
            }
            else if (I.I is Princess)
            {
                if (SpinDashState.Rolling) I.I.PlayAnimation("Sliding Attack", "On Sliding Attack");
                else I.I.PlayAnimation("Crouch", "On Crouch");
            }
            else
            {
                I.I.PlayAnimation("Jump Up", "On Jump");
            }
            I.Qua["GeneralMeshRotation"] = facing;
        }

        private static IEnumerable<MethodBase> GetCharacterMethods(string name)
        {
            return new[] { typeof(Tails), typeof(Knuckles), typeof(Rouge), typeof(Silver), typeof(Amy), typeof(Blaze), typeof(Omega), typeof(Princess) }
                .Select(type => (MethodBase)AccessTools.DeclaredMethod(type, name)).Where(method => method != null);
        }

        [HarmonyPatch]
        public class SpinDash_AttackLevel
        {
            public static IEnumerable<MethodBase> TargetMethods() => GetCharacterMethods("AttackLevel");

            public static void Postfix(PlayerBase __instance, ref int __result)
            {
                if (IsSpinDashing(__instance)) __result = Mathf.Max(__result, 1);
            }
        }

        /// <summary>
        /// The ball is a part of the jump animation, and the game only shows it in the air.
        /// </summary>
        [HarmonyPatch(typeof(PlayerBase), nameof(PlayerBase.UpdateAnimations))]
        public class SpinDash_UpdateAnimations
        {
            public static void Postfix(PlayerBase __instance)
            {
                if (IsSpinDashing(__instance) && HasBall) __instance.Animator.SetFloat("Jump Animation", 1f);
            }
        }
    }

    /// <summary>
    /// Sonic's own spin dash sounds and sparks, in the colour of the character.
    /// </summary>
    public class XSpinDashEffects : MonoBehaviour
    {
        private AudioSource _once;
        private AudioSource _loop;
        private AudioClip _start;
        private AudioClip _shoot;
        private readonly List<ParticleSystem> _charging = new List<ParticleSystem>();
        private readonly List<ParticleSystem> _rolling = new List<ParticleSystem>();

        internal static readonly Dictionary<Type, Color> Colors = new Dictionary<Type, Color>
        {
            { typeof(Tails), new Color(1f, 0.72f, 0.2f) },
            { typeof(Knuckles), new Color(1f, 0.25f, 0.2f) },
            { typeof(Rouge), new Color(1f, 0.45f, 0.8f) },
            { typeof(Silver), new Color(0.35f, 1f, 0.85f) },
            { typeof(Amy), new Color(1f, 0.5f, 0.7f) },
            { typeof(Blaze), new Color(1f, 0.45f, 0.12f) },
            { typeof(Omega), new Color(1f, 0.35f, 0.15f) },
            { typeof(Princess), new Color(0.75f, 0.9f, 1f) },
        };

        public static XSpinDashEffects Create(PlayerBase player)
        {
            XSpinDashEffects effects = player.gameObject.AddComponent<XSpinDashEffects>();
            AudioSource voice = player.Get<AudioSource>("Audio");
            effects._once = effects.AddSource(voice);
            effects._loop = effects.AddSource(voice);
            effects._loop.loop = true;

            GameObject prefab = Resources.Load<GameObject>("DefaultPrefabs/Player/sonic_new");
            SonicNew sonic = prefab != null ? prefab.GetComponentInChildren<SonicNew>(true) : null;
            SonicEffects sparks = prefab != null ? prefab.GetComponentInChildren<SonicEffects>(true) : null;
            if (sonic != null)
            {
                AudioSource[] sources = sonic.SpinDashSources;
                effects._start = sources.Length > 0 ? sources[0].clip : null;
                effects._loop.clip = sources.Length > 1 ? sources[1].clip : null;
                effects._shoot = sonic.SpinDashShoot;
            }
            if (sparks != null)
            {
                Color color = Colors.TryGetValue(player.GetType(), out Color own) ? own : Color.white;
                effects.Copy(sparks.spinDashParticles, sonic.transform, color, effects._charging);
                effects.Copy(sparks.spindashShootParticles, sonic.transform, color, effects._rolling);
            }
            effects.Emit(false, false);
            return effects;
        }

        private AudioSource AddSource(AudioSource like)
        {
            AudioSource source = gameObject.AddComponent<AudioSource>();
            source.playOnAwake = false;
            if (like != null)
            {
                source.outputAudioMixerGroup = like.outputAudioMixerGroup;
                source.volume = like.volume;
                source.spatialBlend = like.spatialBlend;
            }
            return source;
        }

        private void Copy(ParticleSystem[] originals, Transform root, Color color, List<ParticleSystem> copies)
        {
            foreach (ParticleSystem original in originals)
            {
                // Some are children of others and come along with them
                if (original == null || original.transform.GetComponentsInParent<ParticleSystem>(true).Any(p => p != original && originals.Contains(p))) continue;

                GameObject copy = Instantiate(original.gameObject, transform, false);
                copy.transform.localPosition = root.InverseTransformPoint(original.transform.position);
                copy.transform.localRotation = Quaternion.Inverse(root.rotation) * original.transform.rotation;
                copy.SetActive(true);
                foreach (ParticleSystem system in copy.GetComponentsInChildren<ParticleSystem>(true))
                {
                    Paint(system, color);
                    copies.Add(system);
                }
            }
        }

        private static void Paint(ParticleSystem system, Color color)
        {
            ParticleSystem.MainModule main = system.main;
            color.a = main.startColor.mode == ParticleSystemGradientMode.Color ? main.startColor.color.a : 1f;
            main.startColor = color;

            // The colours over time are blue and would turn a warm colour black, so only their fading is kept
            ParticleSystem.ColorOverLifetimeModule fade = system.colorOverLifetime;
            if (fade.enabled) fade.color = WithoutColor(fade.color);

            ParticleSystem.TrailModule trails = system.trails;
            if (!trails.enabled) return;
            trails.colorOverLifetime = WithoutColor(trails.colorOverLifetime);
            trails.colorOverTrail = WithoutColor(trails.colorOverTrail);
            trails.inheritParticleColor = true;
        }

        private static ParticleSystem.MinMaxGradient WithoutColor(ParticleSystem.MinMaxGradient old)
        {
            switch (old.mode)
            {
                case ParticleSystemGradientMode.Gradient: return WithoutColor(old.gradient);
                case ParticleSystemGradientMode.TwoGradients:
                    return new ParticleSystem.MinMaxGradient(WithoutColor(old.gradientMin), WithoutColor(old.gradientMax));
                case ParticleSystemGradientMode.Color: return new Color(1f, 1f, 1f, old.color.a);
                case ParticleSystemGradientMode.TwoColors:
                    return new ParticleSystem.MinMaxGradient(new Color(1f, 1f, 1f, old.colorMin.a), new Color(1f, 1f, 1f, old.colorMax.a));
                default: return old;
            }
        }

        private static Gradient WithoutColor(Gradient old)
        {
            Gradient gradient = new Gradient();
            gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) }, old.alphaKeys);
            return gradient;
        }

        private void Emit(bool charging, bool rolling)
        {
            foreach (ParticleSystem system in _charging) SetEmission(system, charging);
            foreach (ParticleSystem system in _rolling) SetEmission(system, rolling);
        }

        private static void SetEmission(ParticleSystem system, bool on)
        {
            ParticleSystem.EmissionModule emission = system.emission;
            emission.enabled = on;
            if (on && !system.isPlaying) system.Play(false);
        }

        public void Charge()
        {
            Emit(true, false);
            if (_start != null) _once.PlayOneShot(_start);
            if (_loop.clip != null) _loop.PlayDelayed(_start != null ? _start.length * 0.9f : 0f);
        }

        public void Shoot()
        {
            Emit(false, true);
            _once.Stop();
            _loop.Stop();
            if (_shoot != null) _once.PlayOneShot(_shoot);
        }

        public void Stop()
        {
            Emit(false, false);
            _loop.Stop();
        }
    }
}
