using System.Collections.Generic;
using DrillsSoccer.Core;
using DrillsSoccer.Core.Drills;
using DrillsSoccer.Runtime.Views;
using UnityEngine;

namespace DrillsSoccer.Runtime
{
    /// <summary>3D playback of a drill: the area's grass and lines, goals, equipment, human-like players and the ball,
    /// seen by an orbit camera that renders into a texture shown in the playback screen.
    /// World: x = area x - W/2, z = area y - L/2, y up. Our end is nearest the camera.</summary>
    public class Drill3D
    {
        /// <summary>Far away from anything else in the scene.</summary>
        static readonly Vector3 Base = new Vector3(5000f, 0f, 0f);

        public Camera Camera { get; }
        public RenderTexture Texture { get; private set; }
        public Transform Root { get; }
        public float FigureScale { get; private set; } = 1f;
        public int FigureCount => _figs.Count + _rigs.Count;
        /// <summary>How many players use the animated skeleton (the rest use the simple shapes).</summary>
        public int AnimatedCount => _rigs.Count;

        readonly Light _sun;
        readonly Dictionary<string, PlayerFigure> _figs = new Dictionary<string, PlayerFigure>();
        readonly Dictionary<string, AnimatedFigure> _rigs = new Dictionary<string, AnimatedFigure>();

        public AnimatedFigure Rig(string id)
        {
            AnimatedFigure f;
            return _rigs.TryGetValue(id, out f) ? f : null;
        }
        readonly Dictionary<string, PlayerDef> _defs = new Dictionary<string, PlayerDef>();
        Transform _world, _ball, _arrows;
        DrillDoc _doc;
        DrillArea _a;
        float _ballR;

        // Orbit: theta round the pitch, phi from straight down, distance r, and a target shift along z.
        float _th, _ph = 0.85f, _r = 60f, _tz, _maxR = 200f;

        public Drill3D()
        {
            Root = new GameObject("Drill3D").transform;
            Root.position = Base;
            var camGo = new GameObject("Drill3D Camera");
            camGo.transform.SetParent(Root, false);
            Camera = camGo.AddComponent<Camera>();
            Camera.clearFlags = CameraClearFlags.SolidColor;
            Camera.backgroundColor = new Color(0.81f, 0.89f, 0.84f);
            Camera.fieldOfView = 42f;
            Camera.nearClipPlane = 0.1f;
            Camera.farClipPlane = 900f;
            Camera.enabled = false;
            var sunGo = new GameObject("Drill3D Sun");
            sunGo.transform.SetParent(Root, false);
            _sun = sunGo.AddComponent<Light>();
            _sun.type = LightType.Directional;
            _sun.intensity = 1.05f;
            _sun.shadows = LightShadows.Soft;
            _sun.shadowStrength = 0.55f;
            sunGo.transform.rotation = Quaternion.Euler(55f, -30f, 0f);
            Root.gameObject.SetActive(false);
        }

        static Vector3 W(DrillArea a, Vec2 p, float y = 0f) => new Vector3(p.x - a.W / 2f, y, p.y - a.L / 2f);

        // ---------- Showing ----------

        public void Show(int width, int height)
        {
            Root.gameObject.SetActive(true);
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.55f, 0.6f, 0.56f);
            width = Mathf.Max(16, width);
            height = Mathf.Max(16, height);
            if (Texture == null || Texture.width != width || Texture.height != height)
            {
                if (Texture != null)
                {
                    Camera.targetTexture = null;
                    Texture.Release();
                    Object.Destroy(Texture);
                }
                var desc = new RenderTextureDescriptor(width, height, RenderTextureFormat.Default, 24);
                bool gpu = SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Null;
                desc.msaaSamples = gpu ? Mathf.Max(1, SystemInfo.GetRenderTextureSupportedMSAASampleCount(new RenderTextureDescriptor(width, height, RenderTextureFormat.Default, 24) { msaaSamples = 4 })) : 1;
                Texture = new RenderTexture(desc) { name = "Drill3D" };
                if (gpu) Texture.Create();
            }
            Camera.targetTexture = Texture;
            Camera.aspect = width / (float)height;
            Camera.enabled = true;
        }

