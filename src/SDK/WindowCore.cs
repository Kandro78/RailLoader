using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;

namespace RailLoader.SDK
{
    // Built like the game's own Options screen (t1): a tab control (dpg) with pages (cvh) of labels (avo), checkboxes
    // (aad/eki), sliders (ebu/c8b), drop-downs (aw9) and buttons (dak), with the same skin values from wj.
    // From the Underrail Cheat Menu's CheatWindow, where each fix here was found in game.
    internal sealed class WindowCore : daj, amj
    {
        // Layout values, same defaults and skin overrides as t1.
        private readonly string font = egg.aq;
        private readonly int top = 20, bottom = 20, left = 20, spacing = 10, columnWidth = 475, labelWidth = 200, controlWidth = 265,
            labelInset = 15, labelHeight = 22, controlHeight = 25, lineOffset;
        private readonly wj skin = FittingSkin();

        // At 1280x960 and 1280x1024 the game's automatic UI size is Large, whose window is 1400 wide.
        private static wj FittingSkin()
        {
            wj own = wj.a();
            return !own.c() && R.W(own.fu) > R.W(a2x.a()) ? wj.a(TimelapseVertigo.Common.Settings.UiSize.Small) : own;
        }

        private readonly bool classic;

        private dpg tabs;
        private esj tabHeader;
        private dak closeButton;
        private cvh page;
        private string title; // of the current tab, without the number of a continuation
        private int column, y, pageHeight;
        private int floor; // bottom of the last header or note: a taller control below must not reach above it
        private readonly List<Action> refreshers = new List<Action>();
        private readonly dsy tooltip;

        public bool IsOpen { get; private set; }

        public WindowCore(string windowTitle)
        {
            classic = skin.c();
            esj screen = a2x.a(), size;
            if (!classic)
            {
                font = skin.hh; top = skin.hj; bottom = skin.hk; left = skin.hl; spacing = skin.hm; columnWidth = skin.hn;
                labelWidth = skin.ho; controlWidth = skin.hp; labelInset = skin.hq; labelHeight = skin.hr; controlHeight = skin.hs;
                size = skin.fu;
            }
            else
            {
                size = new esj(Math.Min(1240, R.W(screen) - 20), Math.Min(800, R.H(screen) - 20));
                columnWidth = (R.W(size) - 2 * left) / 2;
                labelWidth = 200 + Math.Max(0, columnWidth - 475) / 2;
                controlWidth = columnWidth - labelWidth - 10;
            }
            lineOffset = egg.b(font);
            Focusable = true;
            BuildFrame(size, screen, windowTitle);
            tooltip = new dsy(this, this, esj.a(), 400, null, null, 500, false, true);
            tooltip.a(true);
        }

        // ---- frame ----

        private void BuildFrame(esj size, esj screen, string windowTitle)
        {
            this.c();
            tabs = new dpg { Size = size };
            if (classic)
            {
                tabHeader = new esj(160, 35);
                tabs.b(tabHeader);
                tabs.a(new esj(2, 2));
                tabs.a(5);
                tabs.a(new Point(0, 6));
                tabs.b(bo1.y);
                tabs.a(R.Static<string>(typeof(egg), "b"));
                R.Set(tabs, "n", bo1.m);
            }
            else
            {
                tabHeader = skin.hi;
                tabs.b(tabHeader);
                tabs.a(skin.fx);
                tabs.a(skin.fy);
                tabs.a(skin.fz);
                tabs.a(new Point(0, skin.f0));
                tabs.b(skin.f);
                tabs.b(skin.e5);
                tabs.a((esj?)skin.e6);
                R.Set(tabs, "n", skin.f);
                R.Set(tabs, "o", skin.cc);
                R.Set(tabs, "p", (esj?)skin.cd);
            }
            tabs.a(new Color(255, 255, 255, 255));
            tabs.d(new Color(174, 87, 0, 255));
            tabs.b(new Color(255, 255, 255, 255));
            tabs.c(new Color(255, 255, 255, 255));
            tabs.Location = new Point(Math.Max(0, (R.W(screen) - R.W(size)) / 2), Math.Max(0, (R.H(screen) - R.H(size)) / 2));
            tabs.b();
            aox(tabs);

            closeButton = new dak { Text = "Close" };
            closeButton.c((EventHandler<b25>)((s, e) => Close()));
            StyleButton(closeButton);
            closeButton.Size = new esj(Math.Max(R.W(closeButton.Size), NeededWidth(closeButton)), R.H(closeButton.Size));
            int insetX = classic ? 35 : R.W(skin.fv), insetY = classic ? 25 : R.H(skin.fv);
            closeButton.Location = new Point(tabs.Location.X + R.W(size) - R.W(closeButton.Size) - insetX, tabs.Location.Y + R.H(size) - R.H(closeButton.Size) - insetY);
            e4z.j(closeButton);
            aox(closeButton);

            avo footer = Label(closeButton.Location.X - tabs.Location.X - left - 30);
            footer.Color = adi.a;
            footer.Location = new Point(tabs.Location.X + left + 10, closeButton.Location.Y + (R.H(closeButton.Size) - R.H(footer.Size)) / 2);
            footer.Text = Fit(font, windowTitle, R.W(footer.Size));
            aox(footer);

            // Rows end above the Close button.
            pageHeight = closeButton.Location.Y - tabs.Location.Y - tabs.f() - R.H(tabHeader) - 6;
        }

