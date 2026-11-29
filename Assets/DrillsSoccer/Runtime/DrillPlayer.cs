using System;
using System.Collections.Generic;
using DrillsSoccer.Core;
using UnityEngine;

namespace DrillsSoccer.Runtime
{
    /// <summary>Plays a drill: builds simple shapes for the pitch, players and ball,
    /// then moves them along the drill's timeline. All timing logic lives in <see cref="DrillTimeline"/>.</summary>
    public class DrillPlayer : MonoBehaviour
    {
        public const float BallRadius = 0.11f;
        const float PlayerHeight = 1.8f;

        [Tooltip("Optional drill JSON to load on Start.")]
        public TextAsset drillJson;
        public bool playOnLoad = true;
        [Range(0.1f, 4f)] public float playbackSpeed = 1f;

        public DrillTimeline Timeline { get; private set; }
        public float CurrentTime { get; private set; }
        public bool IsPlaying { get; private set; }
        public bool IsFinished => Timeline != null && CurrentTime >= Timeline.TotalDuration;
        public DrillFrame CurrentFrame { get; private set; }

        /// <summary>Raised once when playback reaches the end.</summary>
        public event Action Finished;

        readonly Dictionary<string, Transform> _players = new Dictionary<string, Transform>();
        Transform _ball;
        Transform _root;

        public Transform BallTransform => _ball;
        public Transform GetPlayerTransform(string id) => _players.TryGetValue(id, out Transform t) ? t : null;

        void Start()
        {
            if (Timeline == null && drillJson != null) LoadJson(drillJson.text);
        }

        public void LoadJson(string json) => Load(DrillSerializer.FromJson(json));

        public void Load(Drill drill)
        {
            Timeline = new DrillTimeline(drill);
            BuildScene(drill);
            CurrentTime = 0f;
            Apply();
            IsPlaying = playOnLoad;
        }

        public void Play()
        {
            if (Timeline == null) return;
            if (IsFinished) CurrentTime = 0f;
            IsPlaying = true;
        }

        public void Pause() => IsPlaying = false;

        public void TogglePlay()
        {
            if (IsPlaying) Pause();
            else Play();
        }

        public void Restart()
        {
            Seek(0f);
            Play();
        }

        public void Seek(float time)
        {
            if (Timeline == null) return;
            CurrentTime = Mathf.Clamp(time, 0f, Timeline.TotalDuration);
            Apply();
        }

        void Update()
        {
            if (!IsPlaying || Timeline == null) return;
            Advance(Time.deltaTime * playbackSpeed);
        }

        /// <summary>Moves playback forward by <paramref name="seconds"/>. Public so tests can step deterministically.</summary>
        public void Advance(float seconds)
        {
            if (Timeline == null) return;
            CurrentTime = Mathf.Min(CurrentTime + seconds, Timeline.TotalDuration);
            Apply();
            if (IsPlaying && IsFinished)
            {
                IsPlaying = false;
                Finished?.Invoke();
            }
        }

        void Apply()
        {
            CurrentFrame = Timeline.Evaluate(CurrentTime);
            foreach (KeyValuePair<string, Vec2> kv in CurrentFrame.players)
            {
                if (_players.TryGetValue(kv.Key, out Transform t)) t.localPosition = ToWorld(kv.Value, PlayerHeight / 2f);
            }

            if (_ball != null)
            {
                Vector3 ballPos = ToWorld(CurrentFrame.ball, BallRadius);
                // Keep a held ball just in front of the player's feet instead of inside the body.
                if (CurrentFrame.ballOwnerId != null) ballPos += new Vector3(0f, 0f, 0.45f);
                _ball.localPosition = ballPos;
            }
        }

        public static Vector3 ToWorld(Vec2 p, float height = 0f) => new Vector3(p.x, height, p.y);

        // ---------- Visuals (simple shapes for now) ----------

