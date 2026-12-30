using System;
using System.Reflection;

namespace RailLoader.SDK
{
    // Runs mod code so that an exception never reaches the game: it is reported to the loader, which disables the mod.
    internal static class Guard
    {
        /// Set by the loader: assembly of the code that threw, what it was doing, the exception.
        public static Action<Assembly, string, Exception> Fault = (a, where, e) => LogFile.Error(where + ": " + e);

        public static void Run(Delegate owner, Action call)
        {
            try { call(); }
            catch (Exception e) { Fault(owner.Method.Module.Assembly, owner.Method.DeclaringType?.Name + "." + owner.Method.Name, e); }
        }
    }
}
