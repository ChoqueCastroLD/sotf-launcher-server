using RedLoader;
using RedLoader.Utils;
using SonsSdk;
using SonsSdk.Attributes;

namespace LauncherServer;

public class LauncherServerMod : SonsMod
{
    public LauncherServerMod() => HarmonyPatchAll = false;

    protected override void OnInitializeMod() => Listing.Init();

    // A dedicated server never calls OnSdkInitialized: everything starts from OnGameStart there.
    protected override void OnSdkInitialized() => Listing.Setup();

    protected override void OnGameStart()
    {
        Listing.Setup();
        Listing.Started();
    }

    protected override void OnApplicationQuit() => Listing.Stop(true);

    [DebugCommand("listing_status")]
    static void StatusCmd(string a) => Listing.LogStatus();

    [DebugCommand("listing_now")]
    static void NowCmd(string a) => Listing.SendSoon();

    [DebugCommand("listing_stop")]
    static void StopCmd(string a) => Listing.Pause();
}
