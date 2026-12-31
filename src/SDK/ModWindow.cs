using System;
using System.Collections.Generic;
using System.Linq;

namespace RailLoader.SDK
{
    /// <summary>A window in the look of the game's Options screen, with tabs of two columns. Override <see cref="Build"/>
    /// and add rows from top to bottom; a full column continues in the next one, a full tab in a second one.
    /// Changes refresh the open tab. Text boxes keep unsubmitted edits until submitted or rebuilt.</summary>
    public abstract class ModWindow
    {
        private WindowCore core;

        protected ModWindow(string title) { Title = title; }

        /// <summary>Shown in the bottom left corner.</summary>
        public string Title { get; protected set; }
        public bool IsOpen => core != null && core.IsOpen;

        private static readonly HashSet<ModWindow> opened = new HashSet<ModWindow>();
        /// <summary>Whether any mod's window is open, e.g. to leave hotkeys and map clicks alone meanwhile.</summary>
        public static bool AnyOpen => opened.Count > 0;

        /// <summary>Rows of tab headers. With more than about seven tabs, two rows keep their names readable.</summary>
        protected virtual int TabRows => 1;

        /// <summary>The tab to open with, as passed to <see cref="Tab"/>. Follows what the player opened last.</summary>
        public string LastTab { get; set; }

        /// <summary>Adds the window's content; called each time it opens.</summary>
        protected abstract void Build();

        /// <summary>The window was closed, by whatever way.</summary>
        protected virtual void OnClosed() { }

        /// <summary>A button, value or list of this window threw. Return true if that is dealt with, e.g. logged;
        /// otherwise the mod is switched off for the session.</summary>
        protected virtual bool OnError(Exception e) => false;

        /// Set after a game update whose windows work differently.
        internal static bool Unavailable;

        /// <summary>Opens the window on top of the current screen. False if the game shows no screen yet,
        /// <see cref="Build"/> threw, or windows don't work in a game version newer than this RailLoader.</summary>
        public bool Open(string tab = null)
        {
            if (IsOpen) return true;
            if (Unavailable) return false;
            euz screen = bpo.GetService<bcm>()?.aau();
            if (screen == null) return false;
            core = new WindowCore(Title, TabRows, OnError, () => { opened.Remove(this); LastTab = core.OpenTab; Guard.Run((Action)OnClosed, OnClosed); });
            // Guarded here too: the Mods window can be the one that opens it.
            bool built = false;
            Guard.Run((Action)Build, () => { Build(); built = true; });
            if (!built) return false;
            core.Show(screen, tab ?? LastTab);
            opened.Add(this);
            return true;
        }

        private readonly Dictionary<string, int> listPages = new Dictionary<string, int>();

        public void Close()
        {
            if (IsOpen) core.Close();
        }

        public void Toggle() { if (IsOpen) Close(); else Open(); }

        /// <summary>Builds the content again, for windows whose rows change.</summary>
        public void Rebuild() { if (!IsOpen) return; Close(); Open(); }

        /// <summary>Rereads the open tab, preserving unsubmitted text edits.</summary>
        public void Refresh() { if (IsOpen) core.Refresh(); }