        public void Hide()
        {
            Camera.enabled = false;
            Root.gameObject.SetActive(false);
        }

        /// <summary>Builds the scene for a drill.</summary>
        public void Build(DrillDoc d)
        {
            _doc = d;
            _a = d.area;
            if (_world != null) Object.Destroy(_world.gameObject);
            _figs.Clear();
            _rigs.Clear();
            _defs.Clear();
            _world = new GameObject("World").transform;
            _world.SetParent(Root, false);
            DrillArea a = _a;
            float S = 1.3f + Mathf.Max(a.W, a.L) / 105f * 1.4f;
            FigureScale = S;
            float m = DrillArea.Margin;

            Transform ground = Shape(PrimitiveType.Plane, "Ground", _world, Materials.Lit(UiKit.Hex("#18663B")));
            ground.localScale = new Vector3((a.W + 2f * m + 400f) / 10f, 1f, (a.L + 2f * m + 400f) / 10f);
            ground.localPosition = new Vector3(0f, -0.02f, 0f);
            var grass = new GameObject("Grass", typeof(MeshFilter), typeof(MeshRenderer));
            grass.transform.SetParent(_world, false);
            grass.GetComponent<MeshFilter>().sharedMesh = GrassMesh(a.W + 2f * m, a.L + 2f * m);
            MeshRenderer gr = grass.GetComponent<MeshRenderer>();
            gr.sharedMaterial = Materials.LitTextured(AreaTexture.Get(a, 2048));
            gr.receiveShadows = true;

            if (a.HasGoal) BigGoal(true);
            if (a.HasBottomGoal) BigGoal(false);

            foreach (DrillItem it in d.items)
            {
                if (it.IsPlayer)
                {
                    var def = new PlayerDef
                    {
                        id = it.id,
                        team = it.type == DrillItem.Home ? Team.Home : Team.Away,
                        role = it.type == DrillItem.Keeper ? PlayerRole.Goalkeeper : PlayerRole.Player,
                        label = it.label,
                    };
                    Color shirt = it.type == DrillItem.Home ? UiKit.Hex("#F4F6F5") : DrillCanvas.PlayerColor(it.type);
                    Color shorts = it.type == DrillItem.Away ? UiKit.Hex("#7F1D1D") : it.type == DrillItem.Keeper ? UiKit.Hex("#3A3A3A") : UiKit.Hex("#1D2A4A");
                    Color socks = it.type == DrillItem.Home ? UiKit.Hex("#F4F6F5") : shirt;
                    AnimatedFigure rig = AnimatedFigure.Create(_world, it.id, shirt, shorts, socks);
                    if (rig != null)
                    {
                        rig.transform.localScale = Vector3.one * (S * PlayerFigure.HeadTop / PlayerFigure.Scale / AnimatedFigure.Height);
                        _rigs[it.id] = rig;
                    }
                    else
                    {
                        PlayerFigure f = PlayerFigure.Create(_world, def, shirt, shorts);
                        f.transform.localScale = Vector3.one * (S / PlayerFigure.Scale);
                        _figs[it.id] = f;
                    }
                    _defs[it.id] = def;
                }
                else Equipment(it, S);
            }

            _ballR = 0.11f * S * 1.7f;
            _ball = Shape(PrimitiveType.Sphere, "Ball", _world, Materials.LitTextured(BallTexture()));
            _ball.localScale = Vector3.one * _ballR * 2f;

            _arrows = new GameObject("Arrows").transform;
            _arrows.SetParent(_world, false);

            _th = 0f;
            _ph = 0.85f;
            _tz = 0f;
            _r = FitDistance();
            _maxR = _r * 2f;
            Place();
        }

