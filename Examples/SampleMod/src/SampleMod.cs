using RailLoader.SDK;

namespace SampleMod
{
    public class SampleMod : RailMod
    {
        private Setting<bool> steadyAim;
        private Setting<int> bonus;

        public override void Load()
        {
            // Settings: saved in this mod's config.json and shown in the Mods window (F7).
            steadyAim = Config.Toggle("steadyAim", "Steady aim", true, "Raises the player's hit chance.");
            bonus = Config.Slider("bonus", "Hit chance bonus", 10, 0, 50, 5, "Added to the chance the game worked out.", v => "+" + v + " %");

            // A hook through an event: runs whenever the game works out a hit chance.
            GameEvents.OnHitCalculation += hit =>
            {
                if (steadyAim.Value && hit.Attacker.IsPlayer) hit.Chance += bonus.Value / 100.0;
            };

            GameEvents.OnSaveLoaded += save => Log.Info("Playing " + Player.Current.Name + ", level " + Player.Current.Level);
            // patches\items.json changes two items without any code.
        }
    }
}
