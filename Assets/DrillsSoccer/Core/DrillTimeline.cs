using System;
using System.Collections.Generic;

namespace DrillsSoccer.Core
{
    /// <summary>Where everything is at one moment of a drill.</summary>
    public class DrillFrame
    {
        public float time;
        /// <summary>Index of the step playing at this time, or -1 when the drill has no steps.</summary>
        public int stepIndex;
        public readonly Dictionary<string, Vec2> players = new Dictionary<string, Vec2>();
        public Vec2 ball;
        /// <summary>The player holding the ball, or null while the ball travels or is loose.</summary>
        public string ballOwnerId;
        /// <summary>The action moving the ball right now (pass or shot in flight), if any.</summary>
        public DrillAction ballAction;
    }

    public enum TouchKind
    {
        /// <summary>The ball is played: pass or shot.</summary>
        Strike,
        /// <summary>The ball is received after a pass.</summary>
        Receive,
        /// <summary>The ball is carried: the whole dribble.</summary>
        Dribble
    }

    /// <summary>A moment where a player touches the ball, with which foot and which part of it.
    /// Used by the viewer to animate the right leg and show the foot badge.</summary>
    public class TouchEvent
    {
        public float time;
        /// <summary>How long the touch stays highlighted.</summary>
        public float duration;
        public string playerId;
        public TouchKind kind;
        /// <summary>Never null: defaults to right foot, inside.</summary>
        public Touch touch;
        /// <summary>The direction the player faces for this touch (towards the ball's target, or towards the passer).</summary>
        public Vec2 direction;
        public int stepIndex;
    }

    /// <summary>Turns a drill's steps into exact timings and answers "where is everything at time t".
    /// Pure logic with no Unity dependency, so it is fully covered by EditMode tests.</summary>
    public class DrillTimeline
    {
        public const float DefaultRunSpeed = 5f;      // m/s, jogging
        public const float DefaultDribbleSpeed = 3.5f; // m/s
        public const float DefaultPassSpeed = 12f;    // m/s, firm ground pass
        public const float DefaultShotSpeed = 20f;    // m/s
        public const float MinActionDuration = 0.4f;  // s, keeps tiny moves visible
        public const float TouchHighlightSeconds = 1.2f;

        class ResolvedAction
        {
            public DrillAction source;
            public float start;     // seconds after step start
            public float duration;
            public Vec2 from;
            public Vec2 to;
            public float End => start + duration;
        }

        public class StepTiming
        {
            public float start;
            public float duration;
            public float End => start + duration;
        }

        class StepData
        {
            public StepTiming timing;
            public Dictionary<string, Vec2> startPlayers;
            public string startOwner;
            public Vec2 startLooseBall;
            public readonly Dictionary<string, ResolvedAction> moves = new Dictionary<string, ResolvedAction>();
            public ResolvedAction ballAction; // pass, shot or dribble
        }

        readonly List<StepData> _steps = new List<StepData>();
        readonly Dictionary<string, Vec2> _initialPlayers = new Dictionary<string, Vec2>();
        readonly string _initialOwner;
        readonly Vec2 _initialLooseBall;

        public Drill Drill { get; }
        public float TotalDuration { get; }
        public int StepCount => _steps.Count;

        public StepTiming GetStepTiming(int index) => _steps[index].timing;

        /// <summary>Every ball touch in time order: strikes, receives and dribbles.</summary>
        public IReadOnlyList<TouchEvent> Touches => _touches;
        readonly List<TouchEvent> _touches = new List<TouchEvent>();

        /// <summary>The pass, shot or dribble of a step, or null if the step has none.</summary>
        public DrillAction GetBallAction(int index) => _steps[index].ballAction?.source;

        /// <summary>Index of the step playing at <paramref name="time"/> (the last step after the end), or -1 with no steps.</summary>
        public int StepIndexAt(float time)
        {
            if (_steps.Count == 0) return -1;
            for (int i = 0; i < _steps.Count; i++)
            {
                if (time < _steps[i].timing.End) return i;
            }
            return _steps.Count - 1;
        }