        void BigGoal(bool far)
        {
            DrillArea a = _a;
            var g = new GameObject(far ? "Goal far" : "Goal near").transform;
            g.SetParent(_world, false);
            float k = a.GoalW / 7.32f;
            g.localScale = Vector3.one * k;
            g.localPosition = new Vector3(a.GoalX - a.W / 2f, 0f, far ? a.L / 2f : -a.L / 2f);
            g.localRotation = Quaternion.Euler(0f, far ? 0f : 180f, 0f);
            Material white = Materials.Lit(Color.white);
            const float bar = 0.12f, width = 7.32f, height = 2.44f, depth = 1.8f;
            Part(g, PrimitiveType.Cube, white, new Vector3(-width / 2f, height / 2f, 0f), new Vector3(bar, height, bar));
            Part(g, PrimitiveType.Cube, white, new Vector3(width / 2f, height / 2f, 0f), new Vector3(bar, height, bar));
            Part(g, PrimitiveType.Cube, white, new Vector3(0f, height, 0f), new Vector3(width + bar, bar, bar));
            Net(g, width, height, depth);
        }

        static void Net(Transform g, float width, float height, float depth)
        {
            Material net = Materials.Transparent(new Color(1f, 1f, 1f, 0.2f));
            Panel(g, net, new Vector3(0f, height / 2f, depth), new Vector3(width, height, 1f), Quaternion.identity);
            Panel(g, net, new Vector3(0f, height, depth / 2f), new Vector3(width, depth, 1f), Quaternion.Euler(90f, 0f, 0f));
            Panel(g, net, new Vector3(-width / 2f, height / 2f, depth / 2f), new Vector3(depth, height, 1f), Quaternion.Euler(0f, 90f, 0f));
            Panel(g, net, new Vector3(width / 2f, height / 2f, depth / 2f), new Vector3(depth, height, 1f), Quaternion.Euler(0f, 90f, 0f));
        }

        void Equipment(DrillItem it, float S)
        {
            var g = new GameObject(it.type + " " + it.id).transform;
            g.SetParent(_world, false);
            g.localPosition = W(_a, new Vec2(it.x, it.y));
            g.localScale = Vector3.one * S;
            switch (it.type)
            {
                case DrillItem.Cone:
                {
                    var go = new GameObject("Cone", typeof(MeshFilter), typeof(MeshRenderer));
                    go.transform.SetParent(g, false);
                    go.GetComponent<MeshFilter>().sharedMesh = ConeMesh();
                    go.GetComponent<MeshRenderer>().sharedMaterial = Materials.Lit(DrillCanvas.ConeColor);
                    break;
                }
                case DrillItem.Pole:
                    Part(g, PrimitiveType.Cylinder, Materials.Lit(DrillCanvas.PoleColor), new Vector3(0f, 0.85f, 0f), new Vector3(0.05f, 0.85f, 0.05f));
                    Part(g, PrimitiveType.Cylinder, Materials.Lit(UiKit.Hex("#444444")), new Vector3(0f, 0.025f, 0f), new Vector3(0.34f, 0.025f, 0.34f));
                    break;
                case DrillItem.Mannequin:
                {
                    Material bm = Materials.Lit(DrillCanvas.ManColor);
                    Part(g, PrimitiveType.Cylinder, bm, new Vector3(0f, 0.85f, 0f), new Vector3(0.44f, 0.65f, 0.25f));
                    Part(g, PrimitiveType.Sphere, bm, new Vector3(0f, 1.65f, 0f), Vector3.one * 0.28f);
                    Part(g, PrimitiveType.Cylinder, Materials.Lit(UiKit.Hex("#333333")), new Vector3(0f, 0.03f, 0f), new Vector3(0.62f, 0.03f, 0.62f));
                    break;
                }
                case DrillItem.MiniGoal:
                {
                    Material w = Materials.Lit(Color.white);
                    const float R = 0.07f;
                    Part(g, PrimitiveType.Cube, w, new Vector3(-1f, 0.5f, 0f), new Vector3(R, 1f, R));
                    Part(g, PrimitiveType.Cube, w, new Vector3(1f, 0.5f, 0f), new Vector3(R, 1f, R));
                    Part(g, PrimitiveType.Cube, w, new Vector3(0f, 1f, 0f), new Vector3(2f + R, R, R));
                    Net(g, 2f, 1f, 0.8f);
                    break;
                }
                default:
                {
                    Part(g, PrimitiveType.Cube, Materials.Lit(DrillCanvas.PoleColor), new Vector3(0f, 0.3f, 0f), new Vector3(1f, 0.05f, 0.05f));
                    Material grey = Materials.Lit(UiKit.Hex("#888888"));
                    Part(g, PrimitiveType.Cylinder, grey, new Vector3(-0.5f, 0.15f, 0f), new Vector3(0.04f, 0.15f, 0.04f));
                    Part(g, PrimitiveType.Cylinder, grey, new Vector3(0.5f, 0.15f, 0f), new Vector3(0.04f, 0.15f, 0.04f));
                    break;
                }
            }
        }

