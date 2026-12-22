using HotKeyViewer.Services;
using Xunit;

namespace HotKeyViewer.Tests;

public sealed class DesktopEntryTests : IDisposable
{
    private readonly DirectoryInfo _home = Directory.CreateTempSubdirectory("hkv-desktop-");

    public void Dispose() => _home.Delete(recursive: true);

    [Theory]
    [InlineData("install-desktop", true)]
    [InlineData("UNINSTALL-DESKTOP", true)]
    [InlineData("--version", false)]
    public void Only_its_own_commands_are_taken(string arg, bool expected) =>
        Assert.Equal(expected, DesktopEntry.IsCommand([arg]));

    [Fact]
    public void Data_home_follows_xdg_and_falls_back_to_local_share()
    {
        Assert.Equal("/data", DesktopEntry.DataHome("/data", "/home/u"));
        Assert.Equal(Path.Combine("/home/u", ".local", "share"), DesktopEntry.DataHome(null, "/home/u"));

        // The spec says a relative XDG_DATA_HOME is invalid and must be ignored.
        Assert.Equal(Path.Combine("/home/u", ".local", "share"), DesktopEntry.DataHome("relative", "/home/u"));
    }

    [Fact]
    public void Exec_quotes_what_the_spec_says_to()
    {
        Assert.Equal("\"/opt/Hot Keys/app\"", DesktopEntry.Quote("/opt/Hot Keys/app"));
        Assert.Equal("\"/opt/100%%/app\"", DesktopEntry.Quote("/opt/100%/app"));
        Assert.Equal("\"/opt/\\\\$x/app\"", DesktopEntry.Quote("/opt/$x/app"));
    }

    [Fact]
    public void Install_writes_the_entry_and_icon_and_uninstall_takes_them_away()
    {
        var home = _home.FullName;
        var written = DesktopEntry.Install(home, "/opt/hkv/hotkeyviewer", [0x89, 0x50, 0x4E, 0x47]);

        Assert.Equal([DesktopEntry.EntryPath(home), DesktopEntry.IconPath(home)], written);

        var text = File.ReadAllText(written[0]);
        Assert.Contains("Exec=\"/opt/hkv/hotkeyviewer\"\n", text);
        Assert.Contains($"Icon={DesktopEntry.IconPath(home)}\n", text);
        // The class the window has under X11: the assembly name.
        Assert.Contains("StartupWMClass=hotkeyviewer\n", text);
        Assert.Contains("Name=Hyprland Hotkeys\n", text);
        Assert.DoesNotContain("\r", text);
        Assert.Equal(4, File.ReadAllBytes(written[1]).Length);

        Assert.Equal(written, DesktopEntry.Uninstall(home));
        Assert.Empty(DesktopEntry.Uninstall(home));
    }

    [Fact]
    public void The_icon_is_packed_into_the_program()
    {
        using var png = typeof(DesktopEntry).Assembly.GetManifestResourceStream("AppIcon.png");
        Assert.NotNull(png);
        Assert.True(png.Length > 1000);
    }
}
