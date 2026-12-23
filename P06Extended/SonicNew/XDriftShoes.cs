namespace P06X
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using HarmonyLib;
    using UnityEngine;

    /// <summary>
    /// Drift shoes: while the drift move is on, Sonic's own shoe sole is recoloured and glows; nothing floats round the shoe.
    /// The red shoe, white strap and gold buckle stay as they are. The sole is its own part of the shoe mesh (the "cloth"
    /// material's second slot), so a copy of that material gets a painted copy of the shoe texture, made once:
    ///  Gold Runes (style 2): a polished gold sole with a bright top edge and engraved runes (mirror-symmetric ones, as the right
    ///    shoe is the left one mirrored) glowing amber, a warm glow on the whole wall, bronze tread, a small emerald on the buckle
    ///    (no dust: left behind in the world, it read as gold marks apart from the foot; the drift's scrape and sparks do that job);
    ///  Energy Sole (style 3): a blue sole with a glowing cyan top edge and line of light and a soft blue glow on the whole sole,
    ///    dark blue tread; short blue streaks and a ring of light on the floor while drifting.
    /// The glow is the sole again, skinned to the same bones and drawn additive on the effects layer (front faces only, behind a
    /// depth-only copy of the rest of the shoe, so it never shows through a shoe). Brighter while drifting. No lights.
    /// Menu: Drift Shoes (Moveset_DriftShoes: Off / Gold Runes / Energy Sole), only while the drift is on.
    /// Env P06X_SHOES=2/3 picks a style for tests.
    /// </summary>
    [DefaultExecutionOrder(20000)] // after the animation and the drift pose, so the pieces sit on the final feet
    public class XDriftShoes : MonoBehaviour
    {
        static void Note(string m) { try { System.IO.File.AppendAllText(System.IO.Path.Combine(XCommon.ModFilesPath, "drift_shoes.log"), DateTime.Now.ToString("HH:mm:ss ") + m + Environment.NewLine); } catch { } }

        [HarmonyPatch(typeof(SonicNew), "Start")]
        public class SonicNew_Start_Shoes
        {
            public static void Postfix(SonicNew __instance)
            {
                try { if (!__instance.GetComponent<XDriftShoes>()) __instance.gameObject.AddComponent<XDriftShoes>(); }
                catch (Exception e) { Note("" + e.Message); }
            }
        }

        class Foot
        {
            public Transform Bone, Toe; public GameObject Root;
            public ParticleSystem Dust; public TrailRenderer Trail; public Transform Ring; public Renderer RingR;
            public Renderer Gem; public Vector3 GemNormal; // bone-local: the gem faces out of the buckle
            public Vector3 Heel; // bone-local: the bottom of the heel
        }

        Foot[] feet; int built = -1, effectsLayer; float drift; // 0..1, eased
        // the sole glow's strength (the material's glow colour) standing and drifting; GlowScale is for tests
        public static float GlowIdle = 1.1f, GlowDrift = 2.2f, GlowScale = 1f, GlowAddIdle = .6f, GlowAddDrift = 1.5f, LitIdle = 1f, LitDrift = 1.2f;
        static Texture2D cachePaint, cacheGlow; static Mesh glowMesh, depthMesh; static int glowMeshSrc, depthMeshSrc; SkinnedMeshRenderer glowR, depthR;
        public static int GlowMode = 1; // tests: 0 no glow shell, 1 the glow shell (front faces only), 2 the same with the back faces
        static int cacheStyle = -1, cacheSrc;
        SkinnedMeshRenderer shoe; int soleSlot = -1; Material soleOrig, solePaint; Texture2D paintTex, glowTex; Color paintColor; bool hasGlow;
        static Texture2D soft, ring; static Shader add, blend;

        // the menu's "Drift Shoes" row: 0 Off, 1 Gold Runes (style 2), 2 Energy Sole (style 3); env P06X_SHOES=2/3 picks a style for tests
        static int Choice() { var x = XDebug.Instance; return x == null || x.Moveset_DriftShoes == null ? 1 : x.Moveset_DriftShoes.Value; }
        static bool On()
        {
            var x = XDebug.Instance; if (x == null || !x.Moveset_Drift.Value) return false;
            return !string.IsNullOrEmpty(Environment.GetEnvironmentVariable("P06X_SHOES")) || Choice() != 0;
        }

        static int CurrentStyle()
        {
            var e = Environment.GetEnvironmentVariable("P06X_SHOES"); int n;
            if (!string.IsNullOrEmpty(e) && int.TryParse(e, out n)) return Mathf.Clamp(n, 2, 3);
            return Choice() == 2 ? 3 : 2;
        }

        static Color Tint(int style) { return style == 2 ? new Color(1f, .78f, .3f) : new Color(.3f, .7f, 1f); }

        static void Textures()
        {
            if (add == null) add = Shader.Find("Legacy Shaders/Particles/Additive") ?? Shader.Find("Particles/Additive");
            if (blend == null) blend = Shader.Find("Legacy Shaders/Particles/Alpha Blended") ?? add;
            if (soft == null)
            {
                soft = new Texture2D(64, 64, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
                ring = new Texture2D(128, 128, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
                for (int y = 0; y < 64; y++) for (int x = 0; x < 64; x++) { float d = new Vector2(x - 31.5f, y - 31.5f).magnitude / 32f; float a = Mathf.Clamp01(1 - d); a *= a; soft.SetPixel(x, y, new Color(1, 1, 1, a)); }
                for (int y = 0; y < 128; y++) for (int x = 0; x < 128; x++) { float d = new Vector2(x - 63.5f, y - 63.5f).magnitude / 64f; float a = Mathf.Exp(-Mathf.Pow((d - .72f) / .07f, 2)); ring.SetPixel(x, y, new Color(1, 1, 1, Mathf.Clamp01(a))); }
                soft.Apply(); ring.Apply();
            }
        }

        // the glow shell's material: additive and drawn on the effects layer (no depth there), so only its faces toward the camera draw
        bool glowCull;
        Material GlowMat(Texture t)
        {
            var sh = Shader.Find("Particles/Standard Unlit");
            if (sh == null) { glowCull = false; return Mat(new Color(.5f, .5f, .5f, 1), t); }
            var m = new Material(sh) { mainTexture = t, renderQueue = 3600 }; glowCull = true;
            m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.One); m.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.One); m.SetFloat("_ZWrite", 0); m.SetFloat("_Cull", 2);
            m.SetColor("_Color", Color.white); return m;
        }
        Material Mat(Color c, Texture t, bool solid = false) { var m = new Material(solid ? blend : add) { mainTexture = t }; m.SetColor("_TintColor", c); m.renderQueue = 3600; /* after the shoe, whose own shader draws late */ return m; }

        // the particle shader multiplies by vertex colour, which a plain primitive has none of (it would draw nothing)
        static void White(GameObject g) { var mf = g.GetComponent<MeshFilter>(); if (!mf) return; var m = mf.mesh; m.colors = Enumerable.Repeat(Color.white, m.vertexCount).ToArray(); }

        void Build(int style)
        {
            Clear(); Textures();
            var anim = GetComponentInChildren<Animator>(); if (!anim) { Note("no animator"); return; }
            var hips = anim.transform.Find("Root/Reference/Hips"); if (!hips) { Note("no hips under " + anim.name); return; }
            var bones = hips.GetComponentsInChildren<Transform>(true);
            feet = new[] { "Left", "Right" }.Select(s => new Foot { Bone = bones.FirstOrDefault(b => b.name == s + "Foot"), Toe = bones.FirstOrDefault(b => b.name == s + "ToeBase") }).Where(f => f.Bone && f.Toe).ToArray();
            shoe = GetComponentsInChildren<SkinnedMeshRenderer>(true).FirstOrDefault(q => q.name == "sonic_normal_Root");
            var c = Tint(style);
            foreach (var f in feet) { f.Root = new GameObject("X_DriftShoe_" + f.Bone.name); f.Root.transform.SetParent(f.Bone, false); }
            { int lay = shoe ? shoe.gameObject.layer : gameObject.layer; var ec0 = Camera.allCameras.FirstOrDefault(cm => cm.name == "EffectsCamera"); if (ec0) for (int l = 0; l < 32; l++) if ((ec0.cullingMask & (1 << l)) != 0) { lay = l; break; } effectsLayer = lay; }
            try { Paint(style); } catch (Exception e) { Note("paint failed: " + e); }
            foreach (var f in feet)
            {
                if (style == 2 && f.GemNormal != Vector3.zero)
                {   // a small emerald set into the buckle's face
                    var g = GameObject.CreatePrimitive(PrimitiveType.Cube); g.name = "buckle gem"; Destroy(g.GetComponent<Collider>()); White(g);
                    g.transform.SetParent(f.Root.transform, false);
                    f.Gem = g.GetComponent<Renderer>(); f.Gem.sharedMaterial = Mat(new Color(.1f, .75f, .35f, 1f), null, true);
                    f.Gem.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; f.Gem.receiveShadows = false;
                }
                // while drifting: gold dust (2), blue streaks and a faint floor ring (3)
                var ps = new GameObject("shoe dust").AddComponent<ParticleSystem>(); ps.transform.SetParent(f.Root.transform, false); f.Dust = ps;
                var main = ps.main; main.simulationSpace = ParticleSystemSimulationSpace.World; main.startLifetime = new ParticleSystem.MinMaxCurve(.2f, style == 2 ? .5f : .3f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(.1f, style == 2 ? .7f : 1.5f); main.startSize = new ParticleSystem.MinMaxCurve(.025f, style == 2 ? .07f : .045f);
                main.gravityModifier = style == 2 ? -.05f : .5f; main.startColor = new ParticleSystem.MinMaxGradient(new Color(c.r, c.g, c.b, .7f), new Color(Mathf.Lerp(c.r, 1, .5f), Mathf.Lerp(c.g, 1, .5f), Mathf.Lerp(c.b, 1, .5f), .7f)); main.maxParticles = 80;
                var em = ps.emission; em.rateOverTime = 0; var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Sphere; sh.radius = .03f;
                var col = ps.colorOverLifetime; col.enabled = true; var gr = new Gradient(); gr.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) }, new[] { new GradientAlphaKey(1, 0), new GradientAlphaKey(0, 1) }); col.color = gr;
                ps.GetComponent<ParticleSystemRenderer>().sharedMaterial = Mat(c, soft);
                if (style == 3)
                {
                    var tr = new GameObject("shoe streak").AddComponent<TrailRenderer>(); tr.transform.SetParent(f.Root.transform, false); f.Trail = tr;
                    tr.time = .18f; tr.startWidth = .035f; tr.endWidth = 0; tr.minVertexDistance = .05f; tr.sharedMaterial = Mat(new Color(c.r, c.g, c.b, .6f), soft); tr.emitting = false;
                    tr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    var q = GameObject.CreatePrimitive(PrimitiveType.Quad); q.name = "floor ring"; Destroy(q.GetComponent<Collider>()); White(q); f.Ring = q.transform; f.RingR = q.GetComponent<Renderer>();
                    f.RingR.sharedMaterial = Mat(new Color(c.r, c.g, c.b, .5f), ring); f.RingR.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; f.RingR.enabled = false;
                }
            }
            // the effects camera's layer: the game paints Sonic back over the frame after the scene (its outline pass), which would hide
            // pieces drawn with him; that camera draws after it, with no depth, so the gem shows only while its face looks at the camera (Cull)
            int layer = shoe ? shoe.gameObject.layer : gameObject.layer;
            var ec = Camera.allCameras.FirstOrDefault(cm => cm.name == "EffectsCamera"); if (ec) for (int l = 0; l < 32; l++) if ((ec.cullingMask & (1 << l)) != 0) { layer = l; break; }
            effectsLayer = layer;
            foreach (var f in feet) { foreach (var t in f.Root.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = layer; if (f.Ring) f.Ring.gameObject.layer = layer; }
            built = style; Note("built style " + style + ", feet " + feet.Length + ", sole slot " + soleSlot + ", glow " + hasGlow);
        }

        // ---- the sole paint ----
        const int TexSize = 1024;

        // finds the sole (the shoe part lowest under the feet), paints a copy of its texture and swaps in a copy of its material
        void Paint(int style)
        {
            if (!shoe || !shoe.sharedMesh || feet.Length == 0) { Note("no shoe mesh"); return; }
            var baked = new Mesh(); shoe.BakeMesh(baked); var vs = baked.vertices; var ns = baked.normals; var uv = shoe.sharedMesh.uv;
            int subs = baked.subMeshCount; var mats = shoe.sharedMaterials;
            // per vertex: the foot it belongs to, depth under the foot bone (down = the bone's -X, as the drift pose uses) and how much its normal faces down
            int nv = vs.Length; var foot = new int[nv]; var depth = new float[nv]; var down = new float[nv]; var local = new Vector3[nv]; var nrm = new Vector3[nv];
            // which foot each vertex is skinned to (its strongest bone is the foot or under it), so crossed feet never mix
            var sb = shoe.bones; var boneFoot = new int[sb.Length];
            for (int j = 0; j < sb.Length; j++) { boneFoot[j] = -1; for (int k = 0; k < feet.Length; k++) if (sb[j] && sb[j].IsChildOf(feet[k].Bone)) boneFoot[j] = k; }
            var bw = shoe.sharedMesh.boneWeights;
            for (int i = 0; i < nv; i++)
            {
                var w = shoe.transform.TransformPoint(vs[i]); int best = -1;
                if (bw.Length == nv) { int bi = bw[i].boneIndex0; if (bi >= 0 && bi < boneFoot.Length) best = boneFoot[bi]; }
                else { float bd = .5f * .5f; for (int k = 0; k < feet.Length; k++) { float d = (w - feet[k].Bone.position).sqrMagnitude; if (d < bd) { bd = d; best = k; } } }
                foot[i] = best; if (best < 0) continue;
                local[i] = feet[best].Bone.InverseTransformPoint(w); depth[i] = -local[i].x;
                nrm[i] = feet[best].Bone.InverseTransformDirection(shoe.transform.TransformDirection(ns[i])).normalized; down[i] = -nrm[i].x;
            }
            // the sole is the sub mesh with the deepest mean depth near the feet
            float bestMean = float.MinValue; var tris = new int[subs][];
            for (int s = 0; s < subs; s++)
            {
                tris[s] = baked.GetTriangles(s); double sum = 0; int n = 0;
                foreach (int vi in tris[s]) if (foot[vi] >= 0) { sum += depth[vi]; n++; }
                if (n > 30 && sum / n > bestMean && mats.Length > s && mats[s] && mats[s].mainTexture) { bestMean = (float)(sum / n); soleSlot = s; }
            }
            if (soleSlot < 0) { Note("no sole found"); Destroy(baked); return; }
            // the sole's depth range per foot (its top edge to its bottom), the tread's centre in the texture, the heel
            var top = new float[feet.Length]; var bot = new float[feet.Length]; for (int k = 0; k < feet.Length; k++) { top[k] = float.MaxValue; bot[k] = float.MinValue; }
            Vector2 centre = Vector2.zero; int cn = 0;
            foreach (int vi in tris[soleSlot]) { int k = foot[vi]; if (k < 0) continue; top[k] = Mathf.Min(top[k], depth[vi]); bot[k] = Mathf.Max(bot[k], depth[vi]); if (down[vi] > .7f) { centre += uv[vi]; cn++; } }
            if (cn > 0) centre /= cn; else centre = new Vector2(.7f, .2f);
            for (int k = 0; k < feet.Length; k++)
            {
                var f = feet[k]; var fl = Vector3.ProjectOnPlane(f.Bone.InverseTransformPoint(f.Toe.position), Vector3.right).normalized;
                Vector3 heel = Vector3.zero; float hb = float.MaxValue;
                foreach (int vi in tris[soleSlot]) if (foot[vi] == k && down[vi] > .7f) { float fr = Vector3.Dot(local[vi], fl); if (fr < hb) { hb = fr; heel = local[vi]; } }
                f.Heel = heel;
                // the buckle: the sub mesh under the strap with no texture of its own (gold); the gem sits on its outer face
                for (int s = 0; s < subs; s++)
                {
                    if (s == soleSlot || mats.Length <= s || !mats[s] || mats[s].mainTexture) continue;
                    Vector3 cen = Vector3.zero, nsum = Vector3.zero; int m = 0;
                    foreach (int vi in tris[s]) if (foot[vi] == k) { cen += local[vi]; nsum += nrm[vi]; m++; }
                    if (m < 12) continue; cen /= m; var nav = nsum.normalized; float outmost = float.MinValue;
                    foreach (int vi in tris[s]) if (foot[vi] == k) outmost = Mathf.Max(outmost, Vector3.Dot(local[vi] - cen, nav));
                    f.GemNormal = nav;
                    gemAt[k] = cen + nav * (outmost * .55f); break;
                }
            }
            // the base texture, read back through the GPU (the game's textures are not readable)
            var src = mats[soleSlot].mainTexture; int N = TexSize;
            var sw = System.Diagnostics.Stopwatch.StartNew();
            if (cacheStyle == style && cacheSrc == src.GetInstanceID() && cachePaint && cacheGlow) { paintTex = cachePaint; glowTex = cacheGlow; goto Painted; }
            if (cachePaint) Destroy(cachePaint); if (cacheGlow) Destroy(cacheGlow); cachePaint = cacheGlow = null; cacheStyle = -1;
            {
            var rt = RenderTexture.GetTemporary(N, N, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB); var prev = RenderTexture.active;
            Graphics.Blit(src, rt); RenderTexture.active = rt;
            paintTex = new Texture2D(N, N, TextureFormat.RGBA32, true) { name = "X_DriftSole", wrapMode = TextureWrapMode.Clamp, anisoLevel = 4 };
            paintTex.ReadPixels(new Rect(0, 0, N, N), 0, 0); RenderTexture.active = prev; RenderTexture.ReleaseTemporary(rt);
            var src0 = paintTex.GetPixels32(); var px = (Color32[])src0.Clone(); var glow = new Color32[px.Length]; var pri = new byte[px.Length]; var cls = new byte[px.Length];
            var cpx = centre * N;
            var tr = tris[soleSlot];
            // only the sole's corner of the texture is visited
            int bx0 = N, by0 = N, bx1 = 0, by1 = 0;
            foreach (int vi in tr) if (foot[vi] >= 0) { var q = uv[vi] * N; bx0 = Mathf.Min(bx0, (int)q.x - 4); by0 = Mathf.Min(by0, (int)q.y - 4); bx1 = Mathf.Max(bx1, (int)q.x + 5); by1 = Mathf.Max(by1, (int)q.y + 5); }
            bx0 = Mathf.Clamp(bx0, 0, N - 1); by0 = Mathf.Clamp(by0, 0, N - 1); bx1 = Mathf.Clamp(bx1, 0, N - 1); by1 = Mathf.Clamp(by1, 0, N - 1);
            // 1: which texels belong to the sole's side wall (1) or its tread (2); a 2.5 texel margin keeps mip and filter seams painted
            for (int t = 0; t < tr.Length; t += 3)
            {
                int a = tr[t], b = tr[t + 1], c = tr[t + 2]; if (foot[a] < 0) continue;
                byte kind = (byte)((down[a] + down[b] + down[c]) / 3 > .7f ? 2 : 1);
                Vector2 pa = uv[a] * N, pb = uv[b] * N, pc = uv[c] * N;
                float area = (pb.x - pa.x) * (pc.y - pa.y) - (pb.y - pa.y) * (pc.x - pa.x); if (Mathf.Abs(area) < 1e-4f) continue;
                int x0 = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(pa.x, Mathf.Min(pb.x, pc.x)) - 3)), x1 = Mathf.Min(N - 1, Mathf.CeilToInt(Mathf.Max(pa.x, Mathf.Max(pb.x, pc.x)) + 3));
                int y0 = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(pa.y, Mathf.Min(pb.y, pc.y)) - 3)), y1 = Mathf.Min(N - 1, Mathf.CeilToInt(Mathf.Max(pa.y, Mathf.Max(pb.y, pc.y)) + 3));
                float la = (pc - pb).magnitude, lb = (pa - pc).magnitude, lc = (pb - pa).magnitude, aa = Mathf.Abs(area);
                for (int y = y0; y <= y1; y++) for (int x = x0; x <= x1; x++)
                    {
                        float qx = x + .5f, qy = y + .5f;
                        float wa = ((pb.x - qx) * (pc.y - qy) - (pb.y - qy) * (pc.x - qx)) / area, wb = ((pc.x - qx) * (pa.y - qy) - (pc.y - qy) * (pa.x - qx)) / area, wc = 1 - wa - wb;
                        float outside = -Mathf.Min(wa * aa / la, Mathf.Min(wb * aa / lb, wc * aa / lc)); if (outside > 2.5f) continue;
                        byte pr = (byte)(outside <= 0 ? 2 : 1); int i = y * N + x; if (pri[i] > pr || pri[i] == pr && cls[i] == 1) continue; pri[i] = pr; cls[i] = kind;
                    }
            }
            // 2: the wall's outer edge (its top, against the red shoe) and inner edge (its bottom, against the tread) round the sole, in the texture
            const int B = 256; var ro = new float[B]; var ri = new float[B];
            for (int y = by0; y <= by1; y++) for (int x = bx0; x <= bx1; x++)
                {
                    int i = y * N + x; if (pri[i] != 2) continue; float dx = x + .5f - cpx.x, dy = y + .5f - cpx.y, r = Mathf.Sqrt(dx * dx + dy * dy);
                    int bk = Mathf.FloorToInt((Mathf.Atan2(dy, dx) / (2 * Mathf.PI) + .5f) * B) % B; if (cls[i] == 1) ro[bk] = Mathf.Max(ro[bk], r); else ri[bk] = Mathf.Max(ri[bk], r);
                }
            Smooth(ro); Smooth(ri);
            // 3: paint by place across the wall (0 its top edge, 1 its bottom edge) and round it
            for (int y = by0; y <= by1; y++) for (int x = bx0; x <= bx1; x++)
                {
                    int i = y * N + x; if (cls[i] == 0) continue; float dx = x + .5f - cpx.x, dy = y + .5f - cpx.y, r = Mathf.Sqrt(dx * dx + dy * dy);
                    float ang = Mathf.Atan2(dy, dx) / (2 * Mathf.PI) + .5f; float fb = ang * B - .5f; int b0 = (Mathf.FloorToInt(fb) + B) % B, b1 = (b0 + 1) % B; float fr = fb - Mathf.Floor(fb);
                    float o = Mathf.Lerp(ro[b0], ro[b1], fr), n = Mathf.Lerp(ri[b0], ri[b1], fr);
                    float h = cls[i] == 2 ? 1 : Mathf.Clamp01((o - r) / Mathf.Max(1, o - n));
                    Color32 g; px[i] = Shade(style, cls[i] == 2, h, ang, src0[i], out g); glow[i] = g;
                }
            paintTex.SetPixels32(px);
            if (Environment.GetEnvironmentVariable("P06X_SHOES_DUMP") == "1") { paintTex.Apply(false, false); System.IO.File.WriteAllBytes(System.IO.Path.Combine(XCommon.ModFilesPath, "drift_sole_" + style + ".png"), paintTex.EncodeToPNG()); }
            paintTex.Apply(true, true);
            {
                glowTex = new Texture2D(N, N, TextureFormat.RGBA32, true) { name = "X_DriftSoleGlow", wrapMode = TextureWrapMode.Clamp };
                glowTex.SetPixels32(glow); glowTex.Apply(true, true);
            }
            cachePaint = paintTex; cacheGlow = glowTex; cacheStyle = style; cacheSrc = src.GetInstanceID();
            }
            Painted:
            solePaint = new Material(mats[soleSlot]) { name = "X_DriftSole_" + style }; solePaint.mainTexture = paintTex;
            hasGlow = glowTex && solePaint.HasProperty("_GlowColor");
            if (glowTex) solePaint.SetTexture("_GlowTex", glowTex);
            paintColor = Color.white; if (solePaint.HasProperty("_Color")) solePaint.SetColor("_Color", paintColor);
            soleOrig = mats[soleSlot]; mats[soleSlot] = solePaint; shoe.sharedMaterials = mats;
            for (int k = 0; k < feet.Length; k++) if (feet[k].GemNormal != Vector3.zero) Note("gem " + feet[k].Bone.name + " at " + gemAt[k].ToString("0.000") + " facing " + feet[k].GemNormal.ToString("0.00"));
            Note("sole slot " + soleSlot + " (" + soleOrig.name + ") painted in " + sw.ElapsedMilliseconds + " ms, depth " + top[0].ToString("0.000") + ".." + bot[0].ToString("0.000") + " tread centre " + centre.ToString("0.000"));
            // the glow: the sole again, skinned to the same bones, drawn additive with the glow mask over the painted sole
            try
            {
                if (!glowMesh || glowMeshSrc != shoe.sharedMesh.GetInstanceID())
                {
                    if (glowMesh) Destroy(glowMesh);
                    glowMesh = Instantiate(shoe.sharedMesh); glowMesh.name = "X_DriftSoleGlow"; glowMesh.subMeshCount = 1; glowMesh.SetTriangles(tris[soleSlot], 0);
                    glowMesh.colors = Enumerable.Repeat(Color.white, glowMesh.vertexCount).ToArray(); glowMeshSrc = shoe.sharedMesh.GetInstanceID();
                }
                var go = new GameObject("X_DriftSoleGlow"); go.transform.SetParent(shoe.transform.parent, false); go.transform.localPosition = shoe.transform.localPosition; go.transform.localRotation = shoe.transform.localRotation; go.transform.localScale = shoe.transform.localScale;
                glowR = go.AddComponent<SkinnedMeshRenderer>(); glowR.sharedMesh = glowMesh; glowR.bones = shoe.bones; glowR.rootBone = shoe.rootBone; glowR.localBounds = shoe.localBounds; glowR.updateWhenOffscreen = true;
                glowR.sharedMaterial = GlowMat(glowTex); glowR.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; glowR.receiveShadows = false; go.layer = effectsLayer;
            }
            catch (Exception e) { Note("glow mesh: " + e.Message); }
            try { BuildEchoes(tris[soleSlot], foot, local, shoe.sharedMesh.uv); } catch (Exception e) { Note("echoes: " + e.Message); }
            // the rest of the shoe, depth only, on the same layer just before the glow: so the far shoe's glow never shows through the near shoe
            try
            {
                if (glowR && glowCull)
                {
                    if (!depthMesh || depthMeshSrc != shoe.sharedMesh.GetInstanceID())
                    {
                        if (depthMesh) Destroy(depthMesh);
                        depthMesh = Instantiate(shoe.sharedMesh); depthMesh.name = "X_DriftShoeDepth"; depthMesh.SetTriangles(new int[0], soleSlot); depthMeshSrc = shoe.sharedMesh.GetInstanceID();
                    }
                    var go = new GameObject("X_DriftShoeDepth"); go.transform.SetParent(shoe.transform.parent, false); go.transform.localPosition = shoe.transform.localPosition; go.transform.localRotation = shoe.transform.localRotation; go.transform.localScale = shoe.transform.localScale;
                    depthR = go.AddComponent<SkinnedMeshRenderer>(); depthR.sharedMesh = depthMesh; depthR.bones = shoe.bones; depthR.rootBone = shoe.rootBone; depthR.localBounds = shoe.localBounds; depthR.updateWhenOffscreen = true;
                    var dm = new Material(Shader.Find("Particles/Standard Unlit")) { renderQueue = 2000 };
                    dm.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.Zero); dm.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.One); dm.SetFloat("_ZWrite", 1); dm.SetFloat("_Cull", 2);
                    depthR.sharedMaterials = Enumerable.Repeat(dm, depthMesh.subMeshCount).ToArray(); depthR.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; depthR.receiveShadows = false; go.layer = effectsLayer;
                }
            }
            catch (Exception e) { Note("depth mesh: " + e.Message); }
            // Sonic's body (sonic_Root: legs, arms, head; the shoes and cuffs are sonic_normal_Root above), depth only, on the same
            // layer, drawn after the game's own effects there (queue 3590) and before every piece of the drift shoes (the glow shell,
            // gem and dust at 3600, the Sole Echoes at 3660): so a leg, an arm or the chest in front hides the glow of a sole behind
            // it (author 23 Dec: the chain was drawn across the near leg; then "these effects cover Sonic, they should be behind him"),
            // while pieces in front of him still show. On only while drifting or while echoes are drawn, so standing, running, Sole
            // Echoes 0 outside a drift and Drift Shoes off cost nothing.
            try
            {
                if (glowR && glowCull)
                {
                    bodySrc = GetComponentsInChildren<SkinnedMeshRenderer>(true).FirstOrDefault(q => q.name == "sonic_Root");
                    if (bodySrc && bodySrc.sharedMesh)
                    {
                        var go = new GameObject("X_DriftBodyDepth"); go.transform.SetParent(bodySrc.transform.parent, false); go.transform.localPosition = bodySrc.transform.localPosition; go.transform.localRotation = bodySrc.transform.localRotation; go.transform.localScale = bodySrc.transform.localScale;
                        bodyDepthR = go.AddComponent<SkinnedMeshRenderer>(); bodyDepthR.sharedMesh = bodySrc.sharedMesh; bodyDepthR.bones = bodySrc.bones; bodyDepthR.rootBone = bodySrc.rootBone; bodyDepthR.localBounds = bodySrc.localBounds; bodyDepthR.updateWhenOffscreen = true;
                        var bm = new Material(Shader.Find("Particles/Standard Unlit")) { renderQueue = BodyDepthQueue };
                        bm.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.Zero); bm.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.One); bm.SetFloat("_ZWrite", 1); bm.SetFloat("_Cull", 2);
                        bodyDepthR.sharedMaterials = Enumerable.Repeat(bm, bodySrc.sharedMesh.subMeshCount).ToArray(); bodyDepthR.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; bodyDepthR.receiveShadows = false; go.layer = effectsLayer;
                        bodyDepthR.enabled = false;
                    }
                }
            }
            catch (Exception e) { Note("body depth: " + e.Message); }
            Destroy(baked);
        }
        Vector3[] gemAt = new Vector3[2];

        // fills the empty buckets from their neighbours, then softens them (a closed loop)
        static void Smooth(float[] v)
        {
            int n = v.Length; for (int pass = 0; pass < n; pass++) { bool gap = false; for (int i = 0; i < n; i++) if (v[i] <= 0) { float a = v[(i + n - 1) % n], b = v[(i + 1) % n]; if (a > 0 || b > 0) v[i] = a <= 0 ? b : b <= 0 ? a : (a + b) * .5f; else gap = true; } if (!gap) break; }
            var w = (float[])v.Clone(); for (int i = 0; i < n; i++) { float s = 0; for (int k = -3; k <= 3; k++) s += w[(i + k + n) % n]; v[i] = s / 7; }
        }
        static float Smooth(float a, float b, float x) { return Mathf.SmoothStep(0, 1, Mathf.InverseLerp(a, b, x)); }
        static Color32 C(Color c) { return (Color32)new Color(Mathf.Clamp01(c.r), Mathf.Clamp01(c.g), Mathf.Clamp01(c.b), 1); }

        // runes from the elder futhark, as line segments in a unit box (x right, y down): x0 y0 x1 y1 ...
        static readonly float[][] Runes =
        {   // only runes that read the same mirrored: the right shoe is the left one mirrored, on the same texture
            new[] { .2f, 0, .8f, 1, .8f, 0, .2f, 1 },                                            // gebo
            new[] { .5f, 0, .5f, 1, .5f, .45f, .15f, 0, .5f, .45f, .85f, 0 },                    // algiz
            new[] { .5f, 0, .5f, 1, .5f, 0, .15f, .35f, .5f, 0, .85f, .35f },                    // tiwaz
            new[] { .2f, 0, .2f, 1, .8f, 0, .8f, 1, .2f, 0, .8f, .5f, .8f, 0, .2f, .5f },         // mannaz
            new[] { .15f, 0, .15f, 1, .85f, 0, .85f, 1, .15f, 0, .85f, 1, .85f, 0, .15f, 1 },     // dagaz
            new[] { .5f, 0, .85f, .35f, .85f, .35f, .5f, .7f, .5f, .7f, .15f, .35f, .15f, .35f, .5f, 0, .32f, .52f, .12f, 1, .68f, .52f, .88f, 1 }, // othala
            new[] { .5f, 0, .85f, .5f, .85f, .5f, .5f, 1, .5f, 1, .15f, .5f, .15f, .5f, .5f, 0 }, // ingwaz
            new[] { .5f, 0, .5f, 1, .5f, .55f, .15f, 1, .5f, .55f, .85f, 1 },                    // calc
        };

        // how much of a rune covers a point (gx, gy in the rune's box; w, hgt its size and half the stroke width, all in metres)
        static float Rune(int id, float gx, float gy, float wm, float hm, float stroke)
        {
            var r = Runes[((id * 7) % Runes.Length + Runes.Length) % Runes.Length]; float best = float.MaxValue; var p = new Vector2(gx * wm, gy * hm);
            for (int i = 0; i + 3 < r.Length; i += 4)
            {
                var a = new Vector2(r[i] * wm, r[i + 1] * hm); var b = new Vector2(r[i + 2] * wm, r[i + 3] * hm); var ab = b - a;
                float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / Mathf.Max(1e-9f, ab.sqrMagnitude)); best = Mathf.Min(best, (p - (a + ab * t)).magnitude);
            }
            return 1 - Smooth(stroke - .0006f, stroke + .0006f, best);
        }

        static readonly bool HDebug = Environment.GetEnvironmentVariable("P06X_SHOES_HDEBUG") == "1";
        static Color32 Shade(int style, bool tread, float h, float ang, Color32 basePx, out Color32 glow)
        {
            float lum = (basePx.r + basePx.g + basePx.b) / (3f * 255f); float detail = Mathf.Lerp(.7f, 1.12f, Mathf.InverseLerp(.35f, .92f, lum)); // keeps the tread pattern and the soft shading
            Color c, g = Color.black;
            if (HDebug) { glow = new Color32(0, 0, 0, 255); return tread ? new Color32(40, 40, 40, 255) : C(Color.HSVToRGB(Mathf.Floor(h * 10) / 10f * .8f, 1, 1)); }
            // h: 0 at the sole wall's top edge (against the red shoe), 1 at its bottom edge (against the tread)
            if (style == 2)
            {
                if (tread) { c = new Color(.56f, .39f, .12f) * detail; g = new Color(.07f, .04f, .01f); }
                else
                {
                    var gold = new Color(1f, .72f, .2f); var deep = new Color(.62f, .38f, .08f); var hi = new Color(1f, .93f, .62f);
                    c = Color.Lerp(hi, gold, Smooth(.14f, .26f, h)); c = Color.Lerp(c, deep, Smooth(.8f, 1f, h)); c *= Mathf.Lerp(.92f, 1.04f, detail - .7f);
                    g = new Color(.3f, .18f, .04f) * (1 - .4f * h) + new Color(.75f, .5f, .14f) * (1 - Smooth(.14f, .28f, h)); // a warm halo on the whole wall, brightest along the top edge
                    // a thin engraved line under the bright top band, and runes along the side that glow amber
                    float groove = Mathf.Exp(-Mathf.Pow((h - .3f) / .018f, 2)); c = Color.Lerp(c, new Color(.45f, .26f, .05f), groove * .85f);
                    const int K = 24; float u = ang * K; int id = Mathf.FloorToInt(u); float fu = u - id;
                    const float lo = .37f, hiH = .78f, runeW = .5f; // the rune's box: its share of the cell's width, and the band it stands in
                    if (h > lo - .03f && h < hiH + .03f && Mathf.Abs(fu - .5f) < runeW * .5f + .08f)
                    {
                        float a = Rune(id, (fu - .5f) / runeW + .5f, (h - lo) / (hiH - lo), .015f, .02f, .0014f);
                        c = Color.Lerp(c, new Color(.36f, .17f, .02f), a); g = Color.Lerp(g, new Color(1f, .62f, .16f), a);
                    }
                }
            }
            else
            {
                if (tread) { c = new Color(.05f, .13f, .38f) * detail; g = new Color(.03f, .09f, .26f); }
                else
                {
                    // glass-blue: a glowing cyan band along the top, a deep blue body with a thin line of light, darker underneath
                    c = Color.Lerp(new Color(.2f, .55f, 1f), new Color(.06f, .26f, .85f), Smooth(.15f, .5f, h)); c = Color.Lerp(c, new Color(.03f, .1f, .38f), Smooth(.7f, 1f, h));
                    c *= Mathf.Lerp(.92f, 1.04f, detail - .7f);
                    g = new Color(.12f, .36f, .85f) * (1 - h * .5f); // the whole sole glows softly
                    float band = Mathf.Exp(-Mathf.Pow((h - .2f) / .05f, 2)), line = Mathf.Exp(-Mathf.Pow((h - .52f) / .03f, 2));
                    var cy = new Color(.72f, .96f, 1f);
                    c = Color.Lerp(c, cy, Mathf.Max(band, line * .85f)); g += new Color(.55f, .95f, 1f) * Mathf.Max(band, line);
                }
            }
            // the original white rims stay: the top line against the red shoe and the bottom edge, so the shoe keeps Sonic's outline;
            // the colour and the glow sit only between them
            if (!tread) { float w = Smooth(.07f, .13f, h) * (1 - Smooth(.84f, .9f, h)); c = Color.Lerp(basePx, c, w); g *= w; }
            glow = C(g); return C(c);
        }

        void Clear()
        {
            if (feet != null) foreach (var f in feet) { if (f.Root) Destroy(f.Root); if (f.Ring) Destroy(f.Ring.gameObject); }
            if (shoe && soleSlot >= 0 && solePaint)
            {
                var mats = shoe.sharedMaterials; if (mats.Length > soleSlot && mats[soleSlot] == solePaint) { mats[soleSlot] = soleOrig; shoe.sharedMaterials = mats; }
            }
            if (glowR) { Destroy(glowR.sharedMaterial); Destroy(glowR.gameObject); } glowR = null;
            if (echoMesh != null) foreach (var m in echoMesh) if (m) Destroy(m); echoMesh = null; if (echoMat) Destroy(echoMat); echoMat = null; echoLogged = false;
            if (depthR) { Destroy(depthR.sharedMaterial); Destroy(depthR.gameObject); } depthR = null;
            if (bodyDepthR) { Destroy(bodyDepthR.sharedMaterial); Destroy(bodyDepthR.gameObject); } bodyDepthR = null; bodySrc = null;
            if (solePaint) Destroy(solePaint); // the painted textures stay cached for the next Sonic (one style at a time)
            solePaint = null; paintTex = glowTex = null; soleSlot = -1; feet = null; built = -1;
        }

        void OnDestroy() { Clear(); }

        // placed just before the cameras draw: the feet get their last adjustment (the drift pose, the ground fit) after LateUpdate
        void OnEnable() { Camera.onPreCull += PreCull; }
        // the sole is painted on Sonic's first frame (the end of the level load), not on the first frame of play
        void Start() { try { Tick(); lastFrame = Time.frameCount; } catch (Exception e) { Note("start: " + e.Message); } }
        void OnDisable() { Camera.onPreCull -= PreCull; }
        int lastFrame = -1;
        void PreCull(Camera cam)
        {
            if (this == null) return;
            if (feet != null && cam && cam.name == "EffectsCamera") { try { Cull(cam.transform.position); } catch (Exception e) { if (!failed) { failed = true; Note("error: " + e); } } return; }
            if (Time.frameCount == lastFrame) return; lastFrame = Time.frameCount;
            try { Tick(); } catch (Exception e) { if (!failed) { failed = true; Note("error: " + e); } }
        }
        bool failed;
        void Cull(Vector3 eye)
        {
            for (int k = 0; k < feet.Length; k++)
            {
                var f = feet[k]; if (!f.Gem || !f.Root) continue;
                var e = f.Root.transform.InverseTransformPoint(eye); f.Gem.enabled = Vector3.Dot(f.GemNormal, (e - gemAt[k]).normalized) > .1f;
            }
        }
        // The glow shell, gem, dust, streak and floor ring are drawn by the effects camera, which has no depth from the world: a wall
        // between the camera and Sonic would not hide them. So they fade out (in 0.08 s) while both feet are behind world collision
        // seen from the camera. Code switch Moveset_DriftShoesHideBehindWalls (off by default and when missing).
        float seenK = 1; int seenMask;
        float Seen()
        {
            var sw = XDebug.Instance?.Moveset_DriftShoesHideBehindWalls; bool on = sw != null && sw.Value;
            float want = 1;
            var cam = Camera.main;
            if (on && cam && feet != null && feet.Length > 0)
            {
                if (seenMask == 0) { var pb = GetComponent<PlayerBase>(); seenMask = pb ? P06X.Helpers.ReflectionExtensions.GetPropValue<LayerMask>(pb, "Collision_Mask").value : ~0; } int mask = seenMask;
                Vector3 eye = cam.transform.position; bool any = false;
                foreach (var f in feet)
                {
                    if (!f.Bone) continue; var to = f.Bone.position - eye; float d = to.magnitude; if (d < .05f) { any = true; break; }
                    if (!Physics.Raycast(eye, to / d, d - .25f, mask, QueryTriggerInteraction.Ignore)) { any = true; break; }
                }
                want = any ? 1 : 0;
            }
            seenK = Mathf.MoveTowards(seenK, want, Time.deltaTime / .08f);
            return seenK;
        }
        // ---- Sole Echoes (F12 "Sole Echoes" under Drift Shoes, Moveset_DriftShoeEchoes: Off / 1 / 2 / 4 / 6) ----
        // The glow shell (the outline) is skinned on the shoe's own bones and drawn by the effects camera. Until 23 Dec that camera
        // did not get the drift/boost FOV kick, so the outline sat a little outward from the screen centre, which read as the outline
        // trailing behind the shoe (author: "it shouldn't happen"); XSonicNew.SetCameraFov now kicks the effects camera too, so the
        // outline sits on the sole. The echoes: copy i is the sole where the foot was EchoSpacing() * i metres ago along his path
        // (its recorded pose then, blended between frames, so the copies follow the legs), each fainter and 4% smaller: a tight fan
        // close behind the shoe whose length does not depend on speed or frame rate. If the two cameras still differ (a mod, a
        // setting), copy i is also mapped i times by the screen mapping between them (scale and roll about the screen centre).
        // The copies are rigid per foot (the sole in its foot bone's space, from the build pose) and drawn with Graphics.DrawMesh on
        // the effects layer: no skinning, no per-frame allocations, nothing at all while the echoes, the shoes or the drift are off.
        Mesh[] echoMesh; Vector3[] echoCentre; Material echoMat; MaterialPropertyBlock echoProps; Camera effCam, mainCam; Rigidbody body; bool echoLogged, echoDrawn;
        SkinnedMeshRenderer bodyDepthR, bodySrc; // the body's depth for every piece of the shoes, on only while drifting or drawing echoes
        public static int BodyDepthQueue = 3590; public static bool BodyDepthOnlyEchoes; // tests: BodyDepthOnlyEchoes = the RC3k rule
        public static float EchoShrink = .04f, EchoMaxBack = .15f;
        // F12 "Sole Echo Spacing" (Moveset_DriftShoeEchoSpacing): the distance between copies, the same at any speed and frame rate
        // (author 23 Dec: "echo copies may stay behind slightly"; a fixed time delay stretched six copies to metres at 50 m/s)
        static readonly float[] EchoGap = { .07f, .12f, .2f };
        static float EchoSpacing() { var v = XDebug.Instance?.Moveset_DriftShoeEchoSpacing; int i = v == null ? 0 : Mathf.Clamp(v.Value, 0, EchoGap.Length - 1); return EchoGap[i]; }
        // for the bots: the last drawn tail (first copy to last, metres) and how far the outline sits from the sole on screen (pixels)
        public static float LastTail, LastOutlinePx;
        const int EchoHist = 40; Matrix4x4[][] echoPose; float[] echoPoseT; int echoPoseHead, echoPoseN;
        void RecordEchoPoses()
        {
            if (echoPose == null || echoPose.Length != feet.Length) { echoPose = new Matrix4x4[feet.Length][]; for (int k = 0; k < feet.Length; k++) echoPose[k] = new Matrix4x4[EchoHist]; echoPoseT = new float[EchoHist]; echoPoseN = 0; }
            echoPoseHead = (echoPoseHead + 1) % EchoHist; echoPoseT[echoPoseHead] = Time.time; echoPoseN = Mathf.Min(echoPoseN + 1, EchoHist);
            for (int k = 0; k < feet.Length; k++) echoPose[k][echoPoseHead] = feet[k].Bone ? feet[k].Bone.localToWorldMatrix : Matrix4x4.identity;
        }
        // foot k's pose "back" seconds ago, blended between the two recorded frames around it (false: no frame that old yet)
        bool EchoPose(int k, float back, out Matrix4x4 m)
        {
            m = Matrix4x4.identity; float want = Time.time - back;
            for (int j = 0; j + 1 < echoPoseN; j++)
            {
                int a = (echoPoseHead - j + EchoHist) % EchoHist, b = (a - 1 + EchoHist) % EchoHist;
                if (echoPoseT[b] > want) continue;
                float span = echoPoseT[a] - echoPoseT[b], u = span > 1e-5f ? Mathf.Clamp01((want - echoPoseT[b]) / span) : 1f;
                Matrix4x4 A = echoPose[k][b], B = echoPose[k][a];
                for (int e = 0; e < 16; e++) m[e] = Mathf.Lerp(A[e], B[e], u);
                return true;
            }
            return false;
        }
        static readonly int ColorId = Shader.PropertyToID("_Color"), TintId = Shader.PropertyToID("_TintColor");
        static int EchoCount()
        {
            var v = XDebug.Instance?.Moveset_DriftShoeEchoes; int c = v == null ? 4 : v.Value;
            return c <= 0 ? 0 : c == 1 ? 1 : c == 2 ? 2 : c == 3 ? 4 : 6;
        }
        void BuildEchoes(int[] soleTris, int[] foot, Vector3[] local, Vector2[] uv)
        {
            if (!glowR) return;
            echoMesh = new Mesh[feet.Length]; echoCentre = new Vector3[feet.Length];
            for (int k = 0; k < feet.Length; k++)
            {
                var map = new Dictionary<int, int>(); var vs = new List<Vector3>(); var us = new List<Vector2>(); var ts = new List<int>();
                for (int t = 0; t + 2 < soleTris.Length; t += 3)
                {
                    if (foot[soleTris[t]] != k || foot[soleTris[t + 1]] != k || foot[soleTris[t + 2]] != k) continue;
                    for (int q = 0; q < 3; q++)
                    {
                        int o = soleTris[t + q], n;
                        if (!map.TryGetValue(o, out n)) { n = vs.Count; map[o] = n; vs.Add(local[o]); us.Add(uv.Length == local.Length ? uv[o] : Vector2.zero); }
                        ts.Add(n);
                    }
                }
                if (vs.Count == 0) continue;
                var m = new Mesh { name = "X_DriftSoleEcho" }; m.SetVertices(vs); m.SetUVs(0, us); m.colors = Enumerable.Repeat(Color.white, vs.Count).ToArray(); m.SetTriangles(ts, 0); m.RecalculateBounds();
                echoMesh[k] = m; echoCentre[k] = m.bounds.center;
            }
            echoMat = new Material(glowR.sharedMaterial) { renderQueue = 3660 }; echoProps = new MaterialPropertyBlock(); // after the body's depth (BodyDepthQueue)
            effCam = Camera.allCameras.FirstOrDefault(cm => cm.name == "EffectsCamera"); var pb = GetComponent<PlayerBase>(); body = pb ? pb._Rigidbody : null;
            Note("echoes built: " + string.Join(", ", echoMesh.Select(m => m ? m.vertexCount + " verts" : "none").ToArray()) + ", effects camera " + (effCam ? "found" : "missing"));
        }
        void DrawEchoes(float seen)
        {
            echoDrawn = false; int n = EchoCount();
            if (drift > .05f && echoCentre != null && glowR && glowR.enabled && feet[0].Bone)
            {
                if (!mainCam || !mainCam.isActiveAndEnabled) mainCam = Camera.main;
                if (mainCam && effCam) { Vector3 c0 = feet[0].Bone.TransformPoint(echoCentre[0]); var a0 = mainCam.WorldToScreenPoint(c0); var b0 = effCam.WorldToScreenPoint(c0); a0.z = b0.z = 0; LastOutlinePx = (a0 - b0).magnitude; }
            }
            if (n == 0) LastTail = 0f;
            if (n == 0 || echoMesh == null || !echoMat || !glowR || !glowR.enabled || seen <= 0) { echoPoseN = 0; return; }
            RecordEchoPoses();
            if (drift < .05f) return;
            if (!mainCam || !mainCam.isActiveAndEnabled) mainCam = Camera.main;
            // the screen mapping from the main camera to the effects camera at the feet's depth, as a complex number z = scale * e^(i roll)
            float zr = 1, zi = 0; bool screen = false;
            if (mainCam && effCam && effCam.isActiveAndEnabled)
            {
                Vector3 c0 = feet[0].Bone ? feet[0].Bone.position : transform.position; float d = mainCam.WorldToViewportPoint(c0).z;
                if (d > .1f)
                {
                    var w = mainCam.ViewportToWorldPoint(new Vector3(.75f, .5f, d)); var e = effCam.WorldToViewportPoint(w);
                    float ux = .25f * mainCam.aspect, ex = (e.x - .5f) * effCam.aspect, ey = e.y - .5f;
                    zr = ex / ux; zi = ey / ux; float lam = Mathf.Sqrt(zr * zr + zi * zi);
                    screen = Mathf.Abs(lam - 1) > .004f || Mathf.Abs(zi) > .004f;
                    if (!echoLogged) { echoLogged = true; Note("echoes: main fov " + mainCam.fieldOfView.ToString("0.0") + ", effects fov " + effCam.fieldOfView.ToString("0.0") + ", main roll " + mainCam.transform.eulerAngles.z.ToString("0.0") + ", effects roll " + effCam.transform.eulerAngles.z.ToString("0.0") + ", screen scale " + lam.ToString("0.000") + ", turn " + (Mathf.Atan2(zi, zr) * Mathf.Rad2Deg).ToString("0.00") + " deg"); }
                }
            }
            float lamAll = Mathf.Sqrt(zr * zr + zi * zi), turn = Mathf.Atan2(zi, zr) * Mathf.Rad2Deg;
            Vector3 vel = body ? body.velocity : Vector3.zero; float sp = vel.magnitude;
            if (!screen && sp < 3f) return;
            float gap = EchoSpacing(); Vector3 first = Vector3.zero, lastC = Vector3.zero;
            Color baseC = glowR.sharedMaterial.GetColor(glowCull ? ColorId : TintId);
            for (int k = 0; k < feet.Length; k++)
            {
                var mesh = echoMesh[k]; if (!mesh || !feet[k].Bone) continue;
                Matrix4x4 bone = feet[k].Bone.localToWorldMatrix; Vector3 cl = echoCentre[k];
                // the ground under this foot: the copies are kept on it (their lowest point EchoLift over it, or higher if the
                // sole itself was higher then), so the screen mapping slides them along the floor instead of down into it
                Vector3 heel = feet[k].Bone.TransformPoint(feet[k].Heel); RaycastHit gh;
                bool onGround = Physics.Raycast(heel + Vector3.up * .3f, Vector3.down, out gh, 1.5f, ~LayerMask.GetMask("Player", "PlayerCollision"), QueryTriggerInteraction.Ignore);
                for (int i = 1; i <= n; i++)
                {
                    float lam = screen ? Mathf.Pow(lamAll, i) : 1, s = Mathf.Max(.2f, 1 - EchoShrink * i) / lam, a = drift * (1 - i / (float)(n + 1));
                    // copy i is the foot where it was gap * i metres ago along his path (its pose then, so the copies follow the legs)
                    Matrix4x4 then = bone; bool past = sp > 3f && EchoPose(k, Mathf.Min(gap * i / sp, EchoMaxBack), out then);
                    Matrix4x4 m = (past ? then : bone) * Matrix4x4.Translate(cl) * Matrix4x4.Scale(new Vector3(s, s, s)) * Matrix4x4.Translate(-cl);
                    float want = onGround ? Mathf.Max(LowestOver(mesh, m, gh), EchoLift) : 0f;
                    if (screen) m = effCam.cameraToWorldMatrix * Matrix4x4.TRS(Vector3.zero, Quaternion.Euler(0, 0, turn * i), new Vector3(lam, lam, 1)) * effCam.worldToCameraMatrix * m;
                    if (!past && sp > .1f) m = Matrix4x4.Translate(-vel / sp * gap * i) * m;
                    if (onGround) { float was = LowestOver(mesh, m, gh); m = Matrix4x4.Translate(gh.normal * (want - was)) * m; if (i == n && k == 0 && liftLogs < 3 && drift > .9f) { liftLogs++; Note("echoes on the ground: last copy (" + n + ") lowest point " + (was * 100).ToString("0.0") + " cm over the floor, now " + (want * 100).ToString("0.0") + " cm"); } }
                    echoProps.SetColor(glowCull ? ColorId : TintId, new Color(baseC.r * a, baseC.g * a, baseC.b * a, baseC.a));
                    Graphics.DrawMesh(mesh, m, echoMat, effectsLayer, null, 0, echoProps, false, false); echoDrawn = true;
                    if (k == 0) { var cc = m.MultiplyPoint3x4(cl); if (i == 1) first = cc; if (i == n) lastC = cc; }
                }
            }
            if (feet[0].Bone) LastTail = (lastC - feet[0].Bone.TransformPoint(echoCentre[0])).magnitude;
        }
        public static float EchoLift = .025f; int liftLogs;
        // the height of the mesh's lowest bounding-box corner over the ground plane at h (negative: under it)
        static float LowestOver(Mesh mesh, Matrix4x4 m, RaycastHit h)
        {
            Bounds b = mesh.bounds; Vector3 lo = b.min, hi = b.max; float best = float.MaxValue;
            for (int c = 0; c < 8; c++)
            {
                var p = m.MultiplyPoint3x4(new Vector3((c & 1) == 0 ? lo.x : hi.x, (c & 2) == 0 ? lo.y : hi.y, (c & 4) == 0 ? lo.z : hi.z));
                best = Mathf.Min(best, Vector3.Dot(p - h.point, h.normal));
            }
            return best;
        }
        int checkAt;
        void Tick()
        {
            bool on = On();
            if (!on) { if (built >= 0) Clear(); return; }
            int style = CurrentStyle(); if (style != built) Build(style); if (feet == null) return;
            // something else swapped the shoe's materials (a costume, a reload): paint again
            if (shoe && solePaint && Time.frameCount >= checkAt) { checkAt = Time.frameCount + 30; var m = shoe.sharedMaterials; if (m.Length <= soleSlot || m[soleSlot] != solePaint) { Build(style); if (feet == null) return; } }
            var x = XSonicNew.XInstance; bool drifting = x != null && x.Drift != null && x.Drift.Active;
            drift = Mathf.MoveTowards(drift, drifting ? 1 : 0, Time.deltaTime * (drifting ? 8 : 3));
            var c = Tint(style);
            float seen = Seen();
            // the painted glow mask times the material's glow colour: faint while standing, bright while drifting
            if (glowR)
            {
                glowR.enabled = GlowMode != 0 && seen > 0; if (depthR) depthR.enabled = GlowMode != 0; if (glowCull && glowR.sharedMaterial.HasProperty("_Cull")) glowR.sharedMaterial.SetFloat("_Cull", GlowMode == 2 ? 1 : 2);
                float k = Mathf.Lerp(GlowAddIdle, GlowAddDrift, drift) * GlowScale * (1 - .1f * drift + .1f * drift * Mathf.Sin(Time.time * 9)) * seen;
                glowR.sharedMaterial.SetColor(glowCull ? "_Color" : "_TintColor", glowCull ? new Color(k, k, k, 1) : new Color(k * .5f, k * .5f, k * .5f, 1));
            }
            DrawEchoes(seen);
            if (bodyDepthR) { bool want = bodySrc && bodySrc.enabled && (echoDrawn || !BodyDepthOnlyEchoes && drift > 0f && glowR && glowR.enabled); if (bodyDepthR.enabled != want) bodyDepthR.enabled = want; }
            // the painted sole itself a little over-bright (the shader takes colours over 1), more while drifting
            if (solePaint && solePaint.HasProperty("_Color")) { float l = Mathf.Lerp(LitIdle, LitDrift, drift); solePaint.SetColor("_Color", new Color(l, l, l, 1)); }
            if (solePaint && hasGlow) { float b = Mathf.Lerp(GlowIdle, GlowDrift, drift) * GlowScale * (1 - .12f * drift + .12f * drift * Mathf.Sin(Time.time * 9)); solePaint.SetColor("_GlowColor", new Color(b, b, b, 1)); }
            for (int k = 0; k < feet.Length; k++)
            {
                var f = feet[k]; if (!f.Bone || !f.Root) continue;
                if (f.Gem) { var t = f.Gem.transform; t.localPosition = gemAt[k]; t.localRotation = Quaternion.LookRotation(f.GemNormal, Vector3.right) * Quaternion.Euler(0, 0, 45); t.localScale = new Vector3(.013f, .013f, .005f); }
                var heelAt = f.Bone.TransformPoint(f.Heel);
                if (f.Gem) f.Gem.gameObject.SetActive(seen > .5f);
                if (f.Dust) { f.Dust.transform.position = heelAt; var em = f.Dust.emission; em.rateOverTime = drifting && seen > .5f && style == 3 ? 30 : 0; }
                if (f.Trail) { f.Trail.transform.position = heelAt; f.Trail.emitting = drift > .5f && seen > .5f; }
                if (f.Ring)
                {
                    RaycastHit h = default(RaycastHit); bool ground = drift > .05f && Physics.Raycast(heelAt + Vector3.up * .2f, Vector3.down, out h, 1.2f, ~LayerMask.GetMask("Player", "PlayerCollision"), QueryTriggerInteraction.Ignore);
                    f.RingR.enabled = ground && seen > .5f;
                    if (ground)
                    {
                        var fwd = Vector3.ProjectOnPlane(f.Toe.position - f.Bone.position, h.normal); if (fwd == Vector3.zero) fwd = transform.forward;
                        f.Ring.position = h.point + h.normal * .015f; f.Ring.rotation = Quaternion.LookRotation(-h.normal, fwd); float rs = .5f + .04f * Mathf.Sin(Time.time * 11); f.Ring.localScale = new Vector3(rs * .7f, rs, 1);
                        f.RingR.sharedMaterial.SetColor("_TintColor", new Color(c.r, c.g, c.b, .8f * drift));
                    }
                }
            }
        }
    }
}
