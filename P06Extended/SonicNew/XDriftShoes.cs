namespace P06X
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using HarmonyLib;
    using UnityEngine;

    /// <summary>
    /// Drift shoes: while the drift move is on, Sonic's classic shoes get a small upgrade that explains the grip-less,
    /// speed-keeping slide. The red shoe, white strap and gold buckle stay as they are; added on top:
    ///  2 "gold runes": gold rune dashes along both sides of each shoe, a gold gem at the buckle, gold dust off the heels while drifting;
    ///  3 "energy sole": a thicker see-through glowing blue sole, a ring of blue light on the floor under each shoe and
    ///    short blue streaks behind while drifting;
    ///  1 "teal": a thin teal strip round the sole edge and a teal gem, teal trail and sparks while drifting.
    /// Faint when idle, bright while drifting. Menu: Drift Shoes (Moveset_DriftShoes: Off / Gold Runes / Energy Sole), only while the drift is on.
    /// Env P06X_SHOES=1/2/3 picks a style for tests.
    /// </summary>
    [DefaultExecutionOrder(20000)] // after the animation and the drift pose, so the pieces sit on the final feet
    public class XDriftShoes : MonoBehaviour
    {
        public static bool Logged;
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
            public List<Renderer> Glow = new List<Renderer>();
            public ParticleSystem Dust; public TrailRenderer Trail; public Transform Ring; public Renderer RingR;
            // the shoe's own size, measured from the mesh in the foot's frame: depth (down), front, side; the buckle's centre
            public bool Measured; public float D0, D1, F0, F1, S0, S1; public Vector3 Buckle; public Vector3 Dl, Fl, Al;
            public List<Vector3> Pts = new List<Vector3>(); public Vector3[] Rim;
            public Dictionary<LineRenderer, Vector3[]> Arcs = new Dictionary<LineRenderer, Vector3[]>(); public Dictionary<Renderer, Vector3> Faces = new Dictionary<Renderer, Vector3>(); // drawn only on the side facing the camera // shoe vertices (depth, front, side); the sole's outline in the root's frame
        }

        Foot[] feet; int built = -1; float drift; // 0..1, eased
        static Texture2D soft, ring, band; static Shader add, blend;

        // the menu's "Drift Shoes" row: 0 Off, 1 Gold Runes (style 2), 2 Energy Sole (style 3); env P06X_SHOES=1/2/3 picks a style for tests
        static int Choice() { var x = XDebug.Instance; return x == null || x.Moveset_DriftShoes == null ? 1 : x.Moveset_DriftShoes.Value; }
        static bool On()
        {
            var x = XDebug.Instance; if (x == null || !x.Moveset_Drift.Value) return false;
            return !string.IsNullOrEmpty(Environment.GetEnvironmentVariable("P06X_SHOES")) || Choice() != 0;
        }

        static int CurrentStyle()
        {
            var e = Environment.GetEnvironmentVariable("P06X_SHOES"); int n;
            if (!string.IsNullOrEmpty(e) && int.TryParse(e, out n)) return Mathf.Clamp(n, 1, 3);
            return Choice() == 2 ? 3 : 2;
        }

        static Color Tint(int style) { return style == 2 ? new Color(1f, .78f, .25f) : style == 3 ? new Color(.25f, .62f, 1f) : new Color(.15f, 1f, .85f); }

        static void Textures()
        {
            if (add == null) add = Shader.Find("Legacy Shaders/Particles/Additive") ?? Shader.Find("Particles/Additive");
            if (blend == null) blend = Shader.Find("Legacy Shaders/Particles/Alpha Blended") ?? add;
            if (soft == null)
            {
                soft = new Texture2D(64, 64, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
                ring = new Texture2D(128, 128, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
                for (int y = 0; y < 64; y++) for (int x = 0; x < 64; x++) { float d = new Vector2(x - 31.5f, y - 31.5f).magnitude / 32f; float a = Mathf.Clamp01(1 - d); a *= a; soft.SetPixel(x, y, new Color(1, 1, 1, a)); }
                for (int y = 0; y < 128; y++) for (int x = 0; x < 128; x++) { float d = new Vector2(x - 63.5f, y - 63.5f).magnitude / 64f; float a = Mathf.Exp(-Mathf.Pow((d - .72f) / .09f, 2)) + .18f * Mathf.Clamp01(1 - d / .72f); ring.SetPixel(x, y, new Color(1, 1, 1, Mathf.Clamp01(a))); }
                band = new Texture2D(4, 32, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
                for (int y = 0; y < 32; y++) for (int x = 0; x < 4; x++) { float v = (y + .5f) / 32f; band.SetPixel(x, y, new Color(1, 1, 1, Mathf.Exp(-Mathf.Pow((v - .5f) / .26f, 2)))); }
                soft.Apply(); ring.Apply(); band.Apply();
            }
        }

        Material Mat(Color c, Texture t, bool solid = false) { var m = new Material(solid ? blend : add) { mainTexture = t }; m.SetColor("_TintColor", c); m.renderQueue = 3600; /* after the shoe, whose own shader draws late and would tint these red */ return m; }

        GameObject Piece(Foot f, string name, PrimitiveType type, Color c, Texture t, bool solid = false)
        {
            var g = GameObject.CreatePrimitive(type); g.name = name; var col = g.GetComponent<Collider>(); if (col) Destroy(col);
            White(g); g.transform.SetParent(f.Root.transform, false); var r = g.GetComponent<Renderer>(); r.sharedMaterial = Mat(c, t, solid);
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false; f.Glow.Add(r); return g;
        }

        static string Path(Transform t) { var s = t.name; while (t.parent) { t = t.parent; s = t.name + "/" + s; } return s; }
        // the particle shader multiplies by vertex colour, which a plain primitive has none of (it would draw nothing)
        static void White(GameObject g) { var mf = g.GetComponent<MeshFilter>(); if (!mf) return; var m = mf.mesh; m.colors = Enumerable.Repeat(Color.white, m.vertexCount).ToArray(); }
        void Dump()
        {
            if (Logged) return; Logged = true;
            foreach (var r in GetComponentsInChildren<Renderer>(true))
                Note("renderer " + r.name + " (" + r.GetType().Name + ") bounds " + r.bounds.min.ToString("0.000") + ".." + r.bounds.max.ToString("0.000") + " materials: " + string.Join(", ", r.sharedMaterials.Where(m => m).Select(m => m.name + "/" + (m.shader ? m.shader.name : "-") + "/" + (m.mainTexture ? m.mainTexture.name : "-")).ToArray()));
            foreach (var sm in GetComponentsInChildren<SkinnedMeshRenderer>(true).Where(q => q.name == "sonic_normal_Root"))
            {
                Note("shoe mesh root bone " + (sm.rootBone ? sm.rootBone.name + " " + sm.rootBone.position.ToString("0.000") : "-") + " enabled " + sm.enabled + " visible " + sm.isVisible);
                foreach (var b in sm.bones.Where(b => b && (b.name.Contains("Foot") || b.name.Contains("Toe")))) Note("  shoe bone " + b.name + " " + b.position.ToString("0.000") + " path " + Path(b) + " same as mine " + (feet != null && feet.Any(f => f.Bone == b || f.Toe == b)));
            }
            foreach (var an in GetComponentsInChildren<Animator>(true)) Note("animator " + an.name + " path " + Path(an.transform));
            if (feet != null) foreach (var f in feet) Note("foot " + f.Bone.name + " scale " + f.Bone.lossyScale + " toe " + (f.Toe ? (f.Toe.position - f.Bone.position).magnitude.ToString("0.000") : "-"));
        }

        void Build(int style)
        {
            Clear(); Textures();
            var anim = GetComponentInChildren<Animator>(); if (!anim) { Note("no animator"); return; }
            var hips = anim.transform.Find("Root/Reference/Hips"); if (!hips) { Note("no hips under " + anim.name); return; }
            var bones = hips.GetComponentsInChildren<Transform>(true);
            feet = new[] { "Left", "Right" }.Select(s => new Foot { Bone = bones.FirstOrDefault(b => b.name == s + "Foot"), Toe = bones.FirstOrDefault(b => b.name == s + "ToeBase") }).Where(f => f.Bone && f.Toe).ToArray();
            Measure();
            var c = Tint(style);
            foreach (var f in feet)
            {
                f.Root = new GameObject("X_DriftShoe_" + f.Bone.name);
                if (f.Rim == null) f.Rim = Ellipse(.09f, .19f);
                if (style == 3)
                {
                    Loop(f, "energy sole", .05f, .024f, .07f, new Color(.1f, .38f, 1f, .8f), true);
                    Loop(f, "rim low", .03f, .027f, .026f, new Color(.3f, .7f, 1f, 1f));
                    Loop(f, "rim high", .085f, .025f, .02f, new Color(.35f, .75f, 1f, 1f));
                }
                else if (style == 2)
                {
                    Loop(f, "band glow", .05f, .02f, .07f, new Color(1f, .7f, .2f, 1f));
                    Loop(f, "band", .05f, .021f, .018f, new Color(.55f, .43f, .12f, 1f), true);
                    // rune marks along both sides of the band: short strokes, some upright, some slanted
                    int n = f.Rim.Length, mark = 0;
                    foreach (int centre in new[] { 0, n / 2 })
                        for (int k = -4; k <= 4; k++)
                        {
                            int i = (centre + k + n) % n; var p = f.Rim[i]; var tan = (f.Rim[(i + 1) % n] - f.Rim[(i + n - 1) % n]).normalized;
                            var g = Piece(f, "glyph " + mark++, PrimitiveType.Cube, new Color(.56f, .45f, .14f, 1f), null, true);
                            g.transform.localPosition = Out(p, .016f, k % 2 == 0 ? .07f : .066f); f.Faces[g.GetComponent<Renderer>()] = new Vector3(p.x, 0, p.z).normalized;
                            g.transform.localRotation = Quaternion.LookRotation(tan, Vector3.up) * Quaternion.Euler(0, 0, 0) * Quaternion.AngleAxis(k % 3 == 0 ? 0 : k % 3 == 1 ? 30 : -30, Vector3.right);
                            g.transform.localScale = new Vector3(.005f, k % 2 == 0 ? .016f : .011f, .006f);
                        }
                    { var gem = Piece(f, "buckle gem", PrimitiveType.Cube, new Color(.08f, .6f, .2f, 1f), null, true); f.Faces[gem.GetComponent<Renderer>()] = Vector3.zero; }
                }
                else
                {
                    for (int side = -1; side <= 1; side += 2) Piece(f, "sole strip " + side, PrimitiveType.Cube, new Color(c.r, c.g, c.b, .9f), null);
                    Piece(f, "buckle gem", PrimitiveType.Cube, new Color(c.r, c.g, c.b, 1f), soft);
                }
                // while drifting: dust (2), streaks (3, 1), a ring of light on the floor (3)
                var ps = new GameObject("shoe dust").AddComponent<ParticleSystem>(); ps.transform.SetParent(f.Root.transform, false); f.Dust = ps;
                var main = ps.main; main.simulationSpace = ParticleSystemSimulationSpace.World; main.startLifetime = new ParticleSystem.MinMaxCurve(.25f, style == 2 ? .7f : .35f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(.2f, style == 2 ? 1.2f : 3f); main.startSize = new ParticleSystem.MinMaxCurve(style == 2 ? .05f : .03f, style == 2 ? .14f : .07f);
                main.gravityModifier = style == 2 ? -.05f : .8f; main.startColor = new ParticleSystem.MinMaxGradient(c, Color.Lerp(c, Color.white, .5f)); main.maxParticles = 200;
                var em = ps.emission; em.rateOverTime = 0; var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Sphere; sh.radius = .04f;
                var col = ps.colorOverLifetime; col.enabled = true; var gr = new Gradient(); gr.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) }, new[] { new GradientAlphaKey(1, 0), new GradientAlphaKey(0, 1) }); col.color = gr;
                ps.GetComponent<ParticleSystemRenderer>().sharedMaterial = Mat(c, soft);
                if (style != 2)
                {
                    var tr = new GameObject("shoe streak").AddComponent<TrailRenderer>(); tr.transform.SetParent(f.Root.transform, false); f.Trail = tr;
                    tr.time = style == 3 ? .22f : .22f; tr.startWidth = .06f; tr.endWidth = 0; tr.minVertexDistance = .05f; tr.sharedMaterial = Mat(c, soft); tr.emitting = false;
                    tr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                }
                if (style == 3)
                {
                    var q = GameObject.CreatePrimitive(PrimitiveType.Quad); q.name = "floor ring"; Destroy(q.GetComponent<Collider>()); White(q); f.Ring = q.transform; f.RingR = q.GetComponent<Renderer>();
                    f.RingR.sharedMaterial = Mat(new Color(c.r, c.g, c.b, .8f), ring); f.RingR.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; f.RingR.enabled = false;
                }
            }
            // the same layer as Sonic's own mesh, so every camera that draws him draws these
            var skin = GetComponentsInChildren<SkinnedMeshRenderer>(true).FirstOrDefault(q => q.name == "sonic_normal_Root" || q.name == "sonic_Root"); int layer = skin ? skin.gameObject.layer : gameObject.layer;
            // the effects camera's layer: the game paints Sonic back over the frame after the scene (its outline pass), which hid every piece
            // drawn with him; that camera draws after it, with no depth, so each piece shows only on the side facing the camera (Cull)
            var ec = Camera.allCameras.FirstOrDefault(cm => cm.name == "EffectsCamera"); if (ec) for (int l = 0; l < 32; l++) if ((ec.cullingMask & (1 << l)) != 0) { layer = l; break; }
            Note("pieces on layer " + layer + " " + LayerMask.LayerToName(layer));
            foreach (var f in feet) { foreach (var t in f.Root.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = layer; if (f.Ring) f.Ring.gameObject.layer = layer; }
            built = style; Note("built style " + style + ", feet " + feet.Length + ", rim " + (feet.Length > 0 && feet[0].Rim != null ? feet[0].Rim.Length : 0));
        }

        void Measure()
        {
            foreach (var f in feet)
            {
                f.Dl = -Vector3.right; var tl = f.Bone.InverseTransformPoint(f.Toe.position); f.Fl = Vector3.ProjectOnPlane(tl, f.Dl).normalized; f.Al = Vector3.Cross(f.Dl, f.Fl);
                f.D0 = f.F0 = f.S0 = float.MaxValue; f.D1 = f.F1 = f.S1 = float.MinValue;
            }
            var sm = GetComponentsInChildren<SkinnedMeshRenderer>(true).FirstOrDefault(q => q.name == "sonic_normal_Root");
            if (sm == null || sm.sharedMesh == null) { Note("no shoe mesh, using the bone guess"); return; }
            var baked = new Mesh(); sm.BakeMesh(baked); var vs = baked.vertices; var bk = new List<Vector3>[feet.Length];
            for (int i = 0; i < feet.Length; i++) bk[i] = new List<Vector3>();
            for (int sub = 0; sub < Mathf.Min(2, baked.subMeshCount); sub++)
                foreach (int vi in baked.GetTriangles(sub).Distinct())
                {
                    var w = sm.transform.TransformPoint(vs[vi]);
                    int best = 0; float bd = float.MaxValue; for (int i = 0; i < feet.Length; i++) { float d = (w - feet[i].Bone.position).sqrMagnitude; if (d < bd) { bd = d; best = i; } }
                    if (bd > .5f * .5f) continue;
                    var f = feet[best]; var lv = f.Bone.InverseTransformPoint(w);
                    float dd = Vector3.Dot(lv, f.Dl), ff = Vector3.Dot(lv, f.Fl), ss = Vector3.Dot(lv, f.Al);
                    f.D0 = Mathf.Min(f.D0, dd); f.D1 = Mathf.Max(f.D1, dd); f.F0 = Mathf.Min(f.F0, ff); f.F1 = Mathf.Max(f.F1, ff); f.S0 = Mathf.Min(f.S0, ss); f.S1 = Mathf.Max(f.S1, ss); f.Measured = true; f.Pts.Add(new Vector3(dd, ff, ss));
                    if (sub == 1) bk[best].Add(lv);
                }
            Destroy(baked);
            foreach (var f in feet) if (f.Measured) f.Rim = Outline(f);
            for (int i = 0; i < feet.Length; i++) { var f = feet[i]; if (bk[i].Count > 0) f.Buckle = bk[i].Aggregate(Vector3.zero, (a, b) => a + b) / bk[i].Count;
                Note("shoe " + f.Bone.name + " depth " + f.D0.ToString("0.000") + ".." + f.D1.ToString("0.000") + " front " + f.F0.ToString("0.000") + ".." + f.F1.ToString("0.000") + " side " + f.S0.ToString("0.000") + ".." + f.S1.ToString("0.000") + " buckle verts " + bk[i].Count); }
        }

        // the sole's outline: the furthest shoe vertex near the bottom in each of 32 directions, lightly smoothed, in the root's frame (x = -side, z = front, y up)
        static Vector3[] Outline(Foot f)
        {
            const int N = 32; var r = new float[N]; for (int i = 0; i < N; i++) r[i] = -1;
            float cS = (f.S0 + f.S1) * .5f, cF = (f.F0 + f.F1) * .5f, lim = f.D1 - .035f;
            foreach (var p in f.Pts)
            {
                if (p.x < lim) continue; float x = -(p.z - cS), z = p.y - cF;
                int b = Mathf.FloorToInt((Mathf.Atan2(z, x) / (2 * Mathf.PI) + 1) * N) % N; r[b] = Mathf.Max(r[b], new Vector2(x, z).magnitude);
            }
            for (int k = 0; k < N; k++) for (int i = 0; i < N; i++) if (r[i] < 0) { float a = r[(i + N - 1) % N], b = r[(i + 1) % N]; if (a >= 0 || b >= 0) r[i] = a < 0 ? b : b < 0 ? a : (a + b) * .5f; }
            var o = new Vector3[N];
            for (int i = 0; i < N; i++) { float sm = (r[(i + N - 1) % N] + 2 * r[i] + r[(i + 1) % N]) * .25f, ang = (i + .5f) / N * 2 * Mathf.PI; o[i] = new Vector3(Mathf.Cos(ang), 0, Mathf.Sin(ang)) * Mathf.Max(.03f, sm); }
            return o;
        }
        static Vector3[] Ellipse(float w, float l) { var o = new Vector3[32]; for (int i = 0; i < 32; i++) { float ang = (i + .5f) / 32 * 2 * Mathf.PI; o[i] = new Vector3(Mathf.Cos(ang) * w, 0, Mathf.Sin(ang) * l); } return o; }
        static Vector3 Out(Vector3 p, float grow, float y) { return p + p.normalized * grow + Vector3.up * y; }

        // a glowing loop round the sole (a soft band, so it reads as light, not as a wire)
        LineRenderer Loop(Foot f, string name, float y, float grow, float width, Color c, bool solid = false)
        {
            var g = new GameObject(name); g.transform.SetParent(f.Root.transform, false);
            var lr = g.AddComponent<LineRenderer>(); lr.useWorldSpace = false; lr.loop = true; lr.positionCount = f.Rim.Length;
            var pts = f.Rim.Select(p => Out(p, grow, y)).ToArray(); lr.SetPositions(pts); f.Arcs[lr] = pts; lr.startWidth = lr.endWidth = width; lr.numCornerVertices = 2;
            lr.startColor = lr.endColor = Color.white; lr.sharedMaterial = Mat(c, solid ? null : band, solid); lr.textureMode = LineTextureMode.Stretch;
            lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; lr.receiveShadows = false; f.Glow.Add(lr); return lr;
        }

        // the energy sole: the outline pushed out a little and given a thickness, see-through
        void Slab(Foot f, string name, float y0, float y1, float grow, Color c)
        {
            int n = f.Rim.Length; var v = new List<Vector3>(); var t = new List<int>();
            for (int i = 0; i < n; i++) { v.Add(Out(f.Rim[i], grow, y0)); v.Add(Out(f.Rim[i], grow, y1)); }
            for (int i = 0; i < n; i++) { int a = i * 2, b = ((i + 1) % n) * 2; t.AddRange(new[] { a, b, a + 1, b, b + 1, a + 1 }); }
            int c0 = v.Count; v.Add(Vector3.up * y0); v.Add(Vector3.up * y1);
            for (int i = 0; i < n; i++) { int a = i * 2, b = ((i + 1) % n) * 2; t.AddRange(new[] { c0, b, a, c0 + 1, a + 1, b + 1 }); }
            var m = new Mesh(); m.SetVertices(v); m.SetTriangles(t, 0); m.colors = Enumerable.Repeat(Color.white, v.Count).ToArray(); m.RecalculateBounds();
            var g = new GameObject(name); g.transform.SetParent(f.Root.transform, false); g.AddComponent<MeshFilter>().sharedMesh = m;
            var r = g.AddComponent<MeshRenderer>(); r.sharedMaterial = Mat(c, null, true); r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false; f.Glow.Add(r);
        }

        void Clear()
        {
            if (feet != null) foreach (var f in feet) { if (f.Root) Destroy(f.Root); if (f.Ring) Destroy(f.Ring.gameObject); }
            feet = null; built = -1;
        }

        void OnDestroy() { Clear(); }

        // placed just before the cameras draw: the feet get their last adjustment (the drift pose, the ground fit) after LateUpdate
        void OnEnable() { Camera.onPreCull += PreCull; }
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
            foreach (var f in feet)
            {
                if (!f.Root) continue; var e = f.Root.transform.InverseTransformPoint(eye);
                foreach (var kv in f.Arcs)
                {
                    var p = kv.Value; int n = p.Length; var vis = new bool[n];
                    for (int i = 0; i < n; i++) { var nr = new Vector3(p[i].x, 0, p[i].z).normalized; vis[i] = Vector3.Dot(nr, (e - p[i]).normalized) > -.08f; }
                    int start = -1; for (int i = 0; i < n; i++) if (vis[i] && !vis[(i + n - 1) % n]) { start = i; break; }
                    var lr = kv.Key;
                    if (start < 0) { bool all = vis[0]; lr.loop = all; lr.positionCount = all ? n : 0; if (all) lr.SetPositions(p); continue; }
                    var run = new List<Vector3>(); for (int k = 0; k < n && vis[(start + k) % n]; k++) run.Add(p[(start + k) % n]);
                    lr.loop = false; lr.positionCount = run.Count; lr.SetPositions(run.ToArray());
                }
                foreach (var kv in f.Faces) { if (!kv.Key) continue; var at = kv.Key.transform.localPosition; kv.Key.enabled = kv.Value == Vector3.zero || Vector3.Dot(kv.Value, (e - at).normalized) > .05f; }
            }
        }
        void Tick()
        {
            bool on = On();
            if (!on) { if (built >= 0) Clear(); return; }
            int style = CurrentStyle(); if (style != built) Build(style); if (feet == null) return;
            var x = XSonicNew.XInstance; bool drifting = x != null && x.Drift != null && x.Drift.Active;
            drift = Mathf.MoveTowards(drift, drifting ? 1 : 0, Time.deltaTime * (drifting ? 8 : 3));
            float pulse = .85f + .15f * Mathf.Sin(Time.time * 9);
            var c = Tint(style);
            foreach (var f in feet)
            {
                if (!f.Bone || !f.Toe) continue;
                // the shoe's frame from the bones (as the drift pose does): down = the foot's -X, front toward the toe
                var down = f.Bone.TransformDirection(-Vector3.right).normalized;
                var toToe = f.Toe.position - f.Bone.position; var front = Vector3.ProjectOnPlane(toToe, down).normalized; if (front == Vector3.zero) continue;
                var across = Vector3.Cross(down, front).normalized;
                float s = Mathf.Max(.5f, toToe.magnitude / .11f) * .9f; // the shoe's size from the foot (about 1 at Sonic's own scale)
                float sole = .142f * s, len = toToe.magnitude + .2f * s, heel = .09f * s, width = .055f * s;
                // a child of the foot bone, so it moves with whatever sets the foot last before drawing
                if (f.Root.transform.parent != f.Bone) f.Root.transform.SetParent(f.Bone, false);
                var dl = -Vector3.right; var tl = f.Bone.InverseTransformPoint(f.Toe.position); var fl = Vector3.ProjectOnPlane(tl, dl).normalized;
                float L = len, Wd = width * 2, H = .2f * s;
                if (f.Measured)
                {   // the root sits at the middle of the shoe's sole, in the shoe's own frame
                    dl = f.Dl; fl = f.Fl; L = f.F1 - f.F0; Wd = f.S1 - f.S0; H = f.D1 - f.D0;
                    f.Root.transform.localPosition = dl * f.D1 + fl * ((f.F0 + f.F1) * .5f) + f.Al * ((f.S0 + f.S1) * .5f);
                }
                else f.Root.transform.localPosition = dl * (Mathf.Max(.05f, Vector3.Dot(tl, dl)) + .012f * s) + fl * (len * .5f - heel);
                f.Root.transform.localRotation = Quaternion.LookRotation(fl, -dl);
                len = L; width = Wd * .5f;
                float a = Mathf.Lerp(.8f, 1f, drift) * pulse;
                foreach (var r in f.Glow)
                {
                    var t = r.transform; var n = r.name;
                    if (n.StartsWith("sole strip")) { int sd = n.EndsWith("-1") ? -1 : 1; t.localPosition = new Vector3(sd * (width * .97f), .022f, 0); t.localScale = new Vector3(.02f, .016f, len * .95f); }
                    else if (n == "buckle gem") { t.localPosition = f.Measured && f.Buckle != Vector3.zero ? f.Root.transform.InverseTransformPoint(f.Bone.TransformPoint(f.Buckle)) * 1.08f : new Vector3(0, .095f * s, .02f * len); t.localRotation = Quaternion.Euler(45, 0, 45); t.localScale = Vector3.one * .045f; f.Faces[r] = new Vector3(t.localPosition.x, 0, t.localPosition.z).normalized; }
                    float k = n.StartsWith("energy sole") ? .36f + .26f * drift : n.StartsWith("glyph") || n == "buckle gem" || n == "band" ? 1f : n.StartsWith("band") || n.StartsWith("rim") ? Mathf.Lerp(.7f, 1f, drift) * pulse : a;
                    var tc = r.sharedMaterial.GetColor("_TintColor"); tc.a = k; r.sharedMaterial.SetColor("_TintColor", tc);
                }
                var heelAt = f.Root.transform.position - front * len * .45f;
                if (f.Dust) { f.Dust.transform.position = heelAt; var em = f.Dust.emission; em.rateOverTime = drifting ? (style == 2 ? 100 : 70) : 0; }
                if (f.Trail) { f.Trail.transform.position = heelAt + down * .02f; f.Trail.emitting = drift > .5f; }
                if (f.Ring)
                {
                    RaycastHit h = default(RaycastHit); bool ground = drift > .05f && Physics.Raycast(f.Root.transform.position - down * .2f, Vector3.down, out h, 1.2f, ~LayerMask.GetMask("Player", "PlayerCollision"), QueryTriggerInteraction.Ignore);
                    f.RingR.enabled = ground;
                    if (ground) { f.Ring.position = h.point + h.normal * .02f; f.Ring.rotation = Quaternion.LookRotation(-h.normal, front); float rs = (.5f + .06f * Mathf.Sin(Time.time * 11)) * Mathf.Max(.36f, len * 1.5f); f.Ring.localScale = new Vector3(rs, rs, 1); f.RingR.sharedMaterial.SetColor("_TintColor", new Color(c.r, c.g, c.b, 1f * drift)); }
                }
            }
        }
    }
}
