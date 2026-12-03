using System.Collections.Generic;
using UnityEngine;

namespace Reflex
{
    enum F { Body, Bold, Head }

    /// Drawing layer: fonts, rounded shapes, icons and the non-test screens.
    /// Everything is laid out on a virtual 1920x1080 canvas and letterboxed.
    public partial class Game
    {
        // ---- fonts: OS fonts loaded at runtime (nothing is shipped). Bahnschrift comes with Windows 10/11.
        Font _fBody, _fBold, _fHead;
        bool _fontsTried;
        readonly Dictionary<int, GUIStyle> _styles = new Dictionary<int, GUIStyle>();
        float _stylesScale = -1;

        void LoadFonts()
        {
            if (_fontsTried) return;
            _fontsTried = true;
            var have = new HashSet<string>(Font.GetOSInstalledFontNames());
            Font Pick(params string[] names)
            {
                foreach (var n in names) if (have.Contains(n)) return Font.CreateDynamicFontFromOSFont(n, 64);
                return null;
            }
            _fHead = Pick("Bahnschrift SemiBold Condensed", "Bahnschrift Condensed", "Bahnschrift SemiBold", "Bahnschrift", "Segoe UI Black", "Segoe UI");
            _fBold = Pick("Bahnschrift SemiBold", "Bahnschrift", "Segoe UI Semibold", "Segoe UI");
            _fBody = Pick("Bahnschrift", "Segoe UI");
            if (_auto)
            {
                var b = new List<string>();
                foreach (var n in have) if (n.StartsWith("Bahnschrift") || n.StartsWith("Segoe UI")) b.Add(n);
                b.Sort();
                Debug.Log($"[FONTS] head={_fHead?.name} bold={_fBold?.name} body={_fBody?.name} | os: {string.Join(", ", b)}");
            }
        }

        GUIStyle St(float px, F f, TextAnchor a)
        {
            if (_stylesScale != _scale) { _styles.Clear(); _stylesScale = _scale; }
            int size = Mathf.Max(8, Mathf.RoundToInt(px * _scale));
            int key = (size * 4 + (int)f) * 16 + (int)a;
            if (_styles.TryGetValue(key, out var st)) return st;
            var font = f == F.Head ? _fHead : f == F.Bold ? _fBold : _fBody;
            st = new GUIStyle
            {
                font = font,
                fontSize = size,
                alignment = a,
                wordWrap = false,
                clipping = TextClipping.Overflow,
                richText = false,
                // without an OS font, fall back to Unity's default and fake the weight
                // one-weight OS fonts (Bahnschrift is a variable font Unity sees as Regular): ask for bold
                fontStyle = f != F.Body && (font == null || _fBody == null || font.name == _fBody.name) ? FontStyle.Bold : FontStyle.Normal,
            };
            _styles[key] = st;
            return st;
        }

        // ---- frame state
        float _scale = 1; Vector2 _offset, _shake;
        float _alpha = 1, _slide;

        Rect V(Rect r) => new Rect(_offset.x + _shake.x + r.x * _scale, _offset.y + _shake.y + (r.y + _slide) * _scale, r.width * _scale, r.height * _scale);
        Color A(Color c) => new Color(c.r, c.g, c.b, c.a * _alpha);

        // ---- primitives (virtual coordinates)
        internal void Fill(Rect r, Color c) => Round(r, c, 0);

        internal void Round(Rect r, Color c, float radius)
        {
            if (Event.current.type != EventType.Repaint) return;
            GUI.DrawTexture(V(r), Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0, A(c), 0, radius * _scale);
        }

        internal void Stroke(Rect r, Color c, float width, float radius)
        {
            if (Event.current.type != EventType.Repaint) return;
            GUI.DrawTexture(V(r), Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0, A(c), Mathf.Max(1f, width * _scale), radius * _scale);
        }

        /// Rounded card with a faint outline.
        internal void Card(Rect r, Color fill, float radius = 28f)
        {
            Round(r, fill, radius);
            Stroke(r, Pal.Line, 2f, radius);
        }

