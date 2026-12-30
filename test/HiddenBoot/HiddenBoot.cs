using System;
using System.IO;
using System.Runtime.InteropServices;

// Only for self-tests on a hidden desktop, where Direct3D 9 needs DXVK's d3d9.dll from the game folder. XNA takes the one
// from Windows unless another is loaded first, so this runs before RailLoader. tools\selftest.ps1 names it in the config.
public sealed class HiddenBoot : RailLoader.Boot
{
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] private static extern IntPtr LoadLibrary(string path);

    public override void InitializeNewDomain(AppDomainSetup info)
    {
        LoadLibrary(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "d3d9.dll"));
        base.InitializeNewDomain(info);
    }
}
