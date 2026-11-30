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
            switch (_s)
            {
                case S.Wait:
                    g.Fill(Area, Pal.Stop);
                    g.Text(Area, "WAIT...", g.Huge, Color.white);
                    break;
                case S.Go:
                    g.Fill(Area, Pal.Go);
                    g.Text(Area, "CLICK!", g.Huge, Color.white);
                    break;
                case S.Shown:
                    g.Fill(Area, Pal.Panel);
                    g.Text(Area, $"{_lastRt * 1000f:0} ms", g.Huge, _lastRt < 0.25f ? Pal.Gold : Color.white);
                    break;
                case S.TooSoon:
                    g.Fill(Area, Pal.Panel);
                    g.Text(Area, "TOO SOON!", g.Huge, Pal.Stop);
                    break;
            }
            g.Text(new Rect(Area.x, Area.yMax - 70, Area.width, 60), $"try {Mathf.Min(_trial + 1, 3)} / 3", g.Mid, Pal.Dim);
        }
    }

    class FlickTest : Test
    {
        public override string Name => "FLICK";
        public override string Hint => "Click each target as fast as you can";
        const int Count = 8; const float R = 48f;
        int _i, _miss; float _shownAt, _sum; Vector2 _pos;

        public override void Begin(Game g) { _i = 0; _miss = 0; _sum = 0; Next(g, g.Now); }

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
            g.Fill(Area, Pal.Panel);
            g.Disc(_pos, R * 1.0f, Pal.Stop);
            g.Disc(_pos, R * 0.66f, Color.white);
            g.Disc(_pos, R * 0.33f, Pal.Stop);
            g.Text(new Rect(Area.x, Area.yMax - 70, Area.width, 60), $"{_i} / {Count}", g.Mid, Pal.Dim);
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
            g.Fill(Area, Pal.Panel);
            var c = new Vector2(960, 550);
            if (_showing)
            {
                if (_go[_i]) g.Disc(c, 150, Pal.Go);
                else g.Fill(new Rect(c.x - 140, c.y - 140, 280, 280), Pal.Stop);
            }
            else g.Text(new Rect(c.x - 200, c.y - 50, 400, 100), "+", g.Big, Pal.Dim);
            if (now < _fbUntil) g.Text(new Rect(Area.x, Area.y + 30, Area.width, 80), _fb, g.Big, _fbC);
            g.Text(new Rect(Area.x, Area.yMax - 70, Area.width, 60), $"{Mathf.Min(_i + 1, Count)} / {Count}", g.Mid, Pal.Dim);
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
            g.Fill(Area, Pal.Panel);
            g.Fill(new Rect(X0, 520, X1 - X0, 60), new Color(0, 0, 0, 0.35f));
            g.Fill(new Rect(_target - 5, 480, 10, 140), Pal.Gold);
            float x = _pause > 0 ? _lastXAtClick : Mathf.Min(X(now), X1);
            g.Fill(new Rect(x - 8, 500, 16, 100), Color.white);
            if (_pause > 0) g.Text(new Rect(Area.x, 330, Area.width, 100), $"{_lastErr * 1000:0} ms", g.Big, _lastErr < 0.02f ? Pal.Gold : Color.white);
            g.Text(new Rect(Area.x, Area.yMax - 70, Area.width, 60), $"{Mathf.Min(_i + 1, Count)} / {Count}", g.Mid, Pal.Dim);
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
        int _r, _odd, _wrong; float _shownAt, _sum; Color _base, _oddC; float _flash;

        public override void Begin(Game g) { _r = 0; _sum = 0; _wrong = 0; Next(g, g.Now); }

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
            g.Fill(Area, now < _flash ? new Color(0.3f, 0.1f, 0.12f) : Pal.Panel);
            int n = N[Mathf.Min(_r, Rounds - 1)];
            if (_r >= Rounds) return;
            for (int k = 0; k < n * n; k++) g.Fill(Cell(k), k == _odd ? _oddC : _base);
            g.Text(new Rect(Area.x, Area.yMax - 70, Area.width, 60), $"{_r + 1} / {Rounds}", g.Mid, Pal.Dim);
        }
    }

    public class Game : MonoBehaviour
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

        internal GUIStyle Huge, Giant, Big, Mid, Small, Center;
        Texture2D _disc, _ring, _sky, _soft;

        // juice: hit bursts, screen shake, result reveal
        struct Fx { public Vector2 P; public float T0, R; public Color C; }
        const float FxLife = 0.45f, RevealAt = 1.1f;
        readonly List<Fx> _fx = new List<Fx>();
        float _shakeUntil, _shakeAmp; Vector2 _shake;
        float _resultAt; bool _revealed, _newBest;
        float _scale; Vector2 _offset;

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
                if (_shotPath != null) _autoSpeed = 1;
                _rng = new System.Random(int.Parse(Args.Get("-seed", "1")));
                Debug.Log($"[AUTO] rounds={_autoRounds} bot={_botKind} speed={_autoSpeed}");
            }
            Sfx.Init(gameObject, !_auto);
            var cam = new GameObject("Camera").AddComponent<Camera>();
            cam.transform.SetParent(transform, false);
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Pal.Bg;
            _disc = MakeDisc(128);
            _ring = MakeRing(128, 0.16f);
            _sky = MakeSky(256);
            _soft = MakeSoft(128);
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
                foreach (var t in _tests) parts.Add($"{t.Name}={t.Score01:F2}({t.Stat})");
                Debug.Log($"[ROUND] {_round} bot={_botKind} len={Now - _runStart:F1}s score={_score} age={_age} " + string.Join(" ", parts) +
                          $" objs={FindObjectsByType<Transform>(FindObjectsSortMode.None).Length} mem={GC.GetTotalMemory(false) / 1024}KB");
            }
        }

        float _runStart;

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
                if (since > (_shotPath != null ? RevealAt + 1.5f : 0.5f))
                {
                    if (!_saved) SaveScore("BOT");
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

        internal void Fill(Rect r, Color c)
        {
            var old = GUI.color; GUI.color = c;
            GUI.DrawTexture(V(r), Texture2D.whiteTexture);
            GUI.color = old;
        }

        internal void Disc(Vector2 c, float r, Color col)
        {
            var old = GUI.color; GUI.color = col;
            GUI.DrawTexture(V(new Rect(c.x - r, c.y - r, r * 2, r * 2)), _disc);
            GUI.color = old;
        }

        internal void Text(Rect r, string s, GUIStyle st, Color c)
        {
            var vr = V(r);
            st.normal.textColor = new Color(0, 0, 0, 0.5f);
            GUI.Label(new Rect(vr.x + 2, vr.y + 2, vr.width, vr.height), s, st);
            st.normal.textColor = c;
            GUI.Label(vr, s, st);
        }

        Rect V(Rect r) => new Rect(_offset.x + _shake.x + r.x * _scale, _offset.y + _shake.y + r.y * _scale, r.width * _scale, r.height * _scale);

        void Styles()
        {
            _scale = Mathf.Min(Screen.width / 1920f, Screen.height / 1080f);
            _offset = new Vector2((Screen.width - 1920f * _scale) / 2f, (Screen.height - 1080f * _scale) / 2f);
            int f(float px) => Mathf.Max(8, Mathf.RoundToInt(px * _scale));
            if (Huge != null && Huge.fontSize == f(120)) return;
            Huge = new GUIStyle(GUI.skin.label) { fontSize = f(120), fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            Giant = new GUIStyle(Huge) { fontSize = f(240) };
            Big = new GUIStyle(GUI.skin.label) { fontSize = f(64), fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            Mid = new GUIStyle(GUI.skin.label) { fontSize = f(38), alignment = TextAnchor.MiddleCenter };
            Small = new GUIStyle(GUI.skin.label) { fontSize = f(28), alignment = TextAnchor.MiddleLeft };
            Center = new GUIStyle(Small) { alignment = TextAnchor.MiddleCenter, wordWrap = false };
        }

        void OnGUI()
        {
            Styles();
            _overButton = false;
            DrawSky();
            float sk = Mathf.Clamp01((_shakeUntil - Now) / 0.25f);
            _shake = sk > 0 ? new Vector2(Mathf.Sin(Now * 97f), Mathf.Cos(Now * 83f)) * _shakeAmp * sk * _scale : Vector2.zero;
            switch (_stage)
            {
                case Stage.Title: DrawTitle(); break;
                case Stage.Intro: DrawIntro(); break;
                case Stage.Test: _tests[_ti].Draw(this, Now); DrawHeader(); break;
                case Stage.Result: DrawResult(); break;
            }
            DrawFx();
        }

        /// Night sky with slow drifting clouds (real time, so the title screen moves while idle = attract mode).
        void DrawSky()
        {
            if (Event.current.type != EventType.Repaint) return;
            GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), _sky);
            var old = GUI.color;
            float t = Time.time;
            for (int i = 0; i < 7; i++)
            {
                float s = 110f + (i * 53f) % 120f;
                float x = Mathf.Repeat(i * 431f + t * (14f + i * 6f), 2500f) - 300f;
                float y = 120f + (i * 173f) % 860f;
                GUI.color = new Color(0.75f, 0.9f, 1f, 0.09f);
                for (int k = 0; k < 4; k++)
                {
                    float ox = (k - 1.5f) * s * 0.55f, oy = k % 2 == 0 ? 0 : -s * 0.25f, rr = s * (k == 1 || k == 2 ? 0.75f : 0.55f);
                    var r = new Rect(x + ox - rr, y + oy - rr, rr * 2, rr * 2);
                    GUI.DrawTexture(new Rect(_offset.x + r.x * _scale, _offset.y + r.y * _scale, r.width * _scale, r.height * _scale), _soft);
                }
            }
            GUI.color = old;
        }

        void DrawFx()
        {
            if (Event.current.type != EventType.Repaint) return;
            var old = GUI.color;
            foreach (var f in _fx)
            {
                float k = Mathf.Clamp01((Now - f.T0) / FxLife);
                float r = f.R * (0.35f + 0.9f * (1f - (1f - k) * (1f - k)));
                GUI.color = new Color(f.C.r, f.C.g, f.C.b, (1f - k) * 0.9f);
                GUI.DrawTexture(V(new Rect(f.P.x - r, f.P.y - r, r * 2, r * 2)), _ring);
            }
            GUI.color = old;
        }

        void DrawHeader()
        {
            var t = _tests[_ti];
            Text(new Rect(0, 40, 1920, 80), $"{_ti + 1}/5   {t.Name}", Big, Pal.Sky);
            Text(new Rect(0, 110, 1920, 50), t.Hint, Mid, Pal.Dim);
            for (int i = 0; i < 5; i++) Fill(new Rect(760 + i * 84, 980, 64, 14), i < _ti ? Pal.Gold : i == _ti ? Color.white : new Color(1, 1, 1, 0.2f));
        }

        void DrawTitle()
        {
            Text(new Rect(0, 80, 1920, 160), "REFLEX AGE", Huge, Pal.Sky);
            Text(new Rect(0, 230, 1920, 60), "5 quick reflex tests. One minute. How old are your hands?", Mid, Color.white);
            float blink = Mathf.Repeat(Time.time, 1.1f) < 0.75f ? 1f : 0.25f;
            Text(new Rect(0, 300, 1920, 100), "CLICK TO START", Big, new Color(1, 1, 1, blink));
            string[] tests = { "1  GO!  -  reaction time", "2  FLICK  -  aim speed", "3  FAKE-OUT  -  self-control", "4  TIMING  -  precision", "5  SPOT IT  -  visual search" };
            var top = _board.Top(Leaderboard.Today, 10);
            string dare = top.Count > 0 ? $"TODAY'S BEST:  {top[0].name}  -  reflex age {top[0].kills}.  Can you beat it?" : "First player today sets the score to beat!";
            Text(new Rect(0, 395, 1920, 50), dare, Mid, Pal.Gold);
            for (int i = 0; i < tests.Length; i++) Text(new Rect(220, 500 + i * 56, 760, 56), tests[i], Small, Color.white);
            Text(new Rect(1060, 470, 700, 56), "TODAY'S TOP 10", Small, Pal.Gold);
            if (top.Count == 0) Text(new Rect(1060, 526, 700, 56), "No scores yet - be the first!", Small, Color.white);
            for (int i = 0; i < top.Count; i++)
                Text(new Rect(1060, 526 + i * 44, 760, 44), $"{i + 1,2}.  {top[i].name}   {top[i].score,4} pts   age {top[i].kills}", Small, i == 0 ? Pal.Gold : Color.white);
            Text(new Rect(0, 1000, 1920, 50), "Just for fun - not a medical or real-age test. Results vary with screen and mouse.", Center, Pal.Dim);
        }

        void DrawIntro()
        {
            var t = _tests[_ti];
            Text(new Rect(0, 300, 1920, 100), $"TEST {_ti + 1} / 5", Mid, Pal.Dim);
            Text(new Rect(0, 400, 1920, 160), t.Name, Huge, Pal.Sky);
            Text(new Rect(0, 580, 1920, 80), t.Hint, Big, Color.white);
            float k = Mathf.Clamp01((Now - _stageAt) / 1.7f);
            Fill(new Rect(760, 720, 400 * k, 10), Pal.Gold);
        }

        static string Tier(float m) =>
            m >= 0.85f ? "PRO-LEVEL REFLEXES" : m >= 0.7f ? "SEMI-PRO" : m >= 0.55f ? "RANKED GRINDER" : m >= 0.4f ? "CASUAL" : "STILL WARMING UP";

        void DrawResult()
        {
            // reveal: the age counts down from 75 and lands at RevealAt, then the rest fades in
            float rt = Now - _resultAt;
            float k = Mathf.Clamp01(rt / RevealAt);
            int shown = _revealed ? _age : Mathf.RoundToInt(Mathf.Lerp(75f, _age, 1f - (1f - k) * (1f - k) * (1f - k)));
            float after = _revealed ? Mathf.Clamp01((rt - RevealAt) / 0.35f) : 0f;
            Text(new Rect(80, 40, 900, 60), "YOUR REFLEX AGE", Mid, Pal.Dim);
            Text(new Rect(80, 90, 900, 220), shown.ToString(), Giant, _revealed ? Pal.Gold : Color.white);
            Text(new Rect(80, 310, 900, 70), Tier(_mean), Big, new Color(1, 1, 1, after));
            if (_newBest)
            {
                float pulse = 0.75f + 0.25f * Mathf.Sin(Time.time * 8f);
                Text(new Rect(80, 380, 900, 50), $"{_score} pts   -   NEW #1 TODAY!", Mid, new Color(Pal.Gold.r, Pal.Gold.g, Pal.Gold.b, after * pulse));
            }
            else Text(new Rect(80, 380, 900, 50), $"{_score} pts   -   #{_lastRank} today", Mid, new Color(1, 1, 1, after));

            // per-test bars fill one after another
            for (int i = 0; i < _tests.Length; i++)
            {
                var t = _tests[i];
                float y = 470 + i * 70;
                float f = Mathf.Clamp01((rt - 0.15f - i * 0.12f) / 0.45f);
                f = 1f - (1f - f) * (1f - f);
                Text(new Rect(100, y, 260, 50), t.Name, Small, Color.white);
                Fill(new Rect(360, y + 12, 400, 26), new Color(1, 1, 1, 0.12f));
                Fill(new Rect(360, y + 12, 400 * t.Score01 * f, 26), t.Score01 >= 0.7f ? Pal.Go : t.Score01 >= 0.4f ? Pal.Sky : Pal.Stop);
                Text(new Rect(780, y, 400, 50), t.Stat, Small, new Color(1, 1, 1, 0.6f * f));
            }

            // illustrative curve: flat to 24, then slowly down; your dot at your reflex age
            var box = new Rect(1150, 60, 680, 360);
            Fill(box, Pal.Panel);
            for (int a = 16; a <= 60; a++)
            {
                float x = box.x + 30 + (a - 16) / 44f * (box.width - 60);
                float y = box.y + 40 + (1f - Curve(a)) * (box.height - 110);
                Fill(new Rect(x - 4, y - 4, 8, 8), Pal.Sky);
            }
            float ya = box.y + 40 + (1f - Curve(_age)) * (box.height - 110);
            float xa = box.x + 30 + (Mathf.Clamp(_age, 16, 60) - 16) / 44f * (box.width - 60);
            if (_revealed)
            {
                Disc(new Vector2(xa, ya), 16, Pal.Gold);
                Text(new Rect(xa - 60, ya - 60, 120, 40), "YOU", Center, Pal.Gold);
            }
            Text(new Rect(box.x, box.yMax - 60, box.width, 40), "age 16                                    60", Center, Pal.Dim);
            Text(new Rect(1050, 425, 880, 34), "Esports study: in-game reaction speed starts to slow at 24", Center, Pal.Dim);
            Text(new Rect(1050, 459, 880, 34), "(Thompson et al., PLOS ONE 2014)", Center, Pal.Dim);
            Text(new Rect(1050, 493, 880, 34), "Curve is illustrative. Reflex age is just for fun.", Center, Pal.Dim);

            if (!_saved)
            {
                Text(new Rect(1150, 560, 680, 50), "ENTER YOUR INITIALS", Mid, Color.white);
                var btn = new GUIStyle(GUI.skin.button) { fontSize = Mathf.RoundToInt(48 * _scale), fontStyle = FontStyle.Bold };
                for (int i = 0; i < 3; i++)
                {
                    float x = 1310 + i * 130;
                    if (Btn(new Rect(x, 630, 100, 70), "+", btn)) { _initials[i] = Next(_initials[i], 1); _slot = i + 1; }
                    Text(new Rect(x, 700, 100, 100), _initials[i].ToString(), Big, i == Mathf.Min(_slot, 2) ? Pal.Gold : Color.white);
                    if (Btn(new Rect(x, 800, 100, 70), "-", btn)) { _initials[i] = Next(_initials[i], -1); _slot = i + 1; }
                }
                if (Btn(new Rect(1340, 900, 300, 80), "SAVE", btn)) SaveScore(new string(_initials));
            }
            else
            {
                Text(new Rect(1150, 560, 680, 50), "TODAY'S TOP 10", Mid, Pal.Gold);
                var top = _board.Top(Leaderboard.Today, 10);
                for (int i = 0; i < top.Count; i++)
                {
                    bool me = top[i].time == _last.time && top[i].name == _last.name && top[i].score == _last.score;
                    Text(new Rect(1150, 610 + i * 40, 680, 40), $"{i + 1,2}.  {top[i].name}   {top[i].score,4} pts   age {top[i].kills}", Center, me ? Pal.Gold : Color.white);
                }
            }
            Text(new Rect(0, 1020, 1920, 50), "Just for fun - not a medical or real-age test. Results vary with screen and mouse.", Center, Pal.Dim);
        }

        static float Curve(float age) => age <= 24 ? 1f : Mathf.Clamp01(1f - (age - 24f) * 0.016f - Mathf.Pow(Mathf.Max(0, age - 24f) / 40f, 2f) * 0.3f);

        bool Btn(Rect r, string label, GUIStyle st)
        {
            var vr = V(r);
            if (vr.Contains(Event.current.mousePosition)) _overButton = true;
            return GUI.Button(vr, label, st);
        }

        static char Next(char c, int d) => (char)('A' + (c - 'A' + d + 26) % 26);
    }
}