        void BuildScene(Drill drill)
        {
            if (_root != null) Destroy(_root.gameObject);
            _players.Clear();

            _root = new GameObject("DrillVisuals").transform;
            _root.SetParent(transform, false);

            PitchDef pitch = drill.setup.pitch;
            Transform grass = Shape(PrimitiveType.Plane, "Pitch", new Color(0.22f, 0.55f, 0.25f));
            grass.localScale = new Vector3(pitch.width / 10f, 1f, pitch.length / 10f);

            if (drill.setup.objects != null)
            {
                foreach (FieldObjectDef o in drill.setup.objects) BuildObject(o);
            }

            foreach (PlayerDef p in drill.setup.players)
            {
                Transform body = Shape(PrimitiveType.Capsule, "Player " + p.id, TeamColor(p));
                body.localScale = new Vector3(0.6f, PlayerHeight / 2f, 0.6f);
                AddLabel(body, string.IsNullOrEmpty(p.label) ? p.id : p.label);
                _players[p.id] = body;
            }

            _ball = Shape(PrimitiveType.Sphere, "Ball", Color.white);
            _ball.localScale = Vector3.one * BallRadius * 2f;
        }

        void BuildObject(FieldObjectDef o)
        {
            switch (o.type)
            {
                case FieldObjectType.Goal:
                case FieldObjectType.MiniGoal:
                    BuildGoal(o, o.type == FieldObjectType.Goal ? 5f : 2f, o.type == FieldObjectType.Goal ? 2f : 1f);
                    break;
                case FieldObjectType.Pole:
                case FieldObjectType.Mannequin:
                {
                    Transform t = Shape(PrimitiveType.Cylinder, o.type.ToString(), new Color(1f, 0.85f, 0.1f));
                    float h = o.type == FieldObjectType.Pole ? 1.6f : 1.8f;
                    t.localScale = new Vector3(o.type == FieldObjectType.Pole ? 0.06f : 0.5f, h / 2f, o.type == FieldObjectType.Pole ? 0.06f : 0.3f);
                    t.localPosition = ToWorld(o.position, h / 2f);
                    break;
                }
                default:
                {
                    Transform t = Shape(PrimitiveType.Cylinder, "Cone", new Color(1f, 0.5f, 0f));
                    t.localScale = new Vector3(0.25f, 0.12f, 0.25f);
                    t.localPosition = ToWorld(o.position, 0.12f);
                    break;
                }
            }
        }

        void BuildGoal(FieldObjectDef o, float width, float height)
        {
            var goal = new GameObject("Goal").transform;
            goal.SetParent(_root, false);
            goal.localPosition = ToWorld(o.position);
            goal.localRotation = Quaternion.Euler(0f, o.rotation, 0f);
            const float bar = 0.12f;
            Bar(goal, new Vector3(-width / 2f, height / 2f, 0f), new Vector3(bar, height, bar));
            Bar(goal, new Vector3(width / 2f, height / 2f, 0f), new Vector3(bar, height, bar));
            Bar(goal, new Vector3(0f, height, 0f), new Vector3(width + bar, bar, bar));
        }

        void Bar(Transform parent, Vector3 pos, Vector3 scale)
        {
            Transform t = Shape(PrimitiveType.Cube, "Post", Color.white);
            t.SetParent(parent, false);
            t.localPosition = pos;
            t.localScale = scale;
        }

        Transform Shape(PrimitiveType type, string name, Color color)
        {
            GameObject go = GameObject.CreatePrimitive(type);
            go.name = name;
            Collider c = go.GetComponent<Collider>();
            if (c != null) Destroy(c); // visuals only, no physics
            go.GetComponent<Renderer>().material.color = color;
            go.transform.SetParent(_root, false);
            return go.transform;
        }

        static void AddLabel(Transform body, string text)
        {
            var label = new GameObject("Label");
            label.transform.SetParent(body, false);
            label.transform.localPosition = new Vector3(0f, 1.4f, 0f);
            label.transform.localRotation = Quaternion.Euler(60f, 0f, 0f);
            TextMesh mesh = label.AddComponent<TextMesh>();
            mesh.text = text;
            mesh.anchor = TextAnchor.MiddleCenter;
            mesh.characterSize = 0.12f;
            mesh.fontSize = 48;
            mesh.color = Color.white;
            Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (font != null)
            {
                mesh.font = font;
                label.GetComponent<MeshRenderer>().sharedMaterial = font.material;
            }
        }

        static Color TeamColor(PlayerDef p)
        {
            if (p.role == PlayerRole.Goalkeeper) return new Color(0.95f, 0.85f, 0.1f);
            switch (p.team)
            {
                case Team.Home: return new Color(0.15f, 0.35f, 0.9f);
                case Team.Away: return new Color(0.85f, 0.15f, 0.15f);
                default: return new Color(0.6f, 0.6f, 0.6f);
            }
        }
    }
}