        internal void Disc(Vector2 c, float r, Color col) => Tex(_disc, new Rect(c.x - r, c.y - r, r * 2, r * 2), col);
        internal void Ring(Vector2 c, float r, Color col) => Tex(_ring, new Rect(c.x - r, c.y - r, r * 2, r * 2), col);
        internal void Glow(Vector2 c, float r, Color col) => Tex(_soft, new Rect(c.x - r, c.y - r, r * 2, r * 2), col);

        void Tex(Texture t, Rect r, Color c)
        {
            if (Event.current.type != EventType.Repaint) return;
            var old = GUI.color; GUI.color = A(c);
            GUI.DrawTexture(V(r), t);
            GUI.color = old;
        }

        internal void Label(Rect r, string s, float px, Color c, F f = F.Body, TextAnchor a = TextAnchor.MiddleCenter, bool shadow = false)
        {
            var st = St(px, f, a);
            var vr = V(r);
            if (shadow)
            {
                st.normal.textColor = A(new Color(0, 0, 0, 0.35f * c.a));
                float o = Mathf.Max(1f, px * 0.03f * _scale);
                GUI.Label(new Rect(vr.x, vr.y + o, vr.width, vr.height), s, st);
            }
            st.normal.textColor = A(c);
            GUI.Label(vr, s, st);
        }

        /// Text width in virtual pixels.
        float Measure(string s, float px, F f) => St(px, f, TextAnchor.MiddleLeft).CalcSize(new GUIContent(s)).x / _scale;

        /// Rounded pill sized to its text, centred on cx. Returns its rect.
        Rect Pill(float cx, float y, string s, float px, Color fill, Color ink, F f = F.Bold, float padX = 28f, float h = 0)
        {
            if (h <= 0) h = px * 1.7f;
            float w = Measure(s, px, f) + padX * 2;
            var r = new Rect(cx - w / 2, y, w, h);
            Round(r, fill, h / 2);
            Label(r, s, px, ink, f);
            return r;
        }

        /// Small counter under the test card ("try 1 / 3").
        internal void Counter(string s) => Pill(960, 954, s, 30, new Color(1, 1, 1, 0.08f), Pal.Dim, F.Bold);

        /// Custom button: rounded, hover highlight, no Unity skin.
        bool Btn(Rect r, string label, float px, Color fill, Color ink, float radius = 16f)
        {
            var vr = V(r);
            bool hover = vr.Contains(Event.current.mousePosition);
            if (hover) _overButton = true;
            var c = hover ? Color.Lerp(fill, Color.white, 0.18f) : fill;
            Round(r, c, radius);
            Label(r, label, px, ink, F.Bold);
            return GUI.Button(vr, GUIContent.none, GUIStyle.none);
        }

        /// One-colour pictogram for each test, drawn from primitives. s = box size.
        internal void Icon(int i, Vector2 c, float s, Color col)
        {
            switch (i)
            {
                case 0: // GO: a lit signal
                    Disc(c, s * 0.34f, col);
                    Ring(c, s * 0.5f, new Color(col.r, col.g, col.b, col.a * 0.45f));
                    break;
                case 1: // FLICK: target
                    Ring(c, s * 0.48f, col);
                    Ring(c, s * 0.28f, col);
                    Disc(c, s * 0.09f, col);
                    break;
                case 2: // FAKE-OUT: go circle vs no-go square
                    Disc(c + new Vector2(-s * 0.22f, 0), s * 0.2f, col);
                    Round(new Rect(c.x + s * 0.04f, c.y - s * 0.18f, s * 0.36f, s * 0.36f), new Color(col.r, col.g, col.b, col.a * 0.55f), s * 0.06f);
                    break;
                case 3: // TIMING: track + mark
                    Round(new Rect(c.x - s * 0.46f, c.y - s * 0.06f, s * 0.92f, s * 0.12f), new Color(col.r, col.g, col.b, col.a * 0.55f), s * 0.06f);
                    Round(new Rect(c.x + s * 0.1f, c.y - s * 0.3f, s * 0.1f, s * 0.6f), col, s * 0.05f);
                    break;
                case 4: // SPOT IT: grid with one odd tile
                    for (int k = 0; k < 9; k++)
                    {
                        float q = s * 0.26f, gap = s * 0.06f;
                        var r = new Rect(c.x - 1.5f * q - gap + (k % 3) * (q + gap), c.y - 1.5f * q - gap + (k / 3) * (q + gap), q, q);
                        Round(r, k == 5 ? col : new Color(col.r, col.g, col.b, col.a * 0.4f), s * 0.04f);
                    }
                    break;
            }
        }

