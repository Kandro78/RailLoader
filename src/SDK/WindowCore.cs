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
        private readonly int top = 20, left = 20, spacing = 10, columnWidth = 475, labelInset = 15, labelHeight = 22, controlHeight = 25, lineOffset;
        private int labelWidth = 200, controlWidth = 265; // of the current tab, see WideLabels
        private readonly int normalLabelWidth, normalControlWidth, tabRows;
        private readonly string windowTitle;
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
        private readonly Dictionary<cvh, List<Action>> rows = new Dictionary<cvh, List<Action>>();
        private List<Action> refreshers => rows[page];
        private cvh shown; // the tab whose rows were read last
        private readonly Func<Exception, bool> handled;
        private readonly Action closing;
        private readonly dsy tooltip;

        public bool IsOpen { get; private set; }

        public WindowCore(string windowTitle, int tabRows, Func<Exception, bool> handled, Action closing)
        {
            this.handled = handled;
            this.closing = closing;
            this.windowTitle = windowTitle;
            this.tabRows = Math.Max(1, tabRows);
            classic = skin.c();
            esj screen = a2x.a(), size;
            if (!classic)
            {
                font = skin.hh; top = skin.hj; left = skin.hl; spacing = skin.hm; columnWidth = skin.hn;
                labelWidth = skin.ho; controlWidth = skin.hp; labelInset = skin.hq; labelHeight = skin.hr; controlHeight = skin.hs;
                size = this.tabRows == 1 ? skin.fu : new esj(R.W(skin.fu), Math.Min(R.H(screen) - 20, R.H(skin.fu) + this.tabRows * R.H(skin.hi)));
            }
            else
            {
                size = new esj(Math.Min(1240, R.W(screen) - 20), Math.Min(this.tabRows == 1 ? 800 : 940, R.H(screen) - 20));
                columnWidth = (R.W(size) - 2 * left) / 2;
                labelWidth = 200 + Math.Max(0, columnWidth - 475) / 2;
                controlWidth = columnWidth - labelWidth - 10;
            }
            normalLabelWidth = labelWidth;
            normalControlWidth = controlWidth;
            lineOffset = egg.b(font);
            Focusable = true;
            BuildFrame(size, screen);
            tooltip = new dsy(this, this, esj.a(), 400, null, null, 500, false, true);
            tooltip.a(true);
        }

        // ---- frame ----

        private void BuildFrame(esj size, esj screen)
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
            // The page starts below one header row plus this offset (the open tab's lift): more rows need more of it.
            tabLift = tabs.f();
            tabs.a(tabLift + (tabRows - 1) * R.H(tabHeader));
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

            footerLeft = closeButton.Location.X;

            // Rows end above the Close button.
            pageHeight = closeButton.Location.Y - tabs.Location.Y - tabs.f() - R.H(tabHeader) - 6;
        }

        private int tabLift, footerLeft;
        private avo changedCount;

        /// A button in the bottom row, left of the ones already there.
        public void FooterButton(string caption, Action click, string tip)
        {
            dak button = MakeButton(caption, click, click);
            button.Size = new esj(Math.Max(R.W(closeButton.Size), NeededWidth(button) + 16), R.H(closeButton.Size));
            footerLeft -= R.W(button.Size) + R.W(closeButton.Size) / 10;
            button.Location = new Point(footerLeft, closeButton.Location.Y);
            aox(button);
            if (!string.IsNullOrEmpty(tip)) tips[button] = () => tip;
        }

        private void Footer()
        {
            int y = closeButton.Location.Y + (R.H(closeButton.Size) - labelHeight) / 2, x = tabs.Location.X + left + 10;
            int countWidth = changed.Count == 0 ? 0 : TextWidth(font, CountText(changed.Values.Sum(c => c.Count))) + 6;
            avo footer = Label(footerLeft - x - 20 - countWidth);
            footer.Location = new Point(x, y);
            footer.Text = Fit(font, windowTitle, R.W(footer.Size));
            aox(footer);
            if (countWidth == 0) return;
            changedCount = Label(countWidth);
            changedCount.a(cab.c);
            changedCount.Color = adi.c;
            changedCount.Location = new Point(footerLeft - countWidth - 15, y);
            aox(changedCount);
        }

        private bool countsDefaults, countsPredicates;
        private string CountText(int n) => countsDefaults
            ? (countsPredicates ? "Total " + n : n + " changed")
            : n + " switched on";

        // ---- tabs: names count what is switched on, headers take several rows ----

        private readonly Dictionary<cvh, string> titles = new Dictionary<cvh, string>();
        private readonly Dictionary<cvh, List<string>> sections = new Dictionary<cvh, List<string>>();
        private readonly Dictionary<cvh, List<Func<bool>>> changed = new Dictionary<cvh, List<Func<bool>>>();

        /// Counts the row just added in its tab's name while this is true.
        public void Count(Func<bool> on, bool nonDefault = false)
        {
            if (nonDefault) countsDefaults = true;
            else countsPredicates = true;
            if (!changed.TryGetValue(page, out var list)) changed[page] = list = new List<Func<bool>>();
            var safe = Safe<object, bool>(on, _ => on(), false);
            list.Add(() => safe(null));
        }

        private int ChangedOn(cvh p) => changed.TryGetValue(p, out var list) ? list.Count(on => on()) : 0;

        private void ShowCounts()
        {
            if (changed.Count == 0) return;
            int total = 0;
            foreach (cvh p in changed.Keys)
            {
                int n = ChangedOn(p);
                total += n;
                string text = n > 0 ? titles[p] + " (" + n + ")" : titles[p];
                if (p.Text == text) continue;
                p.Text = text;
                // The game copies the page title to a separate button during layout.
                foreach (dak header in tabs.Controls.OfType<dak>())
                    if (header.Tag == p) header.Text = text;
            }
            string count = total == 0 ? "" : CountText(total);
            if (changedCount.Text != count) changedCount.Text = count;
        }

        // The game lays all headers out in one row whenever a tab changes: put them in rows before each draw.
        private void LayoutTabs()
        {
            if (tabRows == 1) return;
            esj header = tabs.q();
            int step = R.W(header) - R.W(tabs.p()), perRow = PerRow;
            List<cvh> pages = tabs.n().OfType<cvh>().ToList();
            foreach (dak b in tabs.Controls.OfType<dak>())
            {
                int i = pages.IndexOf(b.Tag as cvh);
                if (i < 0) continue;
                var at = new Point(i % perRow * step, i / perRow * R.H(header) + (b.Checked ? 0 : tabLift));
                var size = new esj(R.W(header), R.H(header) + (b.Checked ? tabLift : 0));
                if (b.Location != at) b.Location = at;
                if (R.W(b.Size) != R.W(size) || R.H(b.Size) != R.H(size)) b.Size = size;
            }
        }

        private int PerRow => (titles.Count + tabRows - 1) / tabRows;

        private void TabTips()
        {
            if (titles.Count < 2) return;
            foreach (dak b in tabs.Controls.OfType<dak>())
                if (b.Tag is cvh p && titles.ContainsKey(p))
                    tips[b] = () => (sections[p].Count == 0 ? "" : string.Join(", ", sections[p]) + "\n") + "Ctrl+Tab or Page Up / Page Down switch tabs.";
        }

        public string OpenTab => tabs.m() is cvh p ? titles[p] : null;

        public void Show(euz screen, string tab)
        {
            EndTab();
            Footer();
            TabTips();
            List<cvh> pages = tabs.n().OfType<cvh>().ToList();
            // Headers fill the frame, but don't get wider than a third of it.
            int overlap = R.W(tabs.p());
            tabs.b(new esj((R.W(tabs.Size) - overlap) / Math.Max(3, PerRow) + overlap, R.H(tabHeader)));
            cvh open = pages.FirstOrDefault(p => titles[p] == tab);
            if (open != null) tabs.e(open);
            IsOpen = true;
            Refresh();
            screen.aox(this);
            a9();
        }

        public void Close()
        {
            if (!IsOpen) return;
            IsOpen = false;
            closing();
            a9();
            a(cku.b);
            z();
        }

        /// Reads the open tab again; the others follow when they are opened.
        public void Refresh()
        {
            shown = tabs.m() as cvh;
            if (shown != null && rows.TryGetValue(shown, out var list)) foreach (Action r in list) r();
        }

        // An exception in the mod's code is the window's to handle, otherwise it switches the mod off.
        private void Run(Delegate owner, Action call) => Guard.Run(owner, () =>
        {
            try { call(); }
            catch (Exception e) when (handled(e)) { }
        });

        // For mod code that also runs while the window draws, where nothing in the game catches an exception. After its
        // first error the fallback stands in, or it would fail again every frame.
        private Func<A, T> Safe<A, T>(Delegate owner, Func<A, T> call, T fallback)
        {
            bool failed = false;
            return arg =>
            {
                T result = fallback;
                if (failed) return result;
                failed = true;
                Run(owner, () => { result = call(arg); failed = false; });
                return result;
            };
        }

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
            if (tabs.m() != shown) Refresh();
            ShowCounts();
            LayoutTabs();
            ds6.a();
            tooltip.a(A_0);
            drawing = true;
            try { base.iv(A_0, A_1); }
            finally { drawing = false; }
            GameCalls.DrawTips(A_1, A_0);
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
            if (text == null && tips.TryGetValue(hovered, out Func<string> tip)) Run(tip, () => text = tip());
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
            WideLabels(0);
            page = new cvh { Text = text };
            titles[page] = text;
            sections[page] = new List<string>();
            rows[page] = new List<Action>();
            tabs.n().Add(page);
        }

        /// Moves the line between labels and controls to the right for the rest of the tab.
        public void WideLabels(int pixels)
        {
            labelWidth = normalLabelWidth + pixels;
            controlWidth = normalControlWidth - pixels;
        }

        public void NextColumn()
        {
            if (column == 0) { y = top; floor = 0; column++; return; }
            string first = title;
            int number = tabs.n().OfType<cvh>().Count(p => p.Text == first || p.Text.StartsWith(first + " (")) + 1;
            int wider = labelWidth - normalLabelWidth;
            Tab(first + " (" + number + ")");
            WideLabels(wider);
            title = first;
        }

        // Starts a new column when a row of this height doesn't fit any more.
        private void Room(int height)
        {
            if (page == null) Tab("General");
            if (y + height > pageHeight && y > top) NextColumn();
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
            if (text.Trim().Length > 0) sections[page].Add(text);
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
            Room(Math.Min(lines.Count * (labelHeight + lineOffset), pageHeight - top));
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
            void Show() => Run(value, () => label.Text = Fit(font, value() ?? "", R.W(label.Size) - 1));
            refreshers.Add(Show);
            label.Location = new Point(10, lineOffset);
            Row(text, label, null, false);
            Tip(value);
        }

        /// A line read again after each click. It ends at the column's right edge and grows into the label column.
        public void Text(Func<string> text)
        {
            Room(labelHeight);
            avo label = Label(labelWidth + controlWidth);
            label.a(cab.a);
            int x = left + column * columnWidth, at = y + lineOffset;
            void Show() => Run(text, () =>
            {
                string full = text() ?? "";
                int indent = Math.Max(0, Math.Min(labelWidth, labelWidth + controlWidth - 1 - TextWidth(font, full)));
                label.Location = new Point(x + indent, at);
                label.Size = new esj(labelWidth + controlWidth - indent, labelHeight);
                label.Text = Fit(font, full, R.W(label.Size) - 1);
            });
            refreshers.Add(Show);
            page.aox(label);
            lastRow.Clear();
            lastRow.Add(label);
            Tip(text);
            floor = at + labelHeight + 1;
            y = at + labelHeight + spacing;
        }

        public void Toggle(string text, Func<bool> get, Action<bool> set, Func<string> state = null, bool highlight = false)
        {
            cao box = CheckBox();
            avo beside = null;
            bool updating = false;
            void Show() { updating = true; Run(get, () => box.Checked = get()); updating = false; }
            box.c((EventHandler<c1>)((s, e) => { if (updating) return; Run(set, () => set(box.Checked)); if (IsOpen) Refresh(); }));
            refreshers.Add(Show);
            if (state != null)
            {
                beside = Label(controlWidth - R.W(box.Size) - 10);
                beside.a(cab.a);
                beside.Color = highlight ? adi.c : adi.a;
                beside.Location = new Point(10, lineOffset);
                refreshers.Add(() => Run(state, () => beside.Text = Fit(font, state() ?? "", R.W(beside.Size) - 1)));
            }
            Row(text, box, beside, beside == null);
            if (beside != null) { lastRow.Add(beside); lastRow.Remove(box); } // a tooltip on the box would cover the text beside it
        }

        public void Button(string text, string caption, Action click)
        {
            dak button = MakeButton(caption, click, () => click());
            int width = classic ? Math.Max(120, controlWidth * 55 / 100) : R.W(button.Size);
            button.Size = new esj(Math.Min(controlWidth, Math.Max(width, NeededWidth(button))), R.H(button.Size));
            Row(text, button, null, true);
        }

        /// Buttons side by side (at most three look good); the label is read again after each click.
        public void Buttons(Func<string> text, IList<KeyValuePair<string, Action>> buttons)
        {
            if (buttons.Count == 0) throw new ArgumentException("a button row needs at least one button");
            euz holder = new ec9();
            int height = RowHeight(), free = controlWidth - (buttons.Count - 1) * 4;
            List<dak> row = buttons.Select(b => MakeButton(b.Key, b.Value, b.Value)).ToList();
            int[] need = row.Select(NeededWidth).ToArray();
            int[] widths = row.Select(_ => free / buttons.Count).ToArray();
            // A caption wider than its share: every button gets what its caption needs and an equal part of the rest.
            if (buttons.Count == 1) widths[0] = Math.Min(free, Math.Max(need[0], classic ? Math.Max(120, controlWidth * 55 / 100) : R.W(skin.f3)));
            else if (need.Where((n, i) => n > widths[i]).Any() && need.Sum() <= free) widths = need.Select(n => n + (free - need.Sum()) / buttons.Count).ToArray();
            int x = buttons.Count == 1 ? (controlWidth - widths[0]) / 2 : 0;
            for (int i = 0; i < row.Count; i++)
            {
                row[i].Size = new esj(widths[i], height);
                row[i].Location = new Point(x, 0);
                x += widths[i] + 4;
                holder.aox(row[i]);
            }
            holder.Size = new esj(controlWidth, height);
            avo label = Row(" ", holder, null, false);
            lastRow.AddRange(row);
            refreshers.Add(() => Run(text, () => label.Text = Fit(font, text() ?? "", R.W(label.Size) - 1)));
        }

        // Rows of buttons and text boxes: as high as the skin's own button and at least two corner slices.
        private int RowHeight() => Math.Max(classic ? 30 : Math.Max(controlHeight + 6, R.H(skin.f3)), 2 * R.H(FrameSlice()) + 2);

        public const int PageSize = 14; // the game's drop-down can't scroll

        /// A list of any length: a drop-down with one page of it, then the page arrows and the buttons that act on the picked entry.
        /// Read again after each click; the picked entry stays picked as long as it is in the list.
        public void List(string text, Func<List<object>> items, Func<object, string> label, Action<object> picked, IList<KeyValuePair<string, Action<object>>> actions,
            Dictionary<string, int> pages, Delegate owner)
        {
            label = Safe(owner, label, "?");
            var all = new List<object>();
            object selected = null;
            pages.TryGetValue(text, out int at);
            aw9 combo = null;
            bool updating = false;
            int Pages() => Math.Max(1, (all.Count + PageSize - 1) / PageSize);
            void Fill()
            {
                pages[text] = at = Math.Min(at, Pages() - 1);
                List<object> shown = all.Skip(at * PageSize).Take(PageSize).ToList();
                object now = shown.FirstOrDefault(o => Equals(o, selected)) ?? shown.FirstOrDefault();
                updating = true;
                combo.a(shown);
                if (now != null) combo.b(now);
                updating = false;
                Pick(now);
            }
            void Pick(object o) { selected = o; Run(owner, () => picked(o)); }
            void Read() { Run(items, () => all = items() ?? new List<object>()); }
            void Step(int by) { at = (at + by + Pages()) % Pages(); selected = null; Fill(); }
            Room(controlHeight + spacing + RowHeight()); // the drop-down and its first buttons stay together
            combo = Combo(new List<object>(), label);
            combo.a((EventHandler<c1>)((s, e) => { if (updating) return; Pick(combo.l()); Refresh(); }));
            avo caption = Row(text + "  10 / 10", combo, null, false);
            var rows = new List<euz>(lastRow);
            var buttons = new List<KeyValuePair<string, Action>> { new KeyValuePair<string, Action>("<", () => Step(-1)), new KeyValuePair<string, Action>(">", () => Step(1)) };
            buttons.AddRange(actions.Select(a => new KeyValuePair<string, Action>(a.Key, () => { if (selected != null) Run(owner, () => a.Value(selected)); })));
            var arrows = new List<dak>();
            while (buttons.Count > 0)
            {
                // At most four in a row, fewer if their captions need more room.
                int n = Math.Min(4, buttons.Count);
                int Needed(string button) { var probe = new dak { Text = button }; StyleButton(probe); return NeededWidth(probe); }
                while (n > 1 && buttons.Take(n).Sum(b => Needed(b.Key) + 4) > controlWidth + 4) n--;
                Buttons(() => " ", buttons.Take(n).ToList());
                arrows.AddRange(lastRow.OfType<dak>().Where(b => b.Text == "<" || b.Text == ">"));
                rows.AddRange(lastRow);
                buttons.RemoveRange(0, n);
            }
            lastRow.Clear();
            lastRow.AddRange(rows);
            void Show()
            {
                Fill();
                caption.Text = Fit(font, text + (all.Count == 0 ? ": none" : Pages() > 1 ? "  " + (at + 1) + " / " + Pages() : ""), R.W(caption.Size) - 1);
                foreach (dak a in arrows) a.Enabled = Pages() > 1;
            }
            // Before the rows above it: their labels show what this one reads.
            refreshers.Insert(0, () => { Read(); Show(); });
        }

        private dak MakeButton(string caption, Delegate owner, Action click)
        {
            dak button = new dak { Text = caption };
            StyleButton(button);
            button.c((EventHandler<b25>)((s, e) => { Run(owner, click); if (IsOpen) Refresh(); }));
            e4z.j(button);
            return button;
        }

        public void Slider(string text, int min, int max, int step, Func<int> get, Action<int> set, Func<int, string> format)
        {
            format = Safe(format, format, "?");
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
            void Show() { updating = true; Run(get, () => slider.e(get())); value.Text = format(slider.l()); updating = false; }
            slider.f((EventHandler<c1>)((s, e) =>
            {
                value.Text = format(slider.l());
                if (updating) return;
                Run(set, () => set(slider.l()));
                if (IsOpen) Refresh();
            }));
            refreshers.Add(Show);
            Row(text, slider, value, false);
        }

        public void Dropdown(string text, List<object> options, Func<object, string> label, Func<object> get, Action<object> set, Delegate owner)
        {
            aw9 combo = Combo(options, Safe(owner, label, "?"));
            bool updating = false;
            void Show()
            {
                updating = true;
                Run(owner, () => { object now = get(); if (now != null && !Equals(combo.l(), now) && options.Contains(now)) combo.b(options[options.IndexOf(now)]); });
                updating = false;
            }
            combo.a((EventHandler<c1>)((s, e) => { if (updating) return; Run(owner, () => set(combo.l())); if (IsOpen) Refresh(); }));
            refreshers.Add(Show);
            Row(text, combo, null, false);
        }

        private aw9 Combo(List<object> options, Func<object, string> label)
        {
            aw9 combo = null;
            // Entries and the shown selection share this text: cut long ones to the closed box, which is the narrower one.
            combo = new aw9(options, o => o == null ? "" : combo == null ? label(o) : Fit(combo.f(), label(o), ComboTextRoom(combo)));
            fullLabels[combo] = label;
            combo.Size = new esj(controlWidth, controlHeight);
            combo.a(font);
            combo.Gravity = axy.c;
            return combo;
        }

        public void TextInput(string text, int maxLength, Func<string> get, string caption, Action<string> set)
        {
            euz holder = new ec9();
            int height = RowHeight();
            c68 box = null;
            string displayed = null;
            dak button = MakeButton(caption, set, () =>
            {
                set(box.Text ?? "");
                displayed = null; // Read back the accepted value, including any normalization.
            });
            int buttonWidth = Math.Max(controlWidth / 3, NeededWidth(button));
            button.Size = new esj(buttonWidth, height);
            button.Location = new Point(controlWidth - buttonWidth, 0);
            box = TextBox(holder, 0, controlWidth - buttonWidth - 6, height);
            box.b(maxLength);
            refreshers.Add(() => Run(get, () =>
            {
                string value = get() ?? "";
                // Keep unsubmitted edits while another control changes.
                if (displayed != null && box.Text != displayed) return;
                if (box.Text != value) box.Text = value;
                displayed = box.Text;
            }));
            holder.aox(button);
            holder.Size = new esj(controlWidth, height);
            Row(text, holder, null, false);
            lastRow.Add(box);
            lastRow.Add(button);
        }

        /// Boxes for whole numbers from 0 to 9999, each with a unit behind it, and a button that hands them over (empty = 0).
        public void Numbers(string text, int[] start, string[] units, string caption, Action<int[]> set)
        {
            if (start.Length == 0 || start.Length != units.Length) throw new ArgumentException("number row \"" + text + "\": needs one unit (\"\" for none) for each number");
            euz holder = new ec9();
            int height = RowHeight();
            var boxes = new List<c68>();
            dak button = MakeButton(caption, set, () => set(boxes.Select(b => int.TryParse(b.Text, out int n) ? n : 0).ToArray()));
            int buttonWidth = Math.Min(controlWidth, Math.Max(controlWidth / 3, NeededWidth(button)));
            int boxWidth = Math.Max(Math.Max(50, height * 3 / 2), 2 * R.W(FrameSlice()) + 2);
            int[] unitWidths = units.Select(u => TextWidth(font, u) + 8).ToArray();
            int inputs = start.Length * boxWidth + unitWidths.Sum();
            // Too narrow for everything: the button gets a row of its own.
            bool below = inputs + buttonWidth > controlWidth;
            int x = 0;
            for (int i = 0; i < start.Length; i++)
            {
                c68 box = TextBox(holder, x, boxWidth, height);
                box.a(new Vector2('0', '9'));
                box.b(4);
                box.Text = start[i].ToString();
                boxes.Add(box);
                int room = unitWidths[i] + (below ? 0 : (controlWidth - buttonWidth - inputs) / start.Length);
                avo unit = Label(room - 4);
                unit.Text = units[i];
                unit.Location = new Point(x + boxWidth + 4, (height - labelHeight) / 2 + lineOffset);
                holder.aox(unit);
                x += boxWidth + room;
            }
            button.Size = new esj(buttonWidth, height);
            if (!below) { button.Location = new Point(controlWidth - buttonWidth, 0); holder.aox(button); }
            holder.Size = new esj(controlWidth, height);
            Row(text, holder, null, false);
            List<euz> rows = lastRow.Concat(boxes).ToList();
            if (below) { Row(" ", button, null, true); rows.AddRange(lastRow); } else rows.Add(button);
            lastRow.Clear();
            lastRow.AddRange(rows);
        }

        private c68 TextBox(euz holder, int x, int width, int height)
        {
            var box = new c68();
            // The game's text box draws its frame only while hovered: an empty button behind it shows where to type.
            // The box's black fill would cover the frame's left border, so it is inset.
            dak frame = new dak { Text = "" };
            StyleButton(frame);
            frame.Size = new esj(width, height);
            frame.Location = new Point(x, 0);
            int inset = Math.Max(3, height / 8);
            box.Location = new Point(x + inset, 0);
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
            holder.aox(frame);
            holder.aox(box);
            return box;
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

        private avo Row(string text, euz control, euz extra, bool center)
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
            if (extra == null) return label;
            extra.Location = new Point(extra.Location.X + control.Location.X + R.W(control.Size),
                extra.Location.Y + control.Location.Y + (classic ? 0 : (R.H(control.Size) - R.H(extra.Size)) / 2));
            page.aox(extra);
            return label;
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

        private static int NeededWidth(dak button) => TextWidth(button.Font, button.Text) + 12;

        // The game draws a frame narrower than two corner pieces without its left edge. In this SDK's windows such a
        // frame is made of the left half of the left pieces and the right half of the right ones.
        private static bool drawing;
        internal static bool BeforeFrame(cp9 __0, Texture2D __1, esj __2, Point __3, Rectangle __4, Color __5, Point? __7)
        {
            int w = R.W(__2), h = R.H(__2);
            if (!drawing || __4.Width >= 2 * w || __4.Width < 2 || __4.Height < 2 * h) return true;
            int x = __3.X * w * 3 + (__7?.X ?? 0), y = __3.Y * h * 3 + (__7?.Y ?? 0), half = __4.Width / 2, rest = __4.Width - half;
            void Strip(int fromY, int toY, int height)
            {
                GameCalls.DrawSlice(__0, __1, new Rectangle(__4.X, toY, half, height), new Rectangle(x, fromY, half, height), __5);
                GameCalls.DrawSlice(__0, __1, new Rectangle(__4.X + half, toY, rest, height), new Rectangle(x + 3 * w - rest, fromY, rest, height), __5);
            }
            Strip(y, __4.Y, h);
            for (int done = h; done < __4.Height - h; done += h) Strip(y + h, __4.Y + done, Math.Min(h, __4.Height - h - done));
            Strip(y + 2 * h, __4.Bottom - h, h);
            return false;
        }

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