        /// <summary>A flat rectangle facing up whose texture's bottom-left corner is at -x, -z (our end, left).</summary>
        static Mesh GrassMesh(float w, float l)
        {
            var mesh = new Mesh { name = "Grass" };
            mesh.vertices = new[] { new Vector3(-w / 2f, 0f, -l / 2f), new Vector3(w / 2f, 0f, -l / 2f), new Vector3(w / 2f, 0f, l / 2f), new Vector3(-w / 2f, 0f, l / 2f) };
            mesh.uv = new[] { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(0f, 1f) };
            mesh.triangles = new[] { 0, 3, 2, 0, 2, 1 };
            mesh.normals = new[] { Vector3.up, Vector3.up, Vector3.up, Vector3.up };
            mesh.RecalculateBounds();
            return mesh;
        }

        static Mesh _cone;

        static Mesh ConeMesh()
        {
            if (_cone != null) return _cone;
            const int n = 18;
            const float r = 0.14f, h = 0.32f;
            var v = new List<Vector3>();
            var t = new List<int>();
            for (int i = 0; i < n; i++)
            {
                float a0 = i * Mathf.PI * 2f / n, a1 = (i + 1) * Mathf.PI * 2f / n;
                var p0 = new Vector3(Mathf.Cos(a0) * r, 0f, Mathf.Sin(a0) * r);
                var p1 = new Vector3(Mathf.Cos(a1) * r, 0f, Mathf.Sin(a1) * r);
                int b = v.Count;
                v.Add(new Vector3(0f, h, 0f));
                v.Add(p1);
                v.Add(p0);
                t.Add(b);
                t.Add(b + 1);
                t.Add(b + 2);
            }
            _cone = new Mesh { name = "Cone" };
            _cone.SetVertices(v);
            _cone.SetTriangles(t, 0);
            _cone.RecalculateNormals();
            return _cone;
        }

        static Texture2D _ballTex;