        static readonly string[] TestNames = { "GO!", "FLICK", "FAKE-OUT", "TIMING", "SPOT IT" };
        static readonly string[] TestWhat = { "Reaction time", "Aim speed", "Self-control under speed", "Timing precision", "Visual search" };

        /// Five-step progress: done = gold, current = white, upcoming = faint.
        void Tracker(float cx, float cy, int current, float size = 56f, float gap = 84f)
        {
            float x0 = cx - gap * 2;
            for (int i = 0; i < 4; i++)
                Round(new Rect(x0 + i * gap + size / 2, cy - 2, gap - size, 4), i < current ? Pal.Gold : new Color(1, 1, 1, 0.15f), 2);
            for (int i = 0; i < 5; i++)
            {
                var c = new Vector2(x0 + i * gap, cy);
                bool done = i < current, now = i == current;
                Disc(c, size / 2, done ? Pal.Gold : now ? Color.white : new Color(1, 1, 1, 0.1f));
                Icon(i, c, size * 0.56f, done || now ? Pal.Ink : new Color(1, 1, 1, 0.45f));
            }
        }

        // ---- frame

        void OnGUIInner()
        {
            LoadFonts();
            _scale = Mathf.Min(Screen.width / 1920f, Screen.height / 1080f);
            _offset = new Vector2((Screen.width - 1920f * _scale) / 2f, (Screen.height - 1080f * _scale) / 2f);
            _overButton = false;
            _alpha = 1; _slide = 0;
            DrawSky();
            float sk = Mathf.Clamp01((_shakeUntil - Now) / 0.25f);
            _shake = sk > 0 ? new Vector2(Mathf.Sin(Now * 97f), Mathf.Cos(Now * 83f)) * _shakeAmp * sk * _scale : Vector2.zero;
            // screens other than the live test fade and rise in
            if (_stage != Stage.Test)
            {
                float k = Mathf.Clamp01((Now - _stageAt) / 0.22f);
                _alpha = k; _slide = (1f - k) * (1f - k) * 24f;
            }
            switch (_stage)
            {
                case Stage.Title: DrawTitle(); break;
                case Stage.Intro: DrawIntro(); break;
                case Stage.Test: DrawHeader(); _tests[_ti].Draw(this, Now); break;
                case Stage.Result: DrawResult(); break;
            }
            _alpha = 1; _slide = 0;
            DrawFx();
        }

        // ---- backdrop: night sky, stars, horizon glow, drifting clouds (real time = attract mode while idle)
        Vector3[] _stars;