        public string OpenTab => tabs.m() is cvh p ? p.Text : null;

        public void Show(euz screen, string tab)
        {
            EndTab();
            List<cvh> pages = tabs.n().OfType<cvh>().ToList();
            // Headers fill the frame, but don't get wider than a third of it.
            int overlap = R.W(tabs.p());
            tabs.b(new esj((R.W(tabs.Size) - overlap) / Math.Max(3, pages.Count) + overlap, R.H(tabHeader)));
            cvh open = pages.FirstOrDefault(p => p.Text == tab);
            if (open != null) tabs.e(open);
            IsOpen = true;
            screen.aox(this);
            a9();
        }

        public void Close()
        {
            if (!IsOpen) return;
            IsOpen = false;
            a9();
            a(cku.b);
            z();
        }

        public void Refresh() { foreach (Action r in refreshers) r(); }

        private void StyleButton(dak button)
        {
            if (classic)
            {
                button.Size = new esj(120, 35);
                button.Font = R.Static<string>(typeof(egg), "b");
                button.d = bo1.y;
                button.TextLabelOffset = new Point(0, 6);
            }
            else
            {
                button.Size = skin.f3;
                button.Font = skin.f5;
                button.TextLabelOffset = new Point(0, skin.f4);
                button.d = skin.f;
                button.f = skin.e3;
                button.e = skin.e4;
            }
            button.g = adi.a;
        }

        // ---- every frame: tooltips, open drop-downs, tab keys ----

        private readonly Dictionary<euz, Func<string>> tips = new Dictionary<euz, Func<string>>();
        private readonly List<euz> lastRow = new List<euz>();
        private euz hovered;
        private string entryTip;
        private readonly Dictionary<aw9, Func<object, string>> fullLabels = new Dictionary<aw9, Func<object, string>>();

        public override void iv(e6d A_0, cp9 A_1)
        {
            // Hit-tested here rather than with IsMousedOver, which labels never get. e6d.b() is the mouse in UI coordinates.
            MouseState mouse = A_0.b();
            bool Under(euz c)
            {
                Point at = c.at();
                return Shown(c) && new Rectangle(at.X, at.Y, R.W(c.Size), R.H(c.Size)).Contains(mouse.X, mouse.Y);
            }
            euz over = null;
            entryTip = null;
            // The entry under the mouse in an open drop-down shows its full text if it was cut to fit.
            foreach (var kv in fullLabels)
            {
                if (R.H(kv.Key.Size) <= controlHeight || !Shown(kv.Key)) continue;
                zt entry = kv.Key.Controls.OfType<zt>().FirstOrDefault(Under);
                if (entry == null) continue;
                string full = entry.Tag == null ? null : kv.Value(entry.Tag);
                if (!string.IsNullOrEmpty(full) && full != entry.Text) { over = entry; entryTip = full; }
                break;
            }
            over = over ?? tips.Keys.FirstOrDefault(Under);
            if (over != hovered)
            {
                hovered = over;
                tooltip.b();
            }
            FitOpenLists();
            PollTabKeys();
            ds6.a();
            tooltip.a(A_0);
            base.iv(A_0, A_1);
            ds6.a(A_1, A_0);
        }

