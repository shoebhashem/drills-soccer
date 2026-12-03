using System;
using System.Collections.Generic;
using Newtonsoft.Json;

namespace DrillsSoccer.Core.Boards
{
    public enum BoardSide { Home, Away }

    public class BoardPlayer
    {
        public string id;
        public BoardSide side;
        public bool keeper;
        public int number;
        public string name = "";
        /// <summary>Metres from the left touchline.</summary>
        public float x;
        /// <summary>Metres from our own goal line (the opponent attacks downwards).</summary>
        public float y;
    }

    public class BenchPlayer
    {
        public int number;
        public string name = "";
    }

    /// <summary>Everything on the board, as saved on the phone.</summary>
    public class BoardState
    {
        public int version = 1;
        public int format = 11;
        public string formation = "4-3-3";
        public bool showOpponent;
        public List<BoardPlayer> home = new List<BoardPlayer>();
        public List<BoardPlayer> away = new List<BoardPlayer>();
        public List<BenchPlayer> bench = new List<BenchPlayer>();
        public float ballX, ballY;
    }

    /// <summary>The formation board: players, opponents, bench and ball, with undo.
    /// Pure logic, no Unity, so every rule is covered by fast tests.</summary>
    public class Board
    {
        public const int MaxUndo = 60;
        public const int DefaultBenchSize = 5;
        /// <summary>How far outside the lines a marker may be dragged, in metres.</summary>
        public const float RunOff = 2f;

        static readonly JsonSerializerSettings Json = new JsonSerializerSettings
        {
            MissingMemberHandling = MissingMemberHandling.Ignore,
            NullValueHandling = NullValueHandling.Ignore,
        };

        readonly List<string> _undo = new List<string>();

        public BoardState State { get; private set; }

        /// <summary>Raised after every change, so the screen can redraw and save.</summary>
        public event Action Changed;

        public Board() : this(11, Formations.Default(11)) { }

        public Board(int format, string formation)
        {
            State = new BoardState();
            Build(format, formation);
        }

        public float Width => Formations.Width(State.format);
        public float Length => Formations.Length(State.format);
        public bool CanUndo => _undo.Count > 0;
        public IReadOnlyList<BoardPlayer> Home => State.home;
        public IReadOnlyList<BoardPlayer> Away => State.away;
        public IReadOnlyList<BenchPlayer> Bench => State.bench;

        /// <summary>A sub dropped within this distance (metres) of one of our players replaces that player.
        /// Generous on purpose, so it works without zooming in.</summary>
        public float SnapRadius => Math.Max(7f, 13f * Width / 68f);

        // ---------- Undo ----------

        /// <summary>Remembers the current state so the next change can be undone.
        /// Called once at the start of a drag, not on every move.</summary>
        public void BeginChange()
        {
            _undo.Add(JsonConvert.SerializeObject(State, Json));
            if (_undo.Count > MaxUndo) _undo.RemoveAt(0);
        }

        public bool Undo()
        {
            if (_undo.Count == 0) return false;
            string last = _undo[_undo.Count - 1];
            _undo.RemoveAt(_undo.Count - 1);
            State = JsonConvert.DeserializeObject<BoardState>(last, Json);
            Notify();
            return true;
        }

        void Notify() => Changed?.Invoke();

        // ---------- Format and formation ----------

        /// <summary>Changes the team size. Players get the new format's first formation and default names.</summary>
        public void SetFormat(int format)
        {
            if (!Formations.IsFormat(format)) throw new ArgumentException("Unknown team size: " + format);
            if (format == State.format) return;
            BeginChange();
            Build(format, Formations.Default(format));
            Notify();
        }

        /// <summary>Moves everyone into a new shape. Names and numbers stay with their players.</summary>
        public void SetFormation(string formation)
        {
            if (!Formations.Has(State.format, formation)) throw new ArgumentException("Unknown formation: " + formation);
            if (formation == State.formation) return;
            BeginChange();
            Place(formation);
            Notify();
        }

        /// <summary>Puts everyone back on their spot in the current formation, keeping names and numbers.</summary>
        public void ResetShape()
        {
            BeginChange();
            Place(State.formation);
            State.ballX = Width / 2f;
            State.ballY = Length / 2f;
            Notify();
        }

        void Build(int format, string formation)
        {
            bool showOpponent = State.showOpponent;
            State = new BoardState { format = format, formation = formation, showOpponent = showOpponent };
            List<Vec2> shape = Formations.Shape(format, formation);
            for (int i = 0; i < shape.Count; i++)
            {
                bool gk = i == 0;
                State.home.Add(new BoardPlayer
                {
                    id = "h" + i, side = BoardSide.Home, keeper = gk, number = i + 1,
                    name = Formations.PositionLabel(shape[i], gk)
                });
                State.away.Add(new BoardPlayer { id = "a" + i, side = BoardSide.Away, keeper = gk, number = i + 1 });
            }
            for (int i = 0; i < DefaultBenchSize; i++)
                State.bench.Add(new BenchPlayer { number = shape.Count + 1 + i, name = "Sub " + (i + 1) });
            Place(formation);
            State.ballX = Width / 2f;
            State.ballY = Length / 2f;
        }