        /// <summary>White with black pentagon spots, wrapped round the sphere.</summary>
        static Texture2D BallTexture()
        {
            if (_ballTex != null) return _ballTex;
            const int w = 256, h = 128;
            var px = new Color32[w * h];
            var spots = new List<Vector2>();
            for (int i = 0; i < 5; i++)
            {
                spots.Add(new Vector2(i * 72f, 26.6f));
                spots.Add(new Vector2(i * 72f + 36f, -26.6f));
            }
            for (int y = 0; y < h; y++)
            {
                float lat = 90f - (y + 0.5f) / h * 180f;
                for (int x = 0; x < w; x++)
                {
                    float lon = (x + 0.5f) / w * 360f;
                    bool dark = Mathf.Abs(lat) > 80f;
                    foreach (Vector2 s in spots)
                    {
                        float dl = Mathf.DeltaAngle(lon, s.x) * Mathf.Cos(lat * Mathf.Deg2Rad), dt = lat - s.y;
                        if (dl * dl + dt * dt < 15f * 15f) dark = true;
                    }
                    px[y * w + x] = dark ? new Color32(21, 21, 21, 255) : new Color32(255, 255, 255, 255);
                }
            }
            _ballTex = new Texture2D(w, h, TextureFormat.RGBA32, true) { name = "Ball", wrapMode = TextureWrapMode.Repeat };
            _ballTex.SetPixels32(px);
            _ballTex.Apply(true, true);
            return _ballTex;
        }

        // ---------- Camera ----------

        void Place()
        {
            Vector3 target = new Vector3(0f, 0f, _tz);
            // Theta 0 looks from our end (-z) towards the far goal (+z).
            Vector3 off = new Vector3(Mathf.Sin(_ph) * Mathf.Sin(_th), Mathf.Cos(_ph), -Mathf.Sin(_ph) * Mathf.Cos(_th)) * _r;
            Camera.transform.localPosition = target + off;
            Camera.transform.LookAt(Root.TransformPoint(target));
        }

        /// <summary>The closest distance that shows the whole area (and players' heads), centred on screen.</summary>
        float FitDistance()
        {
            var corners = new List<Vector3>();
            foreach (float x in new[] { -_a.W / 2f - 1f, _a.W / 2f + 1f })
                foreach (float z in new[] { -_a.L / 2f - 1f, _a.L / 2f + 1f })
                    foreach (float y in new[] { 0f, 2.5f * FigureScale })
                        corners.Add(Root.TransformPoint(new Vector3(x, y, z)));
            float hi = 600f;
            for (int pass = 0; pass < 3; pass++)
            {
                float lo = 3f;
                hi = 600f;
                for (int it = 0; it < 30; it++)
                {
                    float mid = (lo + hi) / 2f;
                    _r = mid;
                    Place();
                    bool ok = true;
                    foreach (Vector3 c in corners)
                    {
                        Vector3 v = Camera.WorldToViewportPoint(c);
                        if (v.z <= 0f || Mathf.Abs(v.x * 2f - 1f) > 0.94f || Mathf.Abs(v.y * 2f - 1f) > 0.92f)
                        {
                            ok = false;
                            break;
                        }
                    }
                    if (ok) hi = mid;
                    else lo = mid;
                }
                _r = hi;
                Place();
                float mn = 9f, mx = -9f;
                foreach (Vector3 c in corners)
                {
                    float vy = Camera.WorldToViewportPoint(c).y * 2f - 1f;
                    mn = Mathf.Min(mn, vy);
                    mx = Mathf.Max(mx, vy);
                }
                if (pass < 2) _tz += (mn + mx) / 2f * hi * Mathf.Tan(Camera.fieldOfView * Mathf.Deg2Rad / 2f) / Mathf.Cos(_ph);
            }
            return hi;
        }

        /// <summary>Turns the camera by a finger drag (screen points).</summary>
        public void Orbit(Vector2 delta)
        {
            _th -= delta.x * 0.008f;
            _ph = Mathf.Clamp(_ph + delta.y * 0.006f, 0.12f, 1.35f);
            Place();
        }

        public void ZoomBy(float factor)
        {
            _r = Mathf.Clamp(_r / factor, 5f, _maxR);
            Place();
        }

        // ---------- Frames ----------

        /// <summary>Moves everything to frame <paramref name="f"/>. <paramref name="dt"/> drives the running legs.</summary>
        public void Update(PlayFrame f, float dt, bool playing) => Update(f, dt, playing, null);

