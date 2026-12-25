using RedLoader;
using RedLoader.Utils;
using SonsSdk;
using SonsSdk.Attributes;

namespace LauncherServer;

public class LauncherServerMod : SonsMod
{
    // Only on the official RedLoader (OfficialLoader.cs): on Modstoke the mod is not registered at all.
    protected override void OnPreSupportModule() => OfficialLoader.Check("SotF Mods Launcher Server");

    public LauncherServerMod() => HarmonyPatchAll = false;

    protected override void OnInitializeMod()
    {
        if (OfficialLoader.Missing) return;
        Listing.Init();
    }

    // A dedicated server never calls OnSdkInitialized: everything starts from OnGameStart there.
    protected override void OnSdkInitialized()
    {
        if (OfficialLoader.Missing) return;
        Listing.Setup();
    }

    protected override void OnGameStart()
    {
        if (OfficialLoader.Missing) return;
        Listing.Setup();
        Listing.Started();
    }

    protected override void OnApplicationQuit()
    {
        if (OfficialLoader.Missing) return;
        Listing.Stop(true);
    }

    [DebugCommand("listing_status")]
    static void StatusCmd(string a) => Listing.LogStatus();

    [DebugCommand("listing_now")]
    static void NowCmd(string a) => Listing.SendSoon();

    [DebugCommand("listing_stop")]
    static void StopCmd(string a) => Listing.Pause();
}
