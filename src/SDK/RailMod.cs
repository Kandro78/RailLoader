using System.Collections.Generic;

namespace RailLoader.SDK
{
    /// <summary>Base class of a RailLoader mod. The loader creates one instance per mod and calls <see cref="Load"/>
    /// before the game's own start-up code runs. Anything that throws disables the mod for this session and shows
    /// up in the Mods window and in RailLoader\RailLoader.log.</summary>
    public abstract class RailMod
    {
        /// <summary>The mod's entry from mod.json.</summary>
        public ModInfo Info { get; internal set; }
        /// <summary>Writes to RailLoader\RailLoader.log, marked with the mod's id.</summary>
        public ModLog Log { get; internal set; }
        /// <summary>Settings stored in the mod's config.json and shown in the Mods window.</summary>
        public ModConfig Config { get; internal set; }
        /// <summary>The mod's own window, if it has one: the Mods window then shows a button for it in place of the settings.</summary>
        public ModWindow Window { get; protected set; }
        /// <summary>Hooks into game code, removed again if the mod is disabled.</summary>
        public Hooks Hooks { get; internal set; }

        /// <summary>Called once. No save is loaded and no game service exists yet: register settings, events and hooks here.</summary>
        public abstract void Load();
    }

    /// <summary>What mod.json says about a mod.</summary>
    public sealed class ModInfo
    {
        public string Id { get; internal set; }
        public string Name { get; internal set; }
        public string Version { get; internal set; }
        public string Author { get; internal set; }
        public string Description { get; internal set; }
        /// <summary>The mod's folder.</summary>
        public string Folder { get; internal set; }
        /// <summary>Ids of mods that must load first, with the lowest accepted version ("" = any).</summary>
        public IDictionary<string, string> Dependencies { get; internal set; }
    }

    /// <summary>A mod's log.</summary>
    public sealed class ModLog
    {
        private readonly string id;
        internal ModLog(string id) { this.id = id; }
        public void Info(string text) => LogFile.Write("INFO ", id, text);
        public void Warn(string text) => LogFile.Write("WARN ", id, text);
        public void Error(string text) => LogFile.Write("ERROR", id, text);
    }
}