        /// <summary>As above; <paramref name="ahead"/> is the frame <see cref="AnimatedFigure.Lead"/> seconds
        /// later, so a player can wind up before the ball leaves.</summary>
        public void Update(PlayFrame f, float dt, bool playing, PlayFrame ahead)
        {
            if (_doc == null) return;
            foreach (var kv in _rigs)
            {
                Vec2 p;
                if (!f.pos.TryGetValue(kv.Key, out p)) continue;
                Vector3 pos = W(_a, p);
                Vector3? look = f.ball.HasValue ? W(_a, f.ball.Value) : (Vector3?)null;
                kv.Value.Pose(pos, look, CueFor(kv.Key, p, f, ahead), playing ? dt : 0f);
            }
            foreach (var kv in _figs)
            {
                Vec2 p;
                if (!f.pos.TryGetValue(kv.Key, out p)) continue;
                Vector3 pos = W(_a, p);
                Vector3? look = f.ball.HasValue ? W(_a, f.ball.Value) : (Vector3?)null;
                TouchEvent touch = null;
                float time = f.t;
                if (f.touchId == kv.Key && f.touchKind != null)
                {
                    touch = new TouchEvent
                    {
                        playerId = kv.Key,
                        kind = f.touchKind == "strike" ? TouchKind.Strike : TouchKind.Receive,
                        touch = new DrillsSoccer.Core.Touch
                        {
                            foot = f.touchFoot == "L" ? Foot.Left : Foot.Right,
                            footPart = f.touchPart == "laces" ? FootPart.Laces : f.touchPart == "outside" ? FootPart.Outside : FootPart.Inside,
                        },
                    };
                    if (f.touchKind == "strike")
                    {
                        // The kick lands as the ball leaves.
                        touch.time = 0.35f;
                        time = f.t + 0.35f;
                        Vec2? to = f.ballAct != null ? DirTarget(f) : null;
                        if (to.HasValue) touch.direction = new Vec2(to.Value.x - p.x, to.Value.y - p.y);
                    }
                    else
                    {
                        touch.time = f.t - 0.1f;
                        Vec2 from = f.s0.pos.ContainsKey(f.ballAct.p) ? f.s0.pos[f.ballAct.p] : p;
                        touch.direction = new Vec2(from.x - p.x, from.y - p.y);
                    }
                }
                kv.Value.Pose(pos, look, touch, time, playing ? dt : 0f);
            }

            if (f.ball.HasValue)
            {
                _ball.gameObject.SetActive(true);
                Vector3 before = _ball.localPosition;
                Vector3 now = W(_a, f.ball.Value, _ballR + f.hop);
                Vector3 d = now - before;
                d.y = 0f;
                if (d.magnitude < 3f && d.sqrMagnitude > 1e-8f)
                {
                    Vector3 axis = Vector3.Cross(Vector3.up, d.normalized);
                    _ball.Rotate(axis, d.magnitude / _ballR * Mathf.Rad2Deg, Space.World);
                }
                _ball.localPosition = now;
            }
            else _ball.gameObject.SetActive(false);
        }

        static string MoveFor(DrillAct a) => a != null && (a.t == DrillAct.Shot || a.IsCross) ? AnimatedFigure.Kick : AnimatedFigure.Pass;