        /// <summary>Builds the timeline. Throws <see cref="DrillFormatException"/> if the drill
        /// does not make sense to play (e.g. a player passes without having the ball).</summary>
        public DrillTimeline(Drill drill)
        {
            Drill = drill ?? throw new ArgumentNullException(nameof(drill));
            List<string> errors = DrillSerializer.Validate(drill);
            if (errors.Count > 0) throw new DrillFormatException(errors);

            foreach (PlayerDef p in drill.setup.players) _initialPlayers[p.id] = p.start;
            BallDef ball = drill.setup.ball ?? new BallDef();
            _initialOwner = string.IsNullOrEmpty(ball.ownerId) ? null : ball.ownerId;
            _initialLooseBall = ball.position;

            var positions = new Dictionary<string, Vec2>(_initialPlayers);
            string owner = _initialOwner;
            Vec2 looseBall = _initialLooseBall;
            float clock = 0f;

            for (int s = 0; s < drill.steps.Count; s++)
            {
                DrillStep step = drill.steps[s];
                var data = new StepData
                {
                    startPlayers = new Dictionary<string, Vec2>(positions),
                    startOwner = owner,
                    startLooseBall = looseBall
                };

                // 1. Player movement (runs and dribbles).
                foreach (DrillAction a in step.actions)
                {
                    if (a.type != ActionType.Run && a.type != ActionType.Dribble) continue;
                    Vec2 from = positions[a.playerId];
                    float speed = a.speed > 0 ? a.speed : (a.type == ActionType.Run ? DefaultRunSpeed : DefaultDribbleSpeed);
                    data.moves[a.playerId] = new ResolvedAction
                    {
                        source = a,
                        start = a.delaySeconds,
                        duration = DurationFor(a, Vec2.Distance(from, a.target), speed),
                        from = from,
                        to = a.target
                    };
                }

                // 2. Ball actions. Only the player holding the ball may pass, shoot or dribble.
                foreach (DrillAction a in step.actions)
                {
                    if (a.type == ActionType.Run) continue;
                    string at = $"step {s + 1}";
                    if (data.ballAction != null)
                        throw new DrillFormatException($"{at}: only one pass, shot or dribble is allowed per step.");
                    if (owner != a.playerId)
                        throw new DrillFormatException(
                            $"{at}: '{a.playerId}' does not have the ball (it is with '{owner ?? "nobody"}').");

                    if (a.type == ActionType.Dribble)
                    {
                        data.ballAction = data.moves[a.playerId];
                        continue;
                    }

                    Vec2 from = positions[a.playerId];
                    if (a.type == ActionType.Pass)
                    {
                        // The ball goes to where the receiver will be, and arrives no earlier than they do.
                        Vec2 to = positions[a.toPlayerId];
                        float receiverArrives = 0f;
                        if (data.moves.TryGetValue(a.toPlayerId, out ResolvedAction run))
                        {
                            to = run.to;
                            receiverArrives = run.End;
                        }
                        float duration = DurationFor(a, Vec2.Distance(from, to), a.speed > 0 ? a.speed : DefaultPassSpeed);
                        if (a.durationSeconds <= 0) duration = Math.Max(duration, receiverArrives - a.delaySeconds);
                        data.ballAction = new ResolvedAction { source = a, start = a.delaySeconds, duration = duration, from = from, to = to };
                        owner = a.toPlayerId;
                    }
                    else // Shot
                    {
                        float duration = DurationFor(a, Vec2.Distance(from, a.target), a.speed > 0 ? a.speed : DefaultShotSpeed);
                        data.ballAction = new ResolvedAction { source = a, start = a.delaySeconds, duration = duration, from = from, to = a.target };
                        owner = null;
                        looseBall = a.target;
                    }
                }

                float stepDuration = MinActionDuration;
                foreach (ResolvedAction m in data.moves.Values) stepDuration = Math.Max(stepDuration, m.End);
                if (data.ballAction != null) stepDuration = Math.Max(stepDuration, data.ballAction.End);

                data.timing = new StepTiming { start = clock, duration = stepDuration };
                clock += stepDuration;

                foreach (ResolvedAction m in data.moves.Values) positions[m.source.playerId] = m.to;
                _steps.Add(data);
            }

            TotalDuration = clock;
            BuildTouches();
        }

