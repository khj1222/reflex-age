using System;
using System.Collections.Generic;
using UnityEngine;

namespace Reflex
{
    static class Boot
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Start()
        {
            var go = new GameObject("Reflex");
            UnityEngine.Object.DontDestroyOnLoad(go);
            go.AddComponent<Game>();
        }
    }

    static class Args
    {
        static readonly string[] A = Environment.GetCommandLineArgs();
        public static bool Has(string k) => Array.IndexOf(A, k) >= 0;
        public static string Get(string k, string def)
        {
            int i = Array.IndexOf(A, k);
            return i >= 0 && i + 1 < A.Length ? A[i + 1] : def;
        }
        public static float F(string k, float def) =>
            float.Parse(Get(k, def.ToString(System.Globalization.CultureInfo.InvariantCulture)), System.Globalization.CultureInfo.InvariantCulture);
        public static string BoardPath =>
            Get("-board", System.IO.Path.Combine(Application.persistentDataPath, "leaderboard.json"));
    }

    static class Pal
    {
        public static readonly Color Bg = new Color(0.05f, 0.08f, 0.14f);
        public static readonly Color Panel = new Color(0.09f, 0.14f, 0.23f);
        public static readonly Color Sky = new Color(0.45f, 0.82f, 1f);
        public static readonly Color Go = new Color(0.2f, 0.85f, 0.45f);
        public static readonly Color Stop = new Color(0.95f, 0.27f, 0.3f);
        public static readonly Color Gold = new Color(1f, 0.84f, 0.35f);
        public static readonly Color Dim = new Color(1f, 1f, 1f, 0.6f);
        public static readonly Color Faint = new Color(1f, 1f, 1f, 0.38f);
        public static readonly Color Ink = new Color(0.04f, 0.07f, 0.13f);
        public static readonly Color Line = new Color(1f, 1f, 1f, 0.08f);
        public static readonly Color PanelA = new Color(0.08f, 0.13f, 0.22f, 0.88f);
    }

    /// Simulated player used for headless runs (balance + soak). Times in seconds.
    class BotProfile
    {
        public float React = 0.27f, ReactSd = 0.04f, Aim = 0.65f, AimSd = 0.15f, AimMiss = 0.08f;
        public float FalseStart = 0.05f, Inhibit = 0.8f, TimingSd = 0.045f, Find = 1.4f, FindSd = 0.5f, WrongTile = 0.1f;
        public static BotProfile Make(string kind)
        {
            switch (kind)
            {
                case "pro": return new BotProfile { React = 0.19f, ReactSd = 0.02f, Aim = 0.42f, AimSd = 0.08f, AimMiss = 0.03f, FalseStart = 0.03f, Inhibit = 0.95f, TimingSd = 0.02f, Find = 0.8f, FindSd = 0.25f, WrongTile = 0.03f };
                case "slow": return new BotProfile { React = 0.4f, ReactSd = 0.07f, Aim = 1.0f, AimSd = 0.25f, AimMiss = 0.15f, FalseStart = 0.08f, Inhibit = 0.6f, TimingSd = 0.09f, Find = 2.4f, FindSd = 0.8f, WrongTile = 0.2f };
                default: return new BotProfile();
            }
        }
    }

    /// One micro-test. Coordinates are in a virtual 1920x1080 canvas.
    abstract class Test
    {
        public abstract string Name { get; }
        public abstract string Hint { get; }
        public float Score01;     // 0..1 for the result card
        public string Stat = "";  // human-readable measurement
        public bool Done;
        public bool TimedOut;     // hit the hard cap (walk-away guard)
        protected const float Cap = 15f;
        // bot plan: when (game time) and where to click
        public float BotAt = float.MaxValue;
        public Vector2 BotPos;
        public abstract void Begin(Game g);
        public abstract void Step(Game g, float now, bool click, Vector2 p);
        public abstract void Draw(Game g, float now);
        protected static readonly Rect Area = new Rect(160, 170, 1600, 760);
        protected void Plan(float at, Vector2 pos) { BotAt = at; BotPos = pos; }
        protected void NoPlan() { BotAt = float.MaxValue; }
    }

    class GoTest : Test
    {
        public override string Name => "GO!";
        public override string Hint => "Wait for GREEN, then click as fast as you can";
        enum S { Wait, Go, Shown, TooSoon }
        S _s; float _until, _goAt; int _trial, _false; readonly List<float> _rts = new List<float>(); float _lastRt;

        public override void Begin(Game g) { _trial = 0; _false = 0; _rts.Clear(); Arm(g, g.Now); }

        void Arm(Game g, float now)
        {
            _s = S.Wait;
            _until = now + g.Rand(1.2f, 2.8f);
            var b = g.Bot;
            if (b != null && g.Chance(b.FalseStart)) Plan(now + g.Rand(0.4f, 1.1f), Area.center);
            else if (b != null) Plan(_until + Mathf.Max(0.12f, g.Gauss(b.React, b.ReactSd)), Area.center);
        }

        public override void Step(Game g, float now, bool click, Vector2 p)
        {
            switch (_s)
            {
                case S.Wait:
                    if (click) { _false++; _s = S.TooSoon; _until = now + 0.9f; NoPlan(); Sfx.Play(Sfx.Lose, 0.5f); g.Shake(14f); }
                    else if (now >= _until) { _s = S.Go; _goAt = now; Sfx.Play(Sfx.Fix, 0.35f); }
                    break;
                case S.Go:
                    if (click || now - _goAt > 1.5f)
                    {
                        _lastRt = click ? now - _goAt : 1.5f;
                        _rts.Add(_lastRt); _trial++;
                        _s = S.Shown; _until = now + 0.65f; NoPlan();
                        Sfx.Play(Sfx.Hit, 0.6f);
                        if (click) g.Burst(Area.center, _lastRt < 0.25f ? Pal.Gold : Color.white, 260f);
                    }
                    break;
                case S.Shown:
                    if (now >= _until) { if (_trial >= 3) Finish(); else Arm(g, now); }
                    break;
                case S.TooSoon:
                    if (now >= _until) Arm(g, now);
                    break;
            }
        }

        void Finish()
        {
            _rts.Sort();
            float med = _rts[_rts.Count / 2] * 1000f;
            Score01 = Mathf.Clamp01((420f - med) / 250f - 0.1f * _false);
            Stat = $"{med:0} ms" + (_false > 0 ? $"  ({_false} too soon)" : "");
            Done = true;
        }

        public override void Draw(Game g, float now)
        {
            var big = new Rect(Area.x, Area.y + 200, Area.width, 240);
            var sub = new Rect(Area.x, Area.y + 450, Area.width, 70);
            switch (_s)
            {
                case S.Wait:
                    g.Card(Area, Pal.Stop);
                    g.Label(big, "WAIT...", 200, Color.white, F.Head, TextAnchor.MiddleCenter, true);
                    g.Label(sub, "for green", 48, new Color(1, 1, 1, 0.8f), F.Bold);
                    break;
                case S.Go:
                    g.Card(Area, Pal.Go);
                    g.Label(big, "CLICK!", 220, Color.white, F.Head, TextAnchor.MiddleCenter, true);
                    break;
                case S.Shown:
                    g.Card(Area, Pal.PanelA);
                    bool fast = _lastRt < 0.25f;
                    g.Label(big, $"{_lastRt * 1000f:0} ms", 200, fast ? Pal.Gold : Color.white, F.Head, TextAnchor.MiddleCenter, true);
                    g.Label(sub, fast ? "lightning!" : _lastRt < 0.32f ? "solid" : "keep going", 48, Pal.Dim, F.Bold);
                    break;
                case S.TooSoon:
                    g.Card(Area, Pal.PanelA);
                    g.Label(big, "TOO SOON!", 200, Pal.Stop, F.Head, TextAnchor.MiddleCenter, true);
                    g.Label(sub, "wait for green", 48, Pal.Dim, F.Bold);
                    break;
            }
            g.Counter($"try {Mathf.Min(_trial + 1, 3)} / 3");
        }
    }

    class FlickTest : Test
    {
        public override string Name => "FLICK";
        public override string Hint => "Click each target as fast as you can";
        const int Count = 8; const float R = 48f;
        const float MissTime = 1.1f; // an unhit target costs the zero-score time, so timing out never pays
        int _i, _miss; float _shownAt, _sum, _begunAt; Vector2 _pos;

        public override void Begin(Game g) { _i = 0; _miss = 0; _sum = 0; _begunAt = g.Now; Next(g, g.Now); }

        void Next(Game g, float now)
        {
            var prev = _pos;
            do _pos = new Vector2(g.Rand(Area.xMin + 80, Area.xMax - 80), g.Rand(Area.yMin + 80, Area.yMax - 80));
            while (_i > 0 && (_pos - prev).magnitude < 300f);
            _shownAt = now;
            var b = g.Bot;
            if (b != null)
            {
                bool miss = g.Chance(b.AimMiss);
                Plan(now + Mathf.Max(0.18f, g.Gauss(b.Aim, b.AimSd)) * (miss ? 0.7f : 1f), miss ? _pos + new Vector2(R * 1.6f, 0) : _pos);
            }
        }

        public override void Step(Game g, float now, bool click, Vector2 p)
        {
            if (now - _begunAt > Cap)
            {
                int left = Count - _i;
                _miss += left; _sum += left * MissTime;
                TimedOut = true; NoPlan(); Finish();
                return;
            }
            if (!click) return;
            if ((p - _pos).magnitude <= R * 1.15f)
            {
                _sum += now - _shownAt; _i++;
                Sfx.Play(Sfx.Hit, 0.7f);
                g.Burst(_pos, Pal.Gold, 110f);
                if (_i >= Count) { Finish(); return; }
                Next(g, now);
            }
            else
            {
                _miss++; g.Shake(6f);
                var b = g.Bot;
                if (b != null) Plan(now + Mathf.Max(0.15f, g.Gauss(b.Aim * 0.5f, b.AimSd)), _pos);
            }
        }

        void Finish()
        {
            float avg = (_sum / Count) * 1000f + _miss * 250f / Count;
            Score01 = Mathf.Clamp01((1100f - avg) / 750f);
            Stat = $"{avg:0} ms / target" + (_miss > 0 ? $"  ({_miss} missed)" : "");
            Done = true;
        }

        public override void Draw(Game g, float now)
        {
            g.Card(Area, Pal.PanelA);
            float k = Mathf.Clamp01((now - _shownAt) / 0.12f);
            float r = R * (0.55f + 0.45f * (1f - (1f - k) * (1f - k)));
            g.Glow(_pos, r * 2.2f, new Color(1f, 0.3f, 0.3f, 0.18f));
            g.Disc(_pos + new Vector2(0, 6), r * 1.02f, new Color(0, 0, 0, 0.35f));
            g.Disc(_pos, r, Color.white);
            g.Disc(_pos, r * 0.84f, Pal.Stop);
            g.Disc(_pos, r * 0.58f, Color.white);
            g.Disc(_pos, r * 0.32f, Pal.Stop);
            g.Counter($"{_i} / {Count}");
        }
    }

    class FakeTest : Test
    {
        public override string Name => "FAKE-OUT";
        public override string Hint => "Click the GREEN circle - never the RED square";
        const int Count = 10; const float Window = 0.85f;
        bool[] _go; int _i, _correct, _early, _hits; float _rtSum, _until, _shownAt; bool _showing; string _fb; float _fbUntil; Color _fbC;

        public override void Begin(Game g)
        {
            _go = new bool[Count];
            for (int k = 0; k < Count; k++) _go[k] = true;
            int reds = 0;
            while (reds < 3) { int k = 1 + (int)g.Rand(0, Count - 1); if (_go[k]) { _go[k] = false; reds++; } }
            _i = 0; _correct = 0; _early = 0; _hits = 0; _rtSum = 0;
            Gap(g, g.Now);
        }

        void Gap(Game g, float now) { _showing = false; _until = now + g.Rand(0.45f, 1.0f); NoPlan(); }

        void Show(Game g, float now)
        {
            _showing = true; _shownAt = now; _until = now + Window;
            var b = g.Bot;
            if (b == null) return;
            if (_go[_i] || !g.Chance(b.Inhibit)) Plan(now + Mathf.Max(0.15f, g.Gauss(b.React + 0.06f, b.ReactSd)), new Vector2(960, 550));
            else NoPlan();
        }

        void Feedback(string t, Color c, float now) { _fb = t; _fbC = c; _fbUntil = now + 0.35f; }

        public override void Step(Game g, float now, bool click, Vector2 p)
        {
            if (!_showing)
            {
                if (click) { _early++; Feedback("too early", Pal.Stop, now); }
                if (now >= _until) Show(g, now);
                return;
            }
            bool go = _go[_i];
            if (click)
            {
                if (go) { _correct++; _hits++; _rtSum += now - _shownAt; Feedback($"{(now - _shownAt) * 1000:0} ms", Pal.Go, now); Sfx.Play(Sfx.Hit, 0.6f); g.Burst(new Vector2(960, 550), Pal.Go, 230f); }
                else { Feedback("FAKE!", Pal.Stop, now); Sfx.Play(Sfx.Lose, 0.5f); g.Shake(14f); }
                Advance(g, now);
            }
            else if (now >= _until)
            {
                if (!go) { _correct++; Feedback("nice hold", Pal.Gold, now); }
                else Feedback("too slow", Pal.Stop, now);
                Advance(g, now);
            }
        }

        void Advance(Game g, float now)
        {
            _i++;
            if (_i >= Count) { Finish(); return; }
            Gap(g, now);
        }

        void Finish()
        {
            float acc = _correct / (float)Count;
            float rt = _hits > 0 ? _rtSum / _hits * 1000f : 999f;
            float rtS = Mathf.Clamp01((600f - rt) / 350f);
            Score01 = Mathf.Clamp01(acc * 0.6f + rtS * 0.4f - 0.05f * _early);
            Stat = $"{_correct}/{Count} right, {rt:0} ms";
            Done = true;
        }

        public override void Draw(Game g, float now)
        {
            g.Card(Area, Pal.PanelA);
            var c = new Vector2(960, 550);
            if (_showing)
            {
                float k = Mathf.Clamp01((now - _shownAt) / 0.08f);
                float s = 0.8f + 0.2f * k;
                if (_go[_i])
                {
                    g.Glow(c, 330 * s, new Color(Pal.Go.r, Pal.Go.g, Pal.Go.b, 0.25f));
                    g.Disc(c, 150 * s, Pal.Go);
                }
                else
                {
                    g.Glow(c, 330 * s, new Color(Pal.Stop.r, Pal.Stop.g, Pal.Stop.b, 0.25f));
                    g.Round(new Rect(c.x - 140 * s, c.y - 140 * s, 280 * s, 280 * s), Pal.Stop, 28);
                }
            }
            else
            {
                g.Round(new Rect(c.x - 30, c.y - 4, 60, 8), Pal.Faint, 4);
                g.Round(new Rect(c.x - 4, c.y - 30, 8, 60), Pal.Faint, 4);
            }
            if (now < _fbUntil)
            {
                float a = Mathf.Clamp01((_fbUntil - now) / 0.12f);
                g.Label(new Rect(Area.x, Area.y + 40, Area.width, 100), _fb, 72, new Color(_fbC.r, _fbC.g, _fbC.b, a), F.Head, TextAnchor.MiddleCenter, true);
            }
            g.Counter($"{Mathf.Min(_i + 1, Count)} / {Count}");
        }
    }

    class TimingTest : Test
    {
        public override string Name => "TIMING";
        public override string Hint => "Click when the bar hits the gold line";
        const int Count = 4; const float X0 = 260, X1 = 1660;
        int _i; float _start, _speed, _target, _errSum, _lastErr, _pause;

        public override void Begin(Game g) { _i = 0; _errSum = 0; Next(g, g.Now); }

        void Next(Game g, float now)
        {
            _start = now + 0.35f;
            float traverse = new[] { 1.5f, 1.25f, 1.05f, 0.9f }[_i];
            _speed = (X1 - X0) / traverse;
            _target = g.Rand(X0 + 500, X1 - 150);
            _pause = 0;
            var b = g.Bot;
            if (b != null) Plan(_start + (_target - X0) / _speed + g.Gauss(0, b.TimingSd), Vector2.zero);
        }

        float X(float now) => X0 + Mathf.Max(0, now - _start) * _speed;

        public override void Step(Game g, float now, bool click, Vector2 p)
        {
            if (_pause > 0)
            {
                if (now >= _pause) { _i++; if (_i >= Count) Finish(); else Next(g, now); }
                return;
            }
            if (now < _start) return;
            float x = X(now);
            if (click || x >= X1)
            {
                _lastErr = click ? Mathf.Abs(x - _target) / _speed : 0.3f;
                _lastXAtClick = Mathf.Min(x, X1);
                _errSum += _lastErr;
                _pause = now + 0.6f;
                NoPlan();
                Sfx.Play(_lastErr < 0.02f ? Sfx.Fix : Sfx.Hit, 0.6f);
                g.Burst(new Vector2(_lastXAtClick, 550), _lastErr < 0.02f ? Pal.Gold : Color.white, _lastErr < 0.02f ? 160f : 90f);
            }
        }

        void Finish()
        {
            float err = _errSum / Count * 1000f;
            Score01 = Mathf.Clamp01((120f - err) / 110f);
            Stat = $"{err:0} ms off";
            Done = true;
        }

        public override void Draw(Game g, float now)
        {
            g.Card(Area, Pal.PanelA);
            g.Round(new Rect(X0 - 20, 520, X1 - X0 + 40, 60), new Color(0, 0, 0, 0.35f), 30);
            for (float tx = X0; tx <= X1 + 1; tx += (X1 - X0) / 14f) g.Round(new Rect(tx - 1.5f, 600, 3, 14), Pal.Line, 1);
            g.Glow(new Vector2(_target, 550), 120, new Color(Pal.Gold.r, Pal.Gold.g, Pal.Gold.b, 0.3f));
            g.Round(new Rect(_target - 6, 470, 12, 160), Pal.Gold, 6);
            float x = _pause > 0 ? _lastXAtClick : Mathf.Min(X(now), X1);
            g.Glow(new Vector2(x, 550), 70, new Color(1, 1, 1, 0.2f));
            g.Round(new Rect(x - 9, 494, 18, 112), Color.white, 9);
            if (_pause > 0)
            {
                bool good = _lastErr < 0.02f;
                g.Label(new Rect(Area.x, 300, Area.width, 120), $"{_lastErr * 1000:0} ms", 96, good ? Pal.Gold : Color.white, F.Head, TextAnchor.MiddleCenter, true);
                g.Label(new Rect(Area.x, 690, Area.width, 60), good ? "perfect!" : _lastErr < 0.05f ? "close" : "off the line", 40, Pal.Dim, F.Bold);
            }
            g.Counter($"{Mathf.Min(_i + 1, Count)} / {Count}" + (_i > 0 ? "  ·  faster" : ""));
        }
        float _lastXAtClick;
    }

    class SpotTest : Test
    {
        public override string Name => "SPOT IT";
        public override string Hint => "Click the one tile that is a different shade";
        const int Rounds = 5;
        static readonly int[] N = { 4, 5, 5, 6, 6 };
        static readonly float[] Delta = { 0.2f, 0.15f, 0.12f, 0.09f, 0.075f };
        const float MissTime = 3f; // an unfound tile costs the zero-score time, so timing out never pays
        int _r, _odd, _wrong; float _shownAt, _sum, _begunAt; Color _base, _oddC; float _flash;

        public override void Begin(Game g) { _r = 0; _sum = 0; _wrong = 0; _begunAt = g.Now; Next(g, g.Now); }

        Rect Cell(int k)
        {
            int n = N[_r]; float size = 640f / n;
            float x0 = 960 - 320, y0 = 550 - 320;
            return new Rect(x0 + (k % n) * size + 4, y0 + (k / n) * size + 4, size - 8, size - 8);
        }

        void Next(Game g, float now)
        {
            int n = N[_r];
            _odd = (int)g.Rand(0, n * n - 0.001f);
            float h = g.Rand(0, 1), s = 0.55f, v = 0.7f;
            _base = Color.HSVToRGB(h, s, v);
            _oddC = Color.HSVToRGB(h, s, v + Delta[_r] * (g.Chance(0.5f) ? 1 : -1));
            _shownAt = now;
            var b = g.Bot;
            if (b != null)
            {
                bool wrong = g.Chance(b.WrongTile);
                int k = wrong ? (_odd + 1) % (n * n) : _odd;
                Plan(now + Mathf.Max(0.3f, g.Gauss(b.Find, b.FindSd)), Cell(k).center);
            }
        }

        public override void Step(Game g, float now, bool click, Vector2 p)
        {
            if (now - _begunAt > Cap)
            {
                int left = Rounds - _r;
                _wrong += left; _sum += left * MissTime;
                TimedOut = true; NoPlan(); Finish();
                return;
            }
            if (!click) return;
            int n = N[_r];
            for (int k = 0; k < n * n; k++)
            {
                if (!Cell(k).Contains(p)) continue;
                if (k == _odd)
                {
                    _sum += now - _shownAt;
                    g.Burst(Cell(k).center, Pal.Gold, Cell(k).width * 0.9f);
                    _r++;
                    Sfx.Play(Sfx.Hit, 0.7f);
                    if (_r >= Rounds) { Finish(); return; }
                    Next(g, now);
                }
                else
                {
                    _wrong++; _sum += 0.7f; _flash = now + 0.25f; g.Shake(8f);
                    Sfx.Play(Sfx.Lose, 0.4f);
                    var b = g.Bot;
                    if (b != null) Plan(now + Mathf.Max(0.3f, g.Gauss(b.Find * 0.5f, b.FindSd)), Cell(_odd).center);
                }
                return;
            }
        }

        void Finish()
        {
            float avg = _sum / Rounds * 1000f;
            Score01 = Mathf.Clamp01((3000f - avg) / 2300f);
            Stat = $"{avg / 1000f:0.00} s / find" + (_wrong > 0 ? $"  ({_wrong} wrong)" : "");
            Done = true;
        }

        public override void Draw(Game g, float now)
        {
            g.Card(Area, now < _flash ? new Color(0.32f, 0.1f, 0.13f, 0.92f) : Pal.PanelA);
            int n = N[Mathf.Min(_r, Rounds - 1)];
            if (_r >= Rounds) return;
            float pop = Mathf.Clamp01((now - _shownAt) / 0.12f);
            for (int k = 0; k < n * n; k++)
            {
                var c = Cell(k); float sh = (1f - pop) * c.width * 0.15f;
                g.Round(new Rect(c.x + sh, c.y + sh, c.width - 2 * sh, c.height - 2 * sh), k == _odd ? _oddC : _base, 14);
            }
            g.Counter($"{_r + 1} / {Rounds}");
        }
    }

    public partial class Game : MonoBehaviour
    {
        enum Stage { Title, Intro, Test, Result }
        Stage _stage = Stage.Title;
        float _stageAt;
        public float Now { get; private set; }

        Test[] _tests;
        int _ti;
        int _score, _age;
        float _mean;

        Leaderboard _board;
        ScoreEntry _last;
        int _lastRank;
        readonly char[] _initials = { 'A', 'A', 'A' };
        int _slot;
        bool _saved, _overButton;

        // headless runs
        internal BotProfile Bot;
        bool _auto; int _autoRounds, _round, _autoSpeed = 1; string _botKind;
        string _shotPath; string _shotStage; bool _shotDone;
        System.Random _rng = new System.Random();
        float _quitHold;

        Texture2D _disc, _ring, _sky, _soft;

        // juice: hit bursts, screen shake, result reveal
        struct Fx { public Vector2 P; public float T0, R; public Color C; }
        const float FxLife = 0.45f, RevealAt = 1.1f;
        readonly List<Fx> _fx = new List<Fx>();
        float _shakeUntil, _shakeAmp;
        float _resultAt; bool _revealed, _newBest;

        void Awake()
        {
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = 240; // low input latency for timing tests
            _board = new Leaderboard(Args.BoardPath);
            _auto = Args.Has("-autoplay");
            if (_auto)
            {
                _autoRounds = int.Parse(Args.Get("-autoplay", "3"));
                _botKind = Args.Get("-bot", "avg");
                Bot = BotProfile.Make(_botKind);
                _autoSpeed = Mathf.Max(1, int.Parse(Args.Get("-speed", "1")));
                _shotPath = Args.Get("-shot", null);
                _shotStage = Args.Get("-shotstage", "result");
                _shotsDir = Args.Get("-shots", null);
                if (_shotsDir != null) System.IO.Directory.CreateDirectory(_shotsDir);
                if (_shotPath != null || _shotsDir != null) _autoSpeed = 1;
                _rng = new System.Random(int.Parse(Args.Get("-seed", "1")));
                Debug.Log($"[AUTO] rounds={_autoRounds} bot={_botKind} speed={_autoSpeed}");
            }
            Sfx.Init(gameObject, !_auto);
            var cam = new GameObject("Camera").AddComponent<Camera>();
            cam.gameObject.AddComponent<AudioListener>(); // without a listener Unity plays no sound
            cam.transform.SetParent(transform, false);
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Pal.Bg;
            _disc = MakeDisc(128);
            _ring = MakeRing(128, 0.16f);
            _sky = MakeSky(256);
            _soft = MakeSoft(128);
            if (!_auto) Cursor.SetCursor(MakeCrosshair(32), new Vector2(16, 16), CursorMode.Auto);
        }

        /// Disc with a soft radial falloff, for clouds.
        static Texture2D MakeSoft(int n)
        {
            var t = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            float r = n / 2f;
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float d = Mathf.Clamp01(new Vector2(x + 0.5f - r, y + 0.5f - r).magnitude / r);
                    t.SetPixel(x, y, new Color(1, 1, 1, Mathf.SmoothStep(1f, 0f, d)));
                }
            t.Apply();
            return t;
        }

        /// Hardware crosshair cursor (no extra frame of latency): white cross with a dark outline and a centre gap.
        static Texture2D MakeCrosshair(int n)
        {
            var t = new Texture2D(n, n, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
            int c = n / 2;
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    int dx = Mathf.Abs(x - c), dy = Mathf.Abs(y - c);
                    bool arm = (dx <= 1 && dy >= 4 && dy <= 13) || (dy <= 1 && dx >= 4 && dx <= 13) || (dx <= 1 && dy <= 1);
                    bool edge = !arm && ((dx <= 2 && dy >= 3 && dy <= 14) || (dy <= 2 && dx >= 3 && dx <= 14) || (dx <= 2 && dy <= 2));
                    t.SetPixel(x, y, arm ? Color.white : edge ? new Color(0.02f, 0.04f, 0.09f, 0.9f) : Color.clear);
                }
            t.Apply();
            return t;
        }

        internal void Burst(Vector2 p, Color c, float r) { if (_fx.Count < 32) _fx.Add(new Fx { P = p, T0 = Now, R = r, C = c }); }
        internal void Shake(float amp) { _shakeAmp = amp; _shakeUntil = Now + 0.25f; }

        // ---- helpers for tests
        internal float Rand(float a, float b) => a + (float)_rng.NextDouble() * (b - a);
        internal bool Chance(float p) => _rng.NextDouble() < p;
        internal float Gauss(float m, float sd)
        {
            double u1 = 1.0 - _rng.NextDouble(), u2 = _rng.NextDouble();
            return m + sd * (float)(Math.Sqrt(-2.0 * Math.Log(u1)) * Math.Sin(2.0 * Math.PI * u2));
        }

        static Texture2D MakeDisc(int n)
        {
            var t = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            float r = n / 2f;
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float d = new Vector2(x + 0.5f - r, y + 0.5f - r).magnitude;
                    t.SetPixel(x, y, new Color(1, 1, 1, Mathf.Clamp01(r - d)));
                }
            t.Apply();
            return t;
        }

        static Texture2D MakeRing(int n, float thick)
        {
            var t = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            float r = n / 2f, w = r * thick;
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float d = new Vector2(x + 0.5f - r, y + 0.5f - r).magnitude;
                    t.SetPixel(x, y, new Color(1, 1, 1, Mathf.Clamp01(r - d) * Mathf.Clamp01(d - (r - w))));
                }
            t.Apply();
            return t;
        }

        /// Vertical night-to-dawn sky. Row 0 is the bottom of the screen.
        static Texture2D MakeSky(int h)
        {
            var t = new Texture2D(1, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            var top = new Color(0.03f, 0.05f, 0.11f);
            var mid = new Color(0.06f, 0.11f, 0.22f);
            var low = new Color(0.10f, 0.22f, 0.36f);
            for (int y = 0; y < h; y++)
            {
                float k = y / (h - 1f);
                t.SetPixel(0, y, k < 0.35f ? Color.Lerp(low, mid, k / 0.35f) : Color.Lerp(mid, top, (k - 0.35f) / 0.65f));
            }
            t.Apply();
            return t;
        }

        // ---- flow

        void StartRun()
        {
            _tests = new Test[] { new GoTest(), new FlickTest(), new FakeTest(), new TimingTest(), new SpotTest() };
            _ti = 0;
            _round++;
            _saved = false; _slot = 0; _initials[0] = _initials[1] = _initials[2] = 'A';
            _lastClickAt = Now;
            ToStage(Stage.Intro);
        }

        void ToStage(Stage s) { _stage = s; _stageAt = Now; }

        void FinishRun()
        {
            float sum = 0; foreach (var t in _tests) sum += t.Score01;
            _mean = sum / _tests.Length;
            _score = Mathf.RoundToInt(_mean * 1000f);
            _age = Mathf.Clamp(Mathf.RoundToInt(18f + (1f - _mean) * 45f), 16, 75);
            _newBest = _board.CountToday() > 0 && _score > _board.Top(Leaderboard.Today, 1)[0].score;
            _lastRank = _board.RankFor(_score);
            ToStage(Stage.Result);
            _resultAt = Now; _revealed = false;
            Sfx.Play(Sfx.Fix, 0.5f);
            if (_auto)
            {
                var parts = new List<string>();
                foreach (var t in _tests) parts.Add($"{t.Name}={t.Score01:F2}({t.Stat})" + (t.TimedOut ? "[CAP]" : ""));
                Debug.Log($"[ROUND] {_round} bot={_botKind} len={Now - _runStart:F1}s score={_score} age={_age} " + string.Join(" ", parts) +
                          $" objs={FindObjectsByType<Transform>().Length} mem={GC.GetTotalMemory(false) / 1024}KB");
            }
        }

        float _runStart;
        float _lastClickAt;
        const float IdleQuit = 20f; // no click this long mid-run: player walked away, back to title unsaved

        void SaveScore(string name)
        {
            if (_saved) return;
            _saved = true;
            _last = new ScoreEntry { name = name, score = _score, kills = _age, held = _mean >= 0.85f, day = Leaderboard.Today, time = DateTime.Now.ToString("HH:mm:ss") };
            _lastRank = _board.Add(_last);
            _stageAt = Now;
        }

        // ---- input

        Vector2 ToVirtual(Vector2 screenGui) => (screenGui - _offset) / _scale;

        bool GetClick(out Vector2 p)
        {
            p = Vector2.zero;
            if (_auto)
            {
                var t = _stage == Stage.Test ? _tests[_ti] : null;
                if (t != null && Now >= t.BotAt) { p = t.BotPos; t.BotAt = float.MaxValue; return true; }
                return false;
            }
            if (Input.GetMouseButtonDown(0))
            {
                var m = Input.mousePosition;
                p = ToVirtual(new Vector2(m.x, Screen.height - m.y));
                return true;
            }
            if (Input.GetKeyDown(KeyCode.Space)) { p = new Vector2(-1000, -1000); return true; }
            return false;
        }

        void Update()
        {
            if (Input.GetKey(KeyCode.Escape)) { _quitHold += Time.unscaledDeltaTime; if (_quitHold > 1.5f) Application.Quit(); }
            else _quitHold = 0;
            int steps = _auto ? _autoSpeed : 1;
            for (int i = 0; i < steps; i++) Step(_auto ? 1f / 120f : Time.unscaledDeltaTime);
            ShotsCheck();

            if (_shotPath != null && !_shotDone && ShotReady())
            {
                _shotDone = true;
                ScreenCapture.CaptureScreenshot(_shotPath);
                Debug.Log("[SHOT] " + _shotPath);
            }
        }

        bool ShotReady()
        {
            switch (_shotStage)
            {
                case "result": return _stage == Stage.Result && Now - _resultAt > RevealAt + 0.8f;
                case "title": return _stage == Stage.Title && _round > 0 && Now - _stageAt > 0.5f;
                default: // test index, e.g. "2"
                    return _stage == Stage.Test && _tests != null && _ti.ToString() == _shotStage && Now - _stageAt > 1.2f;
            }
        }

        void Step(float dt)
        {
            Now += dt;
            for (int i = _fx.Count - 1; i >= 0; i--) if (Now - _fx[i].T0 > FxLife) _fx.RemoveAt(i);
            if (_stage == Stage.Result && !_revealed && Now - _resultAt > RevealAt)
            {
                _revealed = true;
                Sfx.Play(Sfx.Win, 0.8f);
                Burst(new Vector2(520, 200), Pal.Gold, 420f);
            }
            bool click = GetClick(out var p);
            if (click) _lastClickAt = Now;
            if ((_stage == Stage.Intro || _stage == Stage.Test) && Now - _lastClickAt > IdleQuit)
            {
                Debug.Log($"[IDLE] round {_round} abandoned in test {_ti} after {IdleQuit:0}s without a click");
                ToStage(Stage.Title);
                return;
            }
            switch (_stage)
            {
                case Stage.Title:
                    if (_auto ? Now - _stageAt > 0.5f : click && Now - _stageAt > 0.4f) { _runStart = Now; StartRun(); }
                    break;
                case Stage.Intro:
                    if (Now - _stageAt > 1.7f) { _tests[_ti].Begin(this); ToStage(Stage.Test); }
                    break;
                case Stage.Test:
                    var t = _tests[_ti];
                    t.Step(this, Now, click, p);
                    if (t.Done)
                    {
                        _ti++;
                        if (_ti >= _tests.Length) FinishRun();
                        else ToStage(Stage.Intro);
                    }
                    break;
                case Stage.Result:
                    StepResult(click);
                    break;
            }
        }

        void StepResult(bool click)
        {
            float since = Now - _stageAt;
            if (_auto)
            {
                if (!_saved && since > (_shotPath != null || _shotsDir != null ? RevealAt + 1.5f : 0.5f)) { SaveScore("BOT"); return; }
                if (_saved && since > (_shotsDir != null ? 1.2f : 0f))
                {
                    if (_round >= _autoRounds) { Debug.Log("[AUTO] done"); Application.Quit(); return; }
                    ToStage(Stage.Title);
                }
                return;
            }
            if (!_saved)
            {
                foreach (char ch in Input.inputString)
                {
                    char c = char.ToUpperInvariant(ch);
                    if (c >= 'A' && c <= 'Z' && _slot < 3) _initials[_slot++] = c;
                    else if (ch == '\b' && _slot > 0) _slot--;
                    else if (ch == '\n' || ch == '\r') SaveScore(new string(_initials));
                }
                if (since > 40f) SaveScore(new string(_initials));
            }
            else if (since > 8f || (since > 1.5f && click && !_overButton)) ToStage(Stage.Title);
        }

        // ---- drawing (virtual 1920x1080, letterboxed)

        void OnGUI()
        {
            if (Event.current.type == EventType.Repaint && _capName != null) CaptureBegin();
            OnGUIInner();
            if (Event.current.type == EventType.Repaint && _capName != null) CaptureEnd();
        }

        // ---- windowless screenshots (-shots <dir>): draw the GUI into a RenderTexture and save it as PNG
        string _shotsDir, _capName; RenderTexture _capRt; readonly HashSet<string> _shotsTaken = new HashSet<string>();

        void ShotsCheck()
        {
            if (_shotsDir == null || _capName != null) return;
            string want = null;
            switch (_stage)
            {
                case Stage.Title: if (Now - _stageAt > 0.35f) want = "title" + _round; break;
                case Stage.Intro: if (Now - _stageAt > 1.0f) want = "intro" + _ti; break;
                case Stage.Test: if (Now - _stageAt > (_ti == 0 ? 0.5f : 1.3f)) want = "test" + _ti; break;
                case Stage.Result:
                    if (!_saved && Now - _resultAt > RevealAt + 0.8f) want = "result";
                    else if (_saved && Now - _stageAt > 0.6f) want = "board";
                    break;
            }
            if (want != null && _shotsTaken.Add(want)) _capName = want;
        }

        void CaptureBegin()
        {
            if (_capRt == null || _capRt.width != Screen.width || _capRt.height != Screen.height)
                _capRt = new RenderTexture(Screen.width, Screen.height, 24, RenderTextureFormat.ARGB32);
            RenderTexture.active = _capRt;
            GL.Clear(true, true, Pal.Bg);
        }

        void CaptureEnd()
        {
            var tex = new Texture2D(_capRt.width, _capRt.height, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, _capRt.width, _capRt.height), 0, 0);
            tex.Apply();
            RenderTexture.active = null;
            var path = System.IO.Path.Combine(_shotsDir, $"r{_round}-{_capName}.png");
            System.IO.File.WriteAllBytes(path, tex.EncodeToPNG());
            Destroy(tex);
            Debug.Log($"[SHOTS] {path} {_capRt.width}x{_capRt.height}");
            _capName = null;
        }

        static char Next(char c, int d) => (char)('A' + (c - 'A' + d + 26) % 26);
    }
}