        AnimatedFigure.Cue CueFor(string id, Vec2 p, PlayFrame f, PlayFrame ahead)
        {
            if (f.touchId == id && f.touchKind == "strike")
            {
                Vec2? to = f.ballAct != null ? DirTarget(f) : null;
                return new AnimatedFigure.Cue
                {
                    move = MoveFor(f.ballAct),
                    sinceTouch = f.t,
                    left = f.touchFoot == "L",
                    facing = to.HasValue ? W(_a, to.Value) : (Vector3?)null,
                };
            }
            if (f.touchId == id && f.touchKind == "receive")
            {
                Vec2 from = f.ballAct != null && f.s0.pos.ContainsKey(f.ballAct.p) ? f.s0.pos[f.ballAct.p] : p;
                return new AnimatedFigure.Cue { move = AnimatedFigure.Receive, left = f.touchFoot == "L", facing = W(_a, from) };
            }
            if (ahead != null && ahead.i != f.i && ahead.touchId == id && ahead.touchKind == "strike" && ahead.t < AnimatedFigure.Lead)
            {
                Vec2? to = ahead.ballAct != null ? DirTarget(ahead) : null;
                return new AnimatedFigure.Cue
                {
                    move = MoveFor(ahead.ballAct),
                    sinceTouch = ahead.t - AnimatedFigure.Lead,
                    left = ahead.touchFoot == "L",
                    facing = to.HasValue ? W(_a, to.Value) : (Vector3?)null,
                };
            }
            return null;
        }

        Vec2? DirTarget(PlayFrame f) => new DrillEngine(_doc).TargetPt(f.ballAct, f.s1.pos);