        protected void Tab(string title) => core.Tab(title);
        protected void NextColumn() => core.NextColumn();
        /// <summary>Gives the labels of this tab more room and its controls less, in pixels.</summary>
        protected void WideLabels(int pixels) => core.WideLabels(pixels);
        protected void Header(string text) => core.Header(text);
        /// <summary>A line of explanation.</summary>
        protected void Note(string text) => core.Note(text);
        /// <summary>Text over as many lines as it needs.</summary>
        protected void Paragraph(string text) => core.Paragraph(text);
        protected void Separator() => core.Separator();
        protected void Toggle(string label, Func<bool> get, Action<bool> set) => core.Toggle(label, get, set);
        /// With a text beside the checkbox.
        internal void Toggle(string label, Func<bool> get, Action<bool> set, Func<string> state, bool highlight) => core.Toggle(label, get, set, state, highlight);
        protected void Button(string label, string caption, Action click) => core.Button(label, caption, click);
        /// <summary>Up to three buttons beside each other, e.g. ("-1", ...), ("+1", ...).</summary>
        protected void Buttons(string label, params (string Caption, Action Click)[] buttons) => Buttons(() => label, buttons);
        /// <summary>The same with a label that shows a value, e.g. () => "Strength: 7".</summary>
        protected void Buttons(Func<string> label, params (string Caption, Action Click)[] buttons) =>
            core.Buttons(label, buttons.Select(b => new KeyValuePair<string, Action>(b.Caption, b.Click)).ToList());
        /// <summary>A button in the window's bottom row, beside Close.</summary>
        protected void FooterButton(string caption, Action click, string tip = null) => core.FooterButton(caption, click, tip);
        /// <summary>A setting with the control, label and tip that fit it. With <paramref name="count"/>, the tab's name
        /// and the bottom row count it while it differs from its default.</summary>
        protected void Show(Setting setting, bool count = false)
        {
            if (setting is Setting<bool> b) Toggle(b.Label, () => b.Value, v => b.Value = v);
            else if (setting is Setting<int> i) Slider(i.Label, i.Min, i.Max, i.Step, () => i.Value, v => i.Value = v, i.Format);
            else if (setting is Setting<string> c && c.Options != null) Dropdown(c.Label, c.Options, o => o, () => c.Value, v => c.Value = v);
            else if (setting is Setting<string> t) TextInput(t.Label, 200, () => t.Value, "Set", v => t.Value = v);
            if (!string.IsNullOrEmpty(setting.Tip)) Tip(setting.Tip);
            if (count) core.Count(() => !setting.IsDefault, nonDefault: true);
        }
        protected void Slider(string label, int min, int max, int step, Func<int> get, Action<int> set, Func<int, string> format = null) =>
            core.Slider(label, min, max, step, get, set, format ?? (v => v.ToString()));
        protected void Dropdown<T>(string label, IEnumerable<T> options, Func<T, string> text, Func<T> get, Action<T> set) =>
            core.Dropdown(label, options.Cast<object>().ToList(), o => text((T)o), () => get(), o => set((T)o), set);
        /// <summary>A text field and a button that hands over the typed text.</summary>
        protected void TextInput(string label, int maxLength, Func<string> get, string caption, Action<string> set) => core.TextInput(label, maxLength, get, caption, set);
        /// <summary>Boxes for whole numbers (0 to 9999), each with a unit behind it, and a button that hands them over.</summary>
        protected void Numbers(string label, int[] start, string[] units, string caption, Action<int[]> set) => core.Numbers(label, start, units, caption, set);
        /// <summary>A list of any length to pick from, shown in pages, with buttons that act on the picked entry. It is
        /// read again after each click, so keep long lists that never change in a field.</summary>
        protected ListRow<T> List<T>(string label, Func<IEnumerable<T>> items, Func<T, string> text, params (string Caption, Action<T> Click)[] actions)
        {
            var row = new ListRow<T>();
            core.List(label, () => items()?.Cast<object>().ToList(), o => text((T)o), o => { row.HasSelection = o != null; row.Selected = o == null ? default(T) : (T)o; },
                actions.Select(a => new KeyValuePair<string, Action<object>>(a.Caption, o => a.Click((T)o))).ToList(), listPages, text);
            return row;
        }
        /// <summary>Counts in the tab's name and the bottom row while <paramref name="on"/> is true, as for a setting shown with "count".</summary>
        protected void Count(Func<bool> on) => core.Count(on);
        /// <summary>A line of text without a label, read again after each click.</summary>
        protected void Text(Func<string> text) => core.Text(text);
        /// <summary>A label with a value beside it.</summary>
        protected void Value(string label, Func<string> value, bool highlight = false) => core.Value(label, value, highlight);
        /// <summary>Hover text for the row just added.</summary>
        protected void Tip(string text) => core.Tip(() => text);
        protected void Tip(Func<string> text) => core.Tip(text);
    }

    /// <summary>What is picked in a <see cref="ModWindow.List{T}"/>.</summary>
    public sealed class ListRow<T>
    {
        internal ListRow() { }
        /// <summary>False while the list is empty.</summary>
        public bool HasSelection { get; internal set; }
        public T Selected { get; internal set; }
    }
}