        void Place(string formation)
        {
            State.formation = formation;
            List<Vec2> shape = Formations.Shape(State.format, formation);
            for (int i = 0; i < shape.Count && i < State.home.Count; i++)
            {
                State.home[i].x = shape[i].x * Width;
                State.home[i].y = shape[i].y * Length;
                // The opponent mirrors our shape and attacks towards our goal.
                State.away[i].x = (1f - shape[i].x) * Width;
                State.away[i].y = (1f - shape[i].y) * Length;
            }
        }

        // ---------- Players ----------

        public BoardPlayer Find(string id)
        {
            foreach (BoardPlayer p in State.home) if (p.id == id) return p;
            foreach (BoardPlayer p in State.away) if (p.id == id) return p;
            return null;
        }

        /// <summary>Moves a player, keeping them on the pitch or just outside it. Call <see cref="BeginChange"/> first.</summary>
        public void MovePlayer(string id, float x, float y)
        {
            BoardPlayer p = Find(id);
            if (p == null) return;
            p.x = Clamp(x, -RunOff, Width + RunOff);
            p.y = Clamp(y, -RunOff, Length + RunOff);
            Notify();
        }

        public void MoveBall(float x, float y)
        {
            State.ballX = Clamp(x, -RunOff, Width + RunOff);
            State.ballY = Clamp(y, -RunOff, Length + RunOff);
            Notify();
        }

        public bool SetNumber(string id, int number)
        {
            BoardPlayer p = Find(id);
            if (p == null || number < 0 || number > 99 || p.number == number) return false;
            BeginChange();
            p.number = number;
            Notify();
            return true;
        }

        public bool SetName(string id, string name)
        {
            BoardPlayer p = Find(id);
            name = Clean(name);
            if (p == null || name.Length == 0 || p.name == name) return false;
            BeginChange();
            p.name = name;
            Notify();
            return true;
        }

        public void SetShowOpponent(bool show)
        {
            if (State.showOpponent == show) return;
            State.showOpponent = show;
            Notify();
        }

        /// <summary>The nearest of our players to a point, or null when none is within <paramref name="maxDistance"/> metres.</summary>
        public BoardPlayer NearestHome(float x, float y, float maxDistance)
        {
            BoardPlayer best = null;
            float bestD = maxDistance;
            foreach (BoardPlayer p in State.home)
            {
                float d = (float)Math.Sqrt((p.x - x) * (p.x - x) + (p.y - y) * (p.y - y));
                if (d <= bestD) { bestD = d; best = p; }
            }
            return best;
        }

        // ---------- Bench ----------

        /// <summary>The sub comes on in the player's spot; the player goes to the bench in the sub's place.</summary>
        public bool SwapSub(int benchIndex, string playerId)
        {
            BoardPlayer p = Find(playerId);
            if (p == null || p.side != BoardSide.Home || benchIndex < 0 || benchIndex >= State.bench.Count) return false;
            BeginChange();
            BenchPlayer sub = State.bench[benchIndex];
            State.bench[benchIndex] = new BenchPlayer { number = p.number, name = p.name };
            p.number = sub.number;
            p.name = sub.name;
            Notify();
            return true;
        }

        public bool SetBench(int index, int number, string name)
        {
            if (index < 0 || index >= State.bench.Count) return false;
            BenchPlayer b = State.bench[index];
            name = Clean(name);
            bool numberOk = number >= 0 && number <= 99 && number != b.number;
            bool nameOk = name.Length > 0 && name != b.name;
            if (!numberOk && !nameOk) return false;
            BeginChange();
            if (numberOk) b.number = number;
            if (nameOk) b.name = name;
            Notify();
            return true;
        }

        /// <summary>Adds a sub with the lowest free shirt number from 12 up. Returns its index.</summary>
        public int AddSub()
        {
            BeginChange();
            var used = new HashSet<int>();
            foreach (BoardPlayer p in State.home) used.Add(p.number);
            foreach (BenchPlayer b in State.bench) used.Add(b.number);
            int n = 12;
            while (used.Contains(n) && n < 99) n++;
            State.bench.Add(new BenchPlayer { number = n, name = "Sub " + (State.bench.Count + 1) });
            Notify();
            return State.bench.Count - 1;
        }

        public bool RemoveSub(int index)
        {
            if (index < 0 || index >= State.bench.Count) return false;
            BeginChange();
            State.bench.RemoveAt(index);
            Notify();
            return true;
        }

        // ---------- Saving ----------

        public string ToJson() => JsonConvert.SerializeObject(State, Json);

        /// <summary>Reads a saved board. Anything unreadable or inconsistent gives a fresh default board,
        /// so a bad save can never stop the app from starting.</summary>
        public static Board FromJson(string json)
        {
            try
            {
                if (!string.IsNullOrWhiteSpace(json))
                {
                    BoardState s = JsonConvert.DeserializeObject<BoardState>(json, Json);
                    if (s != null && s.version == 1 && Formations.Has(s.format, s.formation)
                        && s.home != null && s.away != null && s.bench != null
                        && s.home.Count == Formations.Shape(s.format, s.formation).Count && s.away.Count == s.home.Count)
                    {
                        var board = new Board(s.format, s.formation);
                        board.State = s;
                        return board;
                    }
                }
            }
            catch (JsonException)
            {
            }
            return new Board();
        }

        static float Clamp(float v, float min, float max) => v < min ? min : v > max ? max : v;

        static string Clean(string s)
        {
            s = (s ?? "").Trim();
            return s.Length > 18 ? s.Substring(0, 18) : s;
        }
    }
}