        /// <summary>Draws the step's lines flat on the grass: runs, dribbles, passes, crosses and shots.</summary>
        public void Arrows(PlayFrame f, DrillEngine e)
        {
            if (_arrows == null) return;
            for (int i = _arrows.childCount - 1; i >= 0; i--) Object.Destroy(_arrows.GetChild(i).gameObject);
            var verts = new List<Vector3>();
            var cols = new List<Color>();
            var tris = new List<int>();
            float S = FigureScale;
            foreach (DrillAct x in f.step.a)
            {
                if (f.s1.bad.Contains(x)) continue;
                Vec2? from = x.IsBall ? e.BallAt(f.s0) : (f.s0.pos.ContainsKey(x.p) ? f.s0.pos[x.p] : (Vec2?)null);
                Vec2? to = e.TargetPt(x, f.s1.pos);
                if (!from.HasValue || !to.HasValue) continue;
                Color c = DrillCanvas.ActColor(x.t);
                c.a = x.t == DrillAct.Run ? 0.55f : 0.85f;
                var pts = new List<Vector3>();
                const int n = 24;
                Vec2 a = from.Value, b = to.Value;
                float len = Vec2.Distance(a, b);
                if (len < 0.5f) continue;
                for (int i = 0; i <= n; i++)
                {
                    float t = i / (float)n;
                    float px = a.x + (b.x - a.x) * t, py = a.y + (b.y - a.y) * t;
                    if (x.t == DrillAct.Dribble)
                    {
                        float w = Mathf.Sin(t * Mathf.PI * Mathf.Max(2, Mathf.Round(len / 2f))) * 0.35f;
                        px += -(b.y - a.y) / len * w;
                        py += (b.x - a.x) / len * w;
                    }
                    pts.Add(W(_a, new Vec2(px, py), 0.06f));
                }
                // Stop short of the end so the head sits on it.
                float headLen = 0.5f * S;
                Ribbon(pts, 0.06f * S * 2f, c, headLen, verts, cols, tris);
                Vector3 tip = pts[n], dir = (pts[n] - pts[n - 2]).normalized;
                Vector3 side = Vector3.Cross(Vector3.up, dir) * 0.22f * S;
                int k = verts.Count;
                verts.Add(tip + Vector3.up * 0.02f);
                verts.Add(tip - dir * headLen + side + Vector3.up * 0.02f);
                verts.Add(tip - dir * headLen - side + Vector3.up * 0.02f);
                Color hc = DrillCanvas.ActColor(x.t);
                cols.Add(hc);
                cols.Add(hc);
                cols.Add(hc);
                tris.Add(k);
                tris.Add(k + 1);
                tris.Add(k + 2);
                tris.Add(k);
                tris.Add(k + 2);
                tris.Add(k + 1);
            }
            if (verts.Count == 0) return;
            var mesh = new Mesh { name = "Arrows" };
            mesh.SetVertices(verts);
            mesh.SetColors(cols);
            mesh.SetTriangles(tris, 0);
            var go = new GameObject("Lines", typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(_arrows, false);
            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer mr = go.GetComponent<MeshRenderer>();
            mr.sharedMaterial = Materials.Transparent(Color.white);
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
        }

        static void Ribbon(List<Vector3> pts, float width, Color c, float trimEnd, List<Vector3> verts, List<Color> cols, List<int> tris)
        {
            // Walk back from the end to leave room for the arrow head.
            var p = new List<Vector3>(pts);
            float left = trimEnd;
            while (p.Count > 2 && left > 0f)
            {
                float seg = Vector3.Distance(p[p.Count - 1], p[p.Count - 2]);
                if (seg > left)
                {
                    p[p.Count - 1] = Vector3.Lerp(p[p.Count - 1], p[p.Count - 2], left / seg);
                    break;
                }
                left -= seg;
                p.RemoveAt(p.Count - 1);
            }
            int start = verts.Count;
            for (int i = 0; i < p.Count; i++)
            {
                Vector3 d = i < p.Count - 1 ? p[i + 1] - p[i] : p[i] - p[i - 1];
                d.y = 0f;
                Vector3 n = Vector3.Cross(Vector3.up, d.normalized) * (width / 2f);
                verts.Add(p[i] + n);
                verts.Add(p[i] - n);
                cols.Add(c);
                cols.Add(c);
            }
            for (int i = 0; i < p.Count - 1; i++)
            {
                int a = start + i * 2;
                tris.Add(a);
                tris.Add(a + 2);
                tris.Add(a + 1);
                tris.Add(a + 1);
                tris.Add(a + 2);
                tris.Add(a + 3);
                // Both faces, so the line shows from any angle.
                tris.Add(a);
                tris.Add(a + 1);
                tris.Add(a + 2);
                tris.Add(a + 1);
                tris.Add(a + 3);
                tris.Add(a + 2);
            }
        }

        /// <summary>Where a player's head is on the 3D picture (0..1 across and up), for the labels drawn over it. Null when behind the camera.</summary>
        public Vector2? LabelSpot(string id, float above)
        {
            Transform t = null;
            PlayerFigure f;
            AnimatedFigure r;
            if (_rigs.TryGetValue(id, out r)) t = r.transform;
            else if (_figs.TryGetValue(id, out f)) t = f.transform;
            if (t == null) return null;
            Vector3 v = Camera.WorldToViewportPoint(t.position + Vector3.up * above * FigureScale);
            if (v.z <= 0f) return null;
            return new Vector2(v.x, v.y);
        }

        public void Render()
        {
            if (Camera.enabled) Camera.Render();
        }

        public void Destroy()
        {
            if (Texture != null)
            {
                Texture.Release();
                Object.Destroy(Texture);
            }
            if (Root != null) Object.Destroy(Root.gameObject);
        }

        // ---------- Shapes ----------

        static Transform Shape(PrimitiveType type, string name, Transform parent, Material m)
        {
            GameObject go = GameObject.CreatePrimitive(type);
            go.name = name;
            Collider c = go.GetComponent<Collider>();
            if (c != null) Object.Destroy(c);
            go.GetComponent<Renderer>().sharedMaterial = m;
            go.transform.SetParent(parent, false);
            return go.transform;
        }

        static void Part(Transform parent, PrimitiveType type, Material m, Vector3 pos, Vector3 scale)
        {
            Transform t = Shape(type, type.ToString(), parent, m);
            t.localPosition = pos;
            t.localScale = scale;
        }

        static void Panel(Transform parent, Material m, Vector3 pos, Vector3 scale, Quaternion rot)
        {
            Transform t = Shape(PrimitiveType.Quad, "Net", parent, m);
            t.localPosition = pos;
            t.localRotation = rot;
            t.localScale = scale;
            t.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }
    }
}