        void DrawSky()
        {
            if (Event.current.type != EventType.Repaint) return;
            GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), _sky);
            float t = Time.time;
            if (_stars == null)
            {
                var r = new System.Random(7); // own RNG: drawing must not disturb the game's seeded RNG
                _stars = new Vector3[110];
                for (int i = 0; i < _stars.Length; i++)
                    _stars[i] = new Vector3((float)r.NextDouble() * 1920f, (float)(r.NextDouble() * r.NextDouble()) * 700f, (float)r.NextDouble());
            }
            foreach (var s in _stars)
            {
                float tw = 0.35f + 0.65f * (0.5f + 0.5f * Mathf.Sin(t * (0.6f + s.z * 1.7f) + s.z * 40f));
                float rad = 1.2f + s.z * 1.8f;
                Tex(_disc, new Rect(s.x - rad, s.y - rad, rad * 2, rad * 2), new Color(0.85f, 0.93f, 1f, (0.15f + 0.45f * s.z) * tw));
            }
            // horizon glow
            Tex(_soft, new Rect(-300, 720, 2520, 900), new Color(0.35f, 0.65f, 1f, 0.16f));
            Tex(_soft, new Rect(500, 880, 920, 420), new Color(1f, 0.8f, 0.45f, 0.06f));
            // clouds: two layers, the near one faster and brighter
            for (int i = 0; i < 9; i++)
            {
                bool near = i >= 5;
                float s = (near ? 170f : 110f) + (i * 53f) % 90f;
                float x = Mathf.Repeat(i * 431f + t * (near ? 22f + i * 3f : 9f + i * 2f), 2600f) - 350f;
                float y = near ? 760f + (i * 97f) % 220f : 140f + (i * 173f) % 520f;
                var col = new Color(0.75f, 0.88f, 1f, near ? 0.07f : 0.045f);
                for (int k = 0; k < 5; k++)
                {
                    float ox = (k - 2f) * s * 0.42f, oy = (k % 2 == 0 ? 0 : -s * 0.22f) + (k == 2 ? -s * 0.12f : 0);
                    float rr = s * (k == 2 ? 0.8f : k == 1 || k == 3 ? 0.62f : 0.45f);
                    Tex(_soft, new Rect(x + ox - rr, y + oy - rr * 0.8f, rr * 2, rr * 1.6f), col);
                }
            }
        }

        void DrawFx()
        {
            foreach (var f in _fx)
            {
                float k = Mathf.Clamp01((Now - f.T0) / FxLife);
                float r = f.R * (0.35f + 0.9f * (1f - (1f - k) * (1f - k)));
                Ring(f.P, r, new Color(f.C.r, f.C.g, f.C.b, (1f - k) * 0.9f));
                if (k < 0.5f) Glow(f.P, r * 0.7f, new Color(f.C.r, f.C.g, f.C.b, (0.5f - k) * 0.35f));
            }
        }

        // ---- test HUD

        void DrawHeader()
        {
            var t = _tests[_ti];
            Pill(212, 44, $"{_ti + 1} / 5", 30, new Color(1, 1, 1, 0.1f), Pal.Sky, F.Bold, 22f, 52);
            Label(new Rect(290, 22, 900, 92), t.Name, 76, Color.white, F.Head, TextAnchor.MiddleLeft, true);
            Label(new Rect(164, 112, 1100, 50), t.Hint, 34, new Color(1, 1, 1, 0.82f), F.Body, TextAnchor.MiddleLeft);
            Tracker(1596, 84, _ti, 52f, 74f);
        }

        // ---- title (attract mode)

        void DrawTitle()
        {
            // logo
            float px = 176;
            string a = "REFLEX ", b = "AGE";
            float wa = Measure(a, px, F.Head), wb = Measure(b, px, F.Head);
            float x0 = 960 - (wa + wb) / 2;
            Glow(new Vector2(960, 170), 520, new Color(0.45f, 0.8f, 1f, 0.10f));
            Label(new Rect(x0, 60, wa, 200), a, px, Color.white, F.Head, TextAnchor.MiddleLeft, true);
            Label(new Rect(x0 + wa, 60, wb, 200), b, px, Pal.Sky, F.Head, TextAnchor.MiddleLeft, true);
            Label(new Rect(0, 238, 1920, 60), "Five 10-second reflex tests. One minute. How old are your hands?", 40, new Color(1, 1, 1, 0.88f));

            var top = _board.Top(Leaderboard.Today, 10);
            string dare = top.Count > 0 ? $"TODAY'S BEST   {top[0].name}  ·  reflex age {top[0].kills}  ·  can you beat it?" : "FIRST PLAYER TODAY SETS THE SCORE TO BEAT";
            Pill(960, 318, dare, 30, new Color(Pal.Gold.r, Pal.Gold.g, Pal.Gold.b, 0.16f), Pal.Gold, F.Bold, 30f, 56);

            // the five tests
            var L = new Rect(160, 410, 760, 520);
            Card(L, Pal.PanelA);
            Label(new Rect(L.x + 44, L.y + 22, 600, 50), "THE 5 TESTS", 30, Pal.Sky, F.Bold, TextAnchor.MiddleLeft);
            Label(new Rect(L.x, L.y + 22, L.width - 44, 50), "about 1 minute", 26, Pal.Dim, F.Body, TextAnchor.MiddleRight);
            for (int i = 0; i < 5; i++)
            {
                float y = L.y + 86 + i * 84;
                var c = new Vector2(L.x + 82, y + 38);
                Disc(c, 32, new Color(1, 1, 1, 0.08f));
                Icon(i, c, 36, Color.white);
                Label(new Rect(L.x + 136, y + 6, 500, 40), TestNames[i], 36, Color.white, F.Bold, TextAnchor.MiddleLeft);
                Label(new Rect(L.x + 136, y + 42, 560, 32), TestWhat[i], 26, Pal.Dim, F.Body, TextAnchor.MiddleLeft);
            }

            // today's top 10
            var R = new Rect(1000, 410, 760, 520);
            Card(R, Pal.PanelA);
            Label(new Rect(R.x + 44, R.y + 22, 600, 50), "TODAY'S TOP 10", 30, Pal.Gold, F.Bold, TextAnchor.MiddleLeft);
            Label(new Rect(R.x, R.y + 22, R.width - 44, 50), "score  ·  reflex age", 26, Pal.Dim, F.Body, TextAnchor.MiddleRight);
            Board(R, top, null);

            // call to action
            float pulse = 0.5f + 0.5f * Mathf.Sin(Time.time * 3.2f);
            Glow(new Vector2(960, 988), 360 + 30 * pulse, new Color(0.45f, 0.82f, 1f, 0.12f + 0.12f * pulse));
            Pill(960, 950, "CLICK ANYWHERE TO START", 40, Pal.Sky, Pal.Ink, F.Head, 56f, 76);
            Label(new Rect(0, 1036, 1920, 34), "Just for fun. Not a medical or real-age test. Results vary with screen and mouse.", 22, Pal.Faint);
        }

        /// Leaderboard rows inside card R, aligned in columns. `me` is highlighted.
        void Board(Rect R, List<ScoreEntry> top, ScoreEntry me, float rowH = 42f)
        {
            for (int i = top.Count; i < 10; i++)
            {
                float y = R.y + 84 + i * rowH;
                if (i % 2 == 0) Round(new Rect(R.x + 24, y + 1, R.width - 48, rowH - 2), new Color(1, 1, 1, 0.03f), 12);
                Label(new Rect(R.x + 40, y, 50, rowH), (i + 1).ToString(), 28, Pal.Faint, F.Bold, TextAnchor.MiddleRight);
                Label(new Rect(R.x + 120, y, 200, rowH), "- - -", 30, Pal.Faint, F.Bold, TextAnchor.MiddleLeft);
            }
            for (int i = 0; i < top.Count; i++)
            {
                float y = R.y + 84 + i * rowH;
                bool mine = me != null && top[i].time == me.time && top[i].name == me.name && top[i].score == me.score;
                Color c = mine ? Pal.Gold : i == 0 ? Color.white : new Color(1, 1, 1, 0.82f);
                if (mine) Round(new Rect(R.x + 24, y + 1, R.width - 48, rowH - 2), new Color(Pal.Gold.r, Pal.Gold.g, Pal.Gold.b, 0.14f), 12);
                else if (i % 2 == 0) Round(new Rect(R.x + 24, y + 1, R.width - 48, rowH - 2), new Color(1, 1, 1, 0.03f), 12);
                Label(new Rect(R.x + 40, y, 50, rowH), (i + 1).ToString(), 28, i == 0 ? Pal.Gold : Pal.Dim, F.Bold, TextAnchor.MiddleRight);
                Label(new Rect(R.x + 120, y, 200, rowH), top[i].name, 30, c, F.Bold, TextAnchor.MiddleLeft);
                Label(new Rect(R.x + 300, y, 230, rowH), $"{top[i].score} pts", 28, c, F.Body, TextAnchor.MiddleRight);
                Label(new Rect(R.x + 540, y, 176, rowH), $"age {top[i].kills}", 28, mine ? Pal.Gold : Pal.Sky, F.Bold, TextAnchor.MiddleRight);
            }
        }

        // ---- intro card before each test

        void DrawIntro()
        {
            var t = _tests[_ti];
            Tracker(960, 150, _ti);
            var c = new Vector2(960, 370);
            Glow(c, 260, new Color(0.45f, 0.82f, 1f, 0.14f));
            Disc(c, 96, new Color(1, 1, 1, 0.1f));
            Icon(_ti, c, 112, Color.white);
            Label(new Rect(0, 490, 1920, 50), $"TEST {_ti + 1} OF 5", 32, Pal.Sky, F.Bold);
            Label(new Rect(0, 530, 1920, 180), t.Name, 168, Color.white, F.Head, TextAnchor.MiddleCenter, true);
            Label(new Rect(0, 712, 1920, 70), t.Hint, 48, new Color(1, 1, 1, 0.92f), F.Bold);
            float k = Mathf.Clamp01((Now - _stageAt) / 1.7f);
            Round(new Rect(760, 830, 400, 12), new Color(1, 1, 1, 0.1f), 6);
            Round(new Rect(760, 830, Mathf.Max(12, 400 * k), 12), Pal.Gold, 6);
        }

        // ---- result

        static string Tier(float m) =>
            m >= 0.85f ? "PRO-LEVEL REFLEXES" : m >= 0.7f ? "SEMI-PRO" : m >= 0.55f ? "RANKED GRINDER" : m >= 0.4f ? "CASUAL" : "STILL WARMING UP";
        static Color TierColor(float m) => m >= 0.85f ? Pal.Gold : m >= 0.7f ? Pal.Go : m >= 0.55f ? Pal.Sky : m >= 0.4f ? new Color(0.75f, 0.6f, 1f) : Pal.Stop;

        void DrawResult()
        {
            // reveal: the age counts down from 75 and lands at RevealAt, then the rest fades in
            float rt = Now - _resultAt;
            float k = Mathf.Clamp01(rt / RevealAt);
            int shown = _revealed ? _age : Mathf.RoundToInt(Mathf.Lerp(75f, _age, 1f - (1f - k) * (1f - k) * (1f - k)));
            float after = _revealed ? Mathf.Clamp01((rt - RevealAt) / 0.35f) : 0f;
            float pop = _revealed ? 1f + 0.12f * Mathf.Exp(-(rt - RevealAt) * 9f) * Mathf.Cos((rt - RevealAt) * 30f) : 1f;

            // hero: the age
            Label(new Rect(120, 52, 800, 50), "YOUR REFLEX AGE", 34, Pal.Sky, F.Bold, TextAnchor.MiddleLeft);
            if (_revealed) Glow(new Vector2(300, 220), 260, new Color(Pal.Gold.r, Pal.Gold.g, Pal.Gold.b, 0.16f * after));
            float gpx = 250 * pop;
            Label(new Rect(110, 220 - gpx * 0.55f, 900, gpx * 1.1f), shown.ToString(), gpx, _revealed ? Pal.Gold : Color.white, F.Head, TextAnchor.MiddleLeft, true);
            if (_revealed)
            {
                float wAge = Measure(shown.ToString(), 250, F.Head);
                Label(new Rect(120 + wAge + 16, 250, 300, 60), "years", 40, new Color(1, 1, 1, 0.7f * after), F.Bold, TextAnchor.MiddleLeft);
            }
            var tc = TierColor(_mean);
            var tierW = Measure(Tier(_mean), 34, F.Head) + 56;
            var tr = new Rect(120, 350, tierW, 60);
            Round(tr, new Color(tc.r, tc.g, tc.b, 0.2f * after), 30);
            Label(tr, Tier(_mean), 34, new Color(tc.r, tc.g, tc.b, after), F.Head);
            string line = _newBest ? $"{_score} pts   ·   NEW #1 TODAY!" : $"{_score} pts   ·   #{_lastRank} today";
            float pulse = _newBest ? 0.75f + 0.25f * Mathf.Sin(Time.time * 8f) : 1f;
            Label(new Rect(tr.xMax + 28, 350, 600, 60), line, 34, _newBest ? new Color(Pal.Gold.r, Pal.Gold.g, Pal.Gold.b, after * pulse) : new Color(1, 1, 1, 0.9f * after), F.Bold, TextAnchor.MiddleLeft);

            // breakdown
            var B = new Rect(110, 450, 900, 540);
            Card(B, Pal.PanelA);
            Label(new Rect(B.x + 40, B.y + 20, 400, 44), "BREAKDOWN", 28, Pal.Sky, F.Bold, TextAnchor.MiddleLeft);
            for (int i = 0; i < _tests.Length; i++)
            {
                var t = _tests[i];
                float y = B.y + 76 + i * 90;
                float f = Mathf.Clamp01((rt - 0.15f - i * 0.12f) / 0.45f);
                f = 1f - (1f - f) * (1f - f);
                var ic = new Vector2(B.x + 72, y + 40);
                Disc(ic, 30, new Color(1, 1, 1, 0.08f));
                Icon(i, ic, 34, Color.white);
                Label(new Rect(B.x + 122, y + 4, 330, 40), t.Name, 32, Color.white, F.Bold, TextAnchor.MiddleLeft);
                Label(new Rect(B.x + 122, y + 42, 420, 32), t.Stat, 24, new Color(1, 1, 1, 0.62f * f), F.Body, TextAnchor.MiddleLeft);
                var col = t.Score01 >= 0.7f ? Pal.Go : t.Score01 >= 0.4f ? Pal.Sky : Pal.Stop;
                var bar = new Rect(B.x + 520, y + 28, 280, 22);
                Round(bar, new Color(1, 1, 1, 0.08f), 11);
                if (t.Score01 * f > 0.02f) Round(new Rect(bar.x, bar.y, Mathf.Max(22, bar.width * t.Score01 * f), bar.height), col, 11);
                Label(new Rect(bar.xMax + 10, y + 18, 70, 42), Mathf.RoundToInt(t.Score01 * 100f * f).ToString(), 30, new Color(col.r, col.g, col.b, f), F.Bold, TextAnchor.MiddleRight);
            }

            // illustrative curve
            var C = new Rect(1080, 52, 730, 400);
            Card(C, Pal.PanelA);
            Label(new Rect(C.x + 40, C.y + 18, 650, 44), "REACTION SPEED BY AGE", 28, Pal.Sky, F.Bold, TextAnchor.MiddleLeft);
            Label(new Rect(C.x, C.y + 18, C.width - 40, 44), "illustrative", 24, Pal.Dim, F.Body, TextAnchor.MiddleRight);
            var P = new Rect(C.x + 50, C.y + 104, C.width - 100, 168);
            float X(float a) => P.x + (Mathf.Clamp(a, 16, 60) - 16) / 44f * P.width;
            float Y(float a) => P.y + (1f - Curve(a)) * P.height;
            Round(new Rect(P.x, P.yMax + 4, P.width, 2), new Color(1, 1, 1, 0.12f), 1);
            for (int i = 0; i < 88; i++)
            {
                float a = 16 + i * 0.5f, x = X(a), y = Y(a + 0.25f);
                Fill(new Rect(x, y, P.width / 88f + 1f, P.yMax - y), new Color(0.12f, 0.21f, 0.33f));
            }
            for (float a = 16; a <= 60; a += 0.2f) Disc(new Vector2(X(a), Y(a)), 3.4f, Pal.Sky);
            foreach (int a in new[] { 16, 24, 40, 60 })
                Label(new Rect(X(a) - 40, P.yMax + 10, 80, 34), a.ToString(), 24, a == 24 ? Pal.Sky : Pal.Dim, F.Bold);
            Label(new Rect(X(24) + 22, P.yMax + 10, 200, 34), "peak", 22, Pal.Sky, F.Body, TextAnchor.MiddleLeft);
            if (_revealed)
            {
                float xa = X(_age), ya = Y(_age);
                for (float y = ya + 18; y < P.yMax; y += 12) Fill(new Rect(xa - 1.5f, y, 3, 6), new Color(Pal.Gold.r, Pal.Gold.g, Pal.Gold.b, 0.6f * after));
                Glow(new Vector2(xa, ya), 46, new Color(Pal.Gold.r, Pal.Gold.g, Pal.Gold.b, 0.35f * after));
                Disc(new Vector2(xa, ya), 15, Color.white);
                Disc(new Vector2(xa, ya), 11, Pal.Gold);
                bool below = ya - 62 < P.y - 10;
                Pill(Mathf.Clamp(xa, P.x + 40, P.xMax - 40), below ? ya + 26 : ya - 62, "YOU", 22, Pal.Gold, Pal.Ink, F.Bold, 16f, 34);
            }
            Label(new Rect(C.x + 40, C.y + 318, C.width - 80, 30), "Esports study: in-game reaction speed starts to slow at 24", 23, Pal.Dim, F.Body, TextAnchor.MiddleLeft);
            Label(new Rect(C.x + 40, C.y + 350, C.width - 80, 30), "Thompson, Blair & Henrey, PLOS ONE 2014", 23, Pal.Faint, F.Body, TextAnchor.MiddleLeft);

            // initials, then today's board
            var R = new Rect(1080, 472, 730, 518);
            Card(R, Pal.PanelA);
            if (!_saved)
            {
                Label(new Rect(R.x, R.y + 40, R.width, 48), "ENTER YOUR INITIALS", 32, Color.white, F.Bold);
                Label(new Rect(R.x, R.y + 82, R.width, 34), "type them, or use + / -", 22, Pal.Dim);
                for (int i = 0; i < 3; i++)
                {
                    float x = R.center.x - 190 + i * 140;
                    bool cur = i == Mathf.Min(_slot, 2);
                    if (Btn(new Rect(x, R.y + 130, 100, 56), "+", 40, new Color(1, 1, 1, 0.1f), Color.white)) { _initials[i] = Next(_initials[i], 1); _slot = i + 1; }
                    var box = new Rect(x, R.y + 196, 100, 112);
                    Round(box, cur ? new Color(Pal.Gold.r, Pal.Gold.g, Pal.Gold.b, 0.14f) : new Color(0, 0, 0, 0.25f), 16);
                    Stroke(box, cur ? Pal.Gold : Pal.Line, cur ? 3 : 2, 16);
                    Label(box, _initials[i].ToString(), 84, cur ? Pal.Gold : Color.white, F.Head);
                    if (Btn(new Rect(x, R.y + 318, 100, 56), "-", 40, new Color(1, 1, 1, 0.1f), Color.white)) { _initials[i] = Next(_initials[i], -1); _slot = i + 1; }
                }
                if (Btn(new Rect(R.center.x - 170, R.y + 406, 340, 72), "SAVE", 38, Pal.Gold, Pal.Ink, 36)) SaveScore(new string(_initials));
            }
            else
            {
                Label(new Rect(R.x + 44, R.y + 18, 600, 50), "TODAY'S TOP 10", 30, Pal.Gold, F.Bold, TextAnchor.MiddleLeft);
                var top = _board.Top(Leaderboard.Today, 10);
                Board(new Rect(R.x, R.y - 18, R.width, R.height), top, _last, 39f);
                float left = Mathf.Max(0, 8f - (Now - _stageAt));
                Label(new Rect(R.x, R.yMax - 38, R.width, 32), $"next player in {Mathf.CeilToInt(left)}  ·  click to skip", 22, Pal.Dim);
            }
            Label(new Rect(0, 1036, 1920, 34), "Just for fun. Not a medical or real-age test. Results vary with screen and mouse.", 22, Pal.Faint);
        }

        static float Curve(float age) => age <= 24 ? 1f : Mathf.Clamp01(1f - (age - 24f) * 0.016f - Mathf.Pow(Mathf.Max(0, age - 24f) / 40f, 2f) * 0.3f);
    }
}
