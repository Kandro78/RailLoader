using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace RailLoader.SDK
{
    // These calls changed signature or receiver between 1.2.0.20 and 1.3.1.2.
    internal static class GameCalls
    {
        internal static void Award(int amount) => awq.a(amount);
        internal static void DrawTips(cp9 context, e6d input) => ds6.a(context, input);
        internal static void DrawSlice(cp9 context, Texture2D texture, Rectangle destination, Rectangle source, Color color) =>
            (context.g ?? context.f).w6(texture, destination, source, color);
    }

    // Only selected by Repair for the exact Steam 1.2.0.20 module. The types get remapped as usual.
    internal static class GameCalls120
    {
        private static readonly Action<amc, int, string> award = (Action<amc, int, string>)typeof(amc)
            .GetMethod("a", new[] { typeof(int), typeof(string) }).CreateDelegate(typeof(Action<amc, int, string>));
        private static readonly Action<cp9> drawTips = (Action<cp9>)typeof(ds6)
            .GetMethod("a", new[] { typeof(cp9) }).CreateDelegate(typeof(Action<cp9>));

        internal static void Award(int amount)
        {
            amc actor = World.Game?.v()?.b()?.GetAspect<amc>();
            if (actor == null) throw new InvalidOperationException("The player is not on the map.");
            award(actor, amount, null);
        }

        internal static void DrawTips(cp9 context, e6d input) => drawTips(context);
        internal static void DrawSlice(cp9 context, Texture2D texture, Rectangle destination, Rectangle source, Color color) =>
            R.OfType<SpriteBatch>(typeof(cp9), context).Draw(texture, destination, source, color);
    }
}