        // An open drop-down grows downward and only takes clicks inside its page: move it up until its list ends above
        // the Close button, and to the end of the page's children, which draw and click on top.
        private readonly Dictionary<aw9, int> comboY = new Dictionary<aw9, int>();

        private void FitOpenLists()
        {
            foreach (var kv in comboY)
            {
                aw9 combo = kv.Key;
                int at = kv.Value;
                if (R.H(combo.Size) > controlHeight && combo.Parent != null)
                {
                    int pageBottom = R.H(combo.Parent.Size) > 0 ? combo.Parent.at().Y + R.H(combo.Parent.Size) : int.MaxValue;
                    int overflow = combo.Parent.at().Y + at + R.H(combo.Size) - (Math.Min(pageBottom, closeButton.at().Y) - 4);
                    if (overflow > 0) at = Math.Max(0, at - overflow);
                    var siblings = combo.Parent.Controls;
                    if (siblings[siblings.Count - 1] != combo) combo.Parent.d(combo);
                }
                if (combo.Location.Y != at) combo.Location = new Point(combo.Location.X, at);
            }
        }

        // Visible with all its parents (other tab pages are hidden).
        private static bool Shown(euz c)
        {
            for (; c != null; c = c.Parent) if (!c.Visible) return false;
            return true;
        }

        // The tooltip manager asks for the hovered control's text.
        public ecs yf(euz A_0)
        {
            if (hovered == null) return null;
            string text = hovered is zt && entryTip != null ? entryTip : null;
            if (text == null && tips.TryGetValue(hovered, out Func<string> tip)) Guard.Run(tip, () => text = tip());
            if (string.IsNullOrEmpty(text)) return null;
            var result = new ecs();
            var paragraphs = R.Get<List<dl6>>(result, "a"); // field a; C# sees the method a(int, int)
            foreach (string line in text.Replace("\r", "").Split('\n'))
                paragraphs.Add(new dl6(new List<bph> { new bph(new d22(cq4.c(), adi.c), line.Length == 0 ? " " : Printable(cq4.c(), line)) }));
            Point pos = hovered.at();
            tooltip.a((Rectangle?)new Rectangle(pos.X, pos.Y, R.W(hovered.Size), R.H(hovered.Size)));
            return result;
        }

        public void Tip(Func<string> text) { foreach (euz c in lastRow) tips[c] = text; }

        protected override void g6(object A_0, ane A_1)
        {
            base.vx(A_0, A_1);
            if (A_1.a != Keys.Escape) return;
            e4z.j();
            Close();
        }

        private KeyboardState lastKeys = Keyboard.GetState();

        // Page Up/Down and Ctrl+Tab, polled: the key handler above doesn't receive them.
        private void PollTabKeys()
        {
            KeyboardState keys = Keyboard.GetState();
            bool Pressed(Keys k) => keys.IsKeyDown(k) && !lastKeys.IsKeyDown(k);
            bool ctrl = keys.IsKeyDown(Keys.LeftControl) || keys.IsKeyDown(Keys.RightControl);
            bool shift = keys.IsKeyDown(Keys.LeftShift) || keys.IsKeyDown(Keys.RightShift);
            int step = Pressed(Keys.PageDown) || ctrl && !shift && Pressed(Keys.Tab) ? 1 : Pressed(Keys.PageUp) || ctrl && shift && Pressed(Keys.Tab) ? -1 : 0;
            lastKeys = keys;
            if (step == 0) return;
            List<cvh> pages = tabs.n().OfType<cvh>().ToList();
            if (pages.Count > 0) tabs.e(pages[(Math.Max(0, pages.IndexOf(tabs.m() as cvh)) + step + pages.Count) % pages.Count]);
        }

        // ---- page building ----

        public void Tab(string text)
        {
            EndTab();
            title = text;
            column = 0;
            y = top;
            floor = 0;
            page = new cvh { Text = text };
            tabs.n().Add(page);
        }

        public void NextColumn()
        {
            if (column == 0) { y = top; floor = 0; column++; return; }
            string first = title;
            int number = tabs.n().OfType<cvh>().Count(p => p.Text == first || p.Text.StartsWith(first + " (")) + 1;
            Tab(first + " (" + number + ")");
            title = first;
        }

        // Starts a new column when a row of this height doesn't fit any more.
        private void Room(int height)
        {
            if (page == null) Tab("General");
            if (y + height > pageHeight - bottom && y > top) NextColumn();
        }

