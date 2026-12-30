using System;
using System.Collections.Generic;
using System.Linq;

namespace RailLoader.SDK
{
    /// <summary>A window in the look of the game's Options screen, with tabs of two columns. Override <see cref="Build"/>
    /// and add rows from top to bottom; a full column continues in the next one, a full tab in a second one.
    /// Every "get" is read again after each click, so the window always shows the real state.</summary>
    public abstract class ModWindow
    {
        private WindowCore core;

        protected ModWindow(string title) { Title = title; }

        /// <summary>Shown in the bottom left corner.</summary>
        public string Title { get; protected set; }
        public bool IsOpen => core != null && core.IsOpen;

        /// <summary>Adds the window's content; called each time it opens.</summary>
        protected abstract void Build();

        /// <summary>Opens the window on top of the current screen. False if the game shows no screen yet.</summary>
        public bool Open(string tab = null)
        {
            if (IsOpen) return true;
            euz screen = bpo.GetService<bcm>()?.aau();
            if (screen == null) return false;
            core = new WindowCore(Title);
            Build();
            core.Show(screen, tab ?? lastTab);
            return true;
        }

        private string lastTab;

        public void Close()
        {
            if (!IsOpen) return;
            lastTab = core.OpenTab;
            core.Close();
        }

        public void Toggle() { if (IsOpen) Close(); else Open(); }

        /// <summary>Builds the content again, for windows whose rows change.</summary>
        public void Rebuild() { if (!IsOpen) return; Close(); Open(); }

        /// <summary>Reads all values again.</summary>
        public void Refresh() { if (IsOpen) core.Refresh(); }

        protected void Tab(string title) => core.Tab(title);
        protected void NextColumn() => core.NextColumn();
        protected void Header(string text) => core.Header(text);
        /// <summary>A dimmer line of explanation.</summary>
        protected void Note(string text) => core.Note(text);
        /// <summary>Text over as many lines as it needs.</summary>
        protected void Paragraph(string text) => core.Paragraph(text);
        protected void Separator() => core.Separator();
        protected void Toggle(string label, Func<bool> get, Action<bool> set) => core.Toggle(label, get, set);
        protected void Button(string label, string caption, Action click) => core.Button(label, caption, click);
        protected void Slider(string label, int min, int max, int step, Func<int> get, Action<int> set, Func<int, string> format = null) =>
            core.Slider(label, min, max, step, get, set, format ?? (v => v.ToString()));
        protected void Dropdown<T>(string label, IEnumerable<T> options, Func<T, string> text, Func<T> get, Action<T> set) =>
            core.Dropdown(label, options.Cast<object>().ToList(), o => text((T)o), () => get(), o => set((T)o), set);
        /// <summary>A text field and a button that hands over the typed text.</summary>
        protected void TextInput(string label, int maxLength, Func<string> get, string caption, Action<string> set) => core.TextInput(label, maxLength, get, caption, set);
        /// <summary>A label with a value beside it.</summary>
        protected void Value(string label, Func<string> value, bool highlight = false) => core.Value(label, value, highlight);
        /// <summary>Hover text for the row just added.</summary>
        protected void Tip(string text) => core.Tip(() => text);
        protected void Tip(Func<string> text) => core.Tip(text);
    }
}