        void BuildTouches()
        {
            for (int i = 0; i < _steps.Count; i++)
            {
                StepData step = _steps[i];
                ResolvedAction b = step.ballAction;
                if (b == null) continue;
                DrillAction a = b.source;
                float at = step.timing.start + b.start;
                Vec2 dir = new Vec2(b.to.x - b.from.x, b.to.y - b.from.y);
                bool dribble = a.type == ActionType.Dribble;
                _touches.Add(new TouchEvent
                {
                    time = at,
                    duration = dribble ? b.duration : TouchHighlightSeconds,
                    playerId = a.playerId,
                    kind = dribble ? TouchKind.Dribble : TouchKind.Strike,
                    touch = a.touch ?? new Touch(),
                    direction = dir,
                    stepIndex = i
                });
                if (a.type == ActionType.Pass && a.receive != null)
                {
                    _touches.Add(new TouchEvent
                    {
                        time = at + b.duration,
                        duration = TouchHighlightSeconds,
                        playerId = a.toPlayerId,
                        kind = TouchKind.Receive,
                        touch = a.receive,
                        direction = new Vec2(-dir.x, -dir.y),
                        stepIndex = i
                    });
                }
            }
            _touches.Sort((x, y) => x.time.CompareTo(y.time));
        }

        static float DurationFor(DrillAction a, float distance, float speed)
        {
            if (a.durationSeconds > 0) return a.durationSeconds;
            return Math.Max(MinActionDuration, distance / speed);
        }

        /// <summary>Returns the state at <paramref name="time"/> seconds, clamped to the drill length.</summary>
        public DrillFrame Evaluate(float time)
        {
            if (time < 0f || float.IsNaN(time)) time = 0f;
            if (time > TotalDuration) time = TotalDuration;

            var frame = new DrillFrame { time = time, stepIndex = -1 };

            if (_steps.Count == 0)
            {
                foreach (var kv in _initialPlayers) frame.players[kv.Key] = kv.Value;
                frame.ballOwnerId = _initialOwner;
                frame.ball = _initialOwner != null ? _initialPlayers[_initialOwner] : _initialLooseBall;
                return frame;
            }

            int index = _steps.Count - 1;
            for (int i = 0; i < _steps.Count; i++)
            {
                if (time < _steps[i].timing.End) { index = i; break; }
            }

            StepData step = _steps[index];
            float local = time - step.timing.start;
            frame.stepIndex = index;

            foreach (var kv in step.startPlayers)
            {
                Vec2 pos = kv.Value;
                if (step.moves.TryGetValue(kv.Key, out ResolvedAction m)) pos = Sample(m, local);
                frame.players[kv.Key] = pos;
            }

            ResolvedAction ballAction = step.ballAction;
            DrillAction source = ballAction?.source;
            bool ballMoving = ballAction != null && source.type != ActionType.Dribble && local > ballAction.start;

            if (!ballMoving)
            {
                frame.ballOwnerId = step.startOwner;
                frame.ball = step.startOwner != null ? frame.players[step.startOwner] : step.startLooseBall;
            }
            else if (local < ballAction.End)
            {
                frame.ballOwnerId = null;
                frame.ballAction = source;
                frame.ball = Sample(ballAction, local);
            }
            else if (source.type == ActionType.Pass)
            {
                frame.ballOwnerId = source.toPlayerId;
                frame.ball = frame.players[source.toPlayerId];
            }
            else // shot finished
            {
                frame.ballOwnerId = null;
                frame.ball = ballAction.to;
            }

            return frame;
        }

        static Vec2 Sample(ResolvedAction a, float local)
        {
            if (local <= a.start) return a.from;
            if (local >= a.End) return a.to;
            return Vec2.Lerp(a.from, a.to, (local - a.start) / a.duration);
        }
    }
}