        // Drop-downs go on last so their lists draw over the rows below (as in t1.f()).
        private readonly List<aw9> combos = new List<aw9>();

        private void EndTab()
        {
            for (int i = combos.Count - 1; i >= 0; i--) { page.aox(combos[i]); comboY[combos[i]] = combos[i].Location.Y; }
            combos.Clear();
        }

        public void Header(string text)
        {
            Room(labelHeight * 3); // not alone at the end of a column
            Line(text, adi.c, spacing); // the game's highlight orange
        }

        public void Note(string text) { Room(labelHeight); Line(text, adi.a, spacing / 2); }

        public void Paragraph(string text)
        {
            string line = "";
            var lines = new List<string>();
            int width = labelWidth + controlWidth - 1;
            foreach (string word in (text ?? "").Split(new[] { ' ', '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries))
            {
                if (line.Length > 0 && TextWidth(font, Printable(font, line + " " + word)) > width) { lines.Add(line); line = "  "; }
                line = line.Length == 0 ? word : line + " " + word;
            }
            lines.Add(line);
            // Kept together, unless it is longer than a whole column.
            Room(Math.Min(lines.Count * (labelHeight + lineOffset), pageHeight - bottom - top));
            for (int i = 0; i < lines.Count; i++) { Room(labelHeight); Line(lines[i], adi.a, i == lines.Count - 1 ? spacing : 0); }
        }

        private void Line(string text, Color color, int after)
        {
            lastRow.Clear();
            avo label = Label(labelWidth + controlWidth);
            label.a(cab.a);
            label.Text = Fit(font, text, R.W(label.Size) - 1);
            label.Color = color;
            label.Location = new Point(left + column * columnWidth, y + lineOffset);
            page.aox(label);
            lastRow.Add(label);
            if (label.Text != text) Tip(() => text);
            floor = label.Location.Y + R.H(label.Size) + 1;
            y = label.Location.Y + R.H(label.Size) + after;
        }

        public void Separator()
        {
            Room(2 + spacing * 3);
            lastRow.Clear();
            page.aox(new cxh { Size = new esj(controlWidth + labelWidth, 2), Location = new Point(left + column * columnWidth, y + spacing) });
            y += 2 + spacing * 3;
        }

        public void Value(string text, Func<string> value, bool highlight)
        {
            avo label = Label(controlWidth - 10);
            label.a(cab.a);
            label.Color = highlight ? adi.c : adi.a;
            void Show() => Guard.Run(value, () => label.Text = Fit(font, value() ?? "", R.W(label.Size) - 1));
            Show();
            refreshers.Add(Show);
            label.Location = new Point(10, lineOffset);
            Row(text, label, null, false);
            Tip(value);
        }

        public void Toggle(string text, Func<bool> get, Action<bool> set)
        {
            cao box = CheckBox();
            bool updating = false;
            void Show() { updating = true; Guard.Run(get, () => box.Checked = get()); updating = false; }
            Show();
            box.c((EventHandler<c1>)((s, e) => { if (!updating) Guard.Run(set, () => set(box.Checked)); }));
            refreshers.Add(Show);
            Row(text, box, null, true);
        }

        public void Button(string text, string caption, Action click)
        {
            dak button = MakeButton(caption, click, () => click());
            int width = classic ? Math.Max(120, controlWidth * 55 / 100) : R.W(button.Size);
            button.Size = new esj(Math.Min(controlWidth, Math.Max(width, NeededWidth(button))), R.H(button.Size));
            Row(text, button, null, true);
        }

        private dak MakeButton(string caption, Delegate owner, Action click)
        {
            dak button = new dak { Text = caption };
            StyleButton(button);
            button.c((EventHandler<b25>)((s, e) => { Guard.Run(owner, click); if (IsOpen) Refresh(); }));
            e4z.j(button);
            return button;
        }

        public void Slider(string text, int min, int max, int step, Func<int> get, Action<int> set, Func<int, string> format)
        {
            int valueWidth = Math.Max(classic ? 50 : skin.hu, Math.Max(TextWidth(font, format(min)), TextWidth(font, format(max))) + 6);
            avo value = Label(valueWidth);
            value.Location = new Point(10, lineOffset);
            oz slider = classic ? (oz)new c8b() : new ebu();
            slider.b(min);
            slider.a(max);
            slider.Size = new esj(controlWidth - Math.Max(50, valueWidth + 10), classic ? 27 : R.H(skin.bq));
            slider.c(step);
            slider.d(step * 5);
            bool updating = false;
            void Show() { updating = true; Guard.Run(get, () => slider.e(get())); value.Text = format(slider.l()); updating = false; }
            Show();
            slider.f((EventHandler<c1>)((s, e) =>
            {
                value.Text = format(slider.l());
                if (!updating) Guard.Run(set, () => set(slider.l()));
            }));
            refreshers.Add(Show);
            Row(text, slider, value, false);
        }

        public void Dropdown(string text, List<object> options, Func<object, string> label, Func<object> get, Action<object> set, Delegate owner)
        {
            aw9 combo = null;
            // Entries and the shown selection share this text: cut long ones to the closed box, which is the narrower one.
            combo = new aw9(options, o => o == null ? "" : combo == null ? label(o) : Fit(combo.f(), label(o), ComboTextRoom(combo)));
            fullLabels[combo] = label;
            combo.Size = new esj(controlWidth, controlHeight);
            combo.a(font);
            combo.Gravity = axy.c;
            bool updating = false;
            void Show()
            {
                updating = true;
                Guard.Run(owner, () => { object now = get(); if (now != null && !Equals(combo.l(), now) && options.Contains(now)) combo.b(options[options.IndexOf(now)]); });
                updating = false;
            }
            Show();
            combo.a((EventHandler<c1>)((s, e) => { if (!updating) Guard.Run(owner, () => set(combo.l())); }));
            refreshers.Add(Show);
            Row(text, combo, null, false);
        }

        public void TextInput(string text, int maxLength, Func<string> get, string caption, Action<string> set)
        {
            euz holder = new ec9();
            int height = Math.Max(classic ? 30 : Math.Max(controlHeight + 6, R.H(skin.f3)), 2 * R.H(FrameSlice()) + 2);
            c68 box = new c68();
            dak button = MakeButton(caption, set, () => set(box.Text ?? ""));
            int buttonWidth = Math.Max(controlWidth / 3, NeededWidth(button));
            button.Size = new esj(buttonWidth, height);
            button.Location = new Point(controlWidth - buttonWidth, 0);
            // The game's text box draws its frame only while hovered: an empty button behind it shows where to type.
            // The box's black fill would cover the frame's left border, so it is inset.
            dak frame = new dak { Text = "" };
            StyleButton(frame);
            frame.Size = new esj(controlWidth - buttonWidth - 6, height);
            int inset = Math.Max(3, height / 8);
            box.Location = new Point(inset, 0);
            box.Size = new esj(R.W(frame.Size) - inset, height);
            if (classic)
            {
                R.Set(box, "e", bo1.b);
                box.a(egg.am);
            }
            else
            {
                R.Set(box, "e", skin.f);
                box.f = skin.fg;
                box.g = skin.fh;
                box.a(skin.fo);
                box.a(skin.fp);
            }
            box.b(maxLength);
            Guard.Run(get, () => box.Text = get() ?? "");
            holder.aox(frame);
            holder.aox(box);
            holder.aox(button);
            holder.Size = new esj(controlWidth, height);
            Row(text, holder, null, false);
            lastRow.Add(box);
            lastRow.Add(button);
        }

        private cao CheckBox()
        {
            cao box;
            if (classic)
            {
                eki c = new eki();
                c.a(new Point(10, lineOffset));
                c.a(A_0: true);
                c.a(adi.a);
                c.c(adi.b);
                c.b(font);
                box = c;
            }
            else
            {
                aad m = new aad();
                m.a(new Point(10, lineOffset));
                m.a(A_0: true);
                m.a(adi.a);
                m.c(adi.b);
                m.a(font);
                box = m;
            }
            e4z.g(box);
            return box;
        }

        private avo Label(int width)
        {
            avo label = new avo();
            label.a(font);
            label.Color = adi.a;
            label.Size = new esj(width, labelHeight);
            return label;
        }

        private void Row(string text, euz control, euz extra, bool center)
        {
            Room(Math.Max(labelHeight, R.H(control.Size)));
            avo label = Label(labelWidth - labelInset);
            label.a(cab.c);
            // A control taller than the label is centred on it and reaches above y: keep it below the line before.
            int shift = classic ? 0 : (R.H(control.Size) - R.H(label.Size)) / 2;
            if (y + control.Location.Y - shift < floor) y = floor + shift - control.Location.Y;
            int x = left + column * columnWidth;
            // A long label first takes the free room left of the column, then the gap before the control.
            int over = TextWidth(font, text) + 1 - R.W(label.Size);
            int growLeft = Math.Max(0, Math.Min(over, column == 0 ? left - 2 : columnWidth - labelWidth - controlWidth - 4));
            int growRight = Math.Max(0, Math.Min(over - growLeft, labelInset - 4 + (center ? (controlWidth - R.W(control.Size)) / 2 : 0)));
            label.Size = new esj(R.W(label.Size) + growLeft + growRight, labelHeight);
            label.Location = new Point(x - growLeft, y + lineOffset);
            label.Text = Fit(font, text, R.W(label.Size) - 1);
            page.aox(label);
            control.Location = new Point(control.Location.X + x + labelWidth + (center ? (controlWidth - R.W(control.Size)) / 2 : 0), control.Location.Y + y - shift);
            if (control is aw9 combo) combos.Add(combo); else page.aox(control);
            lastRow.Clear();
            lastRow.Add(label);
            lastRow.Add(control);
            if (label.Text != text) Tip(() => text);
            y = Math.Max(control.Location.Y + R.H(control.Size), label.Location.Y + labelHeight) + spacing;
            if (extra == null) return;
            extra.Location = new Point(extra.Location.X + control.Location.X + R.W(control.Size),
                extra.Location.Y + control.Location.Y + (classic ? 0 : (R.H(control.Size) - R.H(extra.Size)) / 2));
            page.aox(extra);
        }

        // ---- measuring ----

        // The game's 9-slice draw loses an edge below two corner slices. Slice = dak.e, else texture / (9, 3) (dak.iv).
        private esj FrameSlice()
        {
            dak probe = new dak();
            StyleButton(probe);
            if (probe.e.HasValue) return probe.e.Value;
            Texture2D tex = string.IsNullOrEmpty(probe.d) ? null : dr3.a().GetResource<Texture2D>(probe.d);
            return tex == null ? new esj(0, 0) : new esj(tex.Width / 9, tex.Height / 3);
        }

        private static int TextWidth(string fontName, string text)
        {
            if (string.IsNullOrWhiteSpace(text) || string.IsNullOrEmpty(fontName)) return 0;
            try { SpriteFont f = dr3.a()?.GetResource<SpriteFont>(fontName); return f == null ? 0 : (int)Math.Ceiling(f.MeasureString(text).X); }
            catch (ArgumentException) { return 0; } // a character the game's font lacks
        }

        private static int NeededWidth(dak button) => TextWidth(button.Font, button.Text) + 8;

        private static string Fit(string fontName, string text, int width)
        {
            text = Printable(fontName, text);
            if (width <= 0 || TextWidth(fontName, text) <= width) return text;
            for (int n = text.Length - 1; n > 0; n--)
            {
                string cut = text.Substring(0, n).TrimEnd() + "...";
                if (TextWidth(fontName, cut) <= width) return cut;
            }
            return text;
        }

        // Mod names and error messages may hold characters the game's font can't draw, which throws inside its label.
        private static string Printable(string fontName, string text)
        {
            SpriteFont f = string.IsNullOrEmpty(fontName) ? null : dr3.a()?.GetResource<SpriteFont>(fontName);
            text = (text ?? "").Replace("\r", "").Replace('\n', ' ');
            return f == null || f.DefaultCharacter.HasValue ? text : new string(text.Select(c => f.Characters.Contains(c) ? c : '?').ToArray());
        }

        // The closed box's text room: caption offset and arrow (dak.s or a third of its texture, dak.u from the right edge).
        private static int ComboTextRoom(aw9 combo)
        {
            dak b = combo.Controls.OfType<dak>().FirstOrDefault();
            if (b == null) return 0;
            int w = R.W(b.Size);
            int arrow = string.IsNullOrEmpty(b.r) ? 0 : R.W(b.u) + (b.s.HasValue ? R.W(b.s.Value) : (dr3.a()?.GetResource<Texture2D>(b.r)?.Width ?? 0) / 3);
            return Math.Min(w - 14, w - Math.Abs(b.TextLabelOffset.X) - arrow) - 1;
        }
    }
}
