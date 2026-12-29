using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Microsoft.Win32;
using UniverseWidgets.Windows.Startup;

namespace UniverseWidgets.Uninstaller;

public static class UninstallerEngine
{
    private const string UninstallRegistryPath = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\CatsBlock.UniverseWidgets";

    public static (bool Success, string Message) Uninstall(string installDir, bool removeUserData, bool cleanRegistry = true, bool cleanShortcuts = true)
    {
        try
        {
            if (cleanRegistry)
            {
                new WindowsRegistryStartupService().SetEnabled(false);
                Registry.CurrentUser.DeleteSubKeyTree(UninstallRegistryPath, throwOnMissingSubKey: false);
            }

            if (cleanShortcuts)
            {
                string desktopLnk = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "Universe Widgets.lnk");
                string startLnk = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), "CatsBlock", "Universe Widgets.lnk");
                if (File.Exists(desktopLnk)) File.Delete(desktopLnk);
                if (File.Exists(startLnk)) File.Delete(startLnk);
            }

            if (removeUserData)
            {
                string appData = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "CatsBlock", "UniverseWidgets");
                if (Directory.Exists(appData)) Directory.Delete(appData, recursive: true);
            }

            if (!string.IsNullOrWhiteSpace(installDir) && Directory.Exists(installDir))
            {
                string currentExe = Environment.ProcessPath ?? string.Empty;
                foreach (var file in Directory.EnumerateFiles(installDir, "*", SearchOption.AllDirectories))
                {
                    if (!string.Equals(Path.GetFullPath(file), Path.GetFullPath(currentExe), StringComparison.OrdinalIgnoreCase))
                    {
                        try { File.Delete(file); } catch { }
                    }
                }
            }

            return (true, "Universe Widgets has been removed.");
        }
        catch (Exception ex)
        {
            return (false, $"Uninstall error: {ex.Message}");
        }
    }
}

public sealed class UninstallApplication : System.Windows.Application
{
    [STAThread]
    public static int Main(string[] args)
    {
        if (args.Any(a => a.Equals("--silent", StringComparison.OrdinalIgnoreCase)))
        {
            string dir = GetArg(args, "--dir") ?? AppContext.BaseDirectory;
            bool removeData = args.Any(a => a.Equals("--remove-data", StringComparison.OrdinalIgnoreCase));
            bool noReg = args.Any(a => a.Equals("--no-registry", StringComparison.OrdinalIgnoreCase));
            bool noShortcuts = args.Any(a => a.Equals("--no-shortcuts", StringComparison.OrdinalIgnoreCase));
            var res = UninstallerEngine.Uninstall(dir, removeData, !noReg, !noShortcuts);
            Console.WriteLine(res.Message);
            return res.Success ? 0 : 1;
        }

        var app = new UninstallApplication();
        return app.Run(new UninstallWindow());
    }

    private static string? GetArg(string[] args, string name)
    {
        for (int i = 0; i < args.Length - 1; i++)
        {
            if (args[i].Equals(name, StringComparison.OrdinalIgnoreCase)) return args[i + 1];
        }
        return null;
    }
}

public sealed class UninstallWindow : Window
{
    private readonly CheckBox _removeDataCheck;
    private readonly TextBlock _statusText;
    private readonly Button _uninstallBtn;

    public UninstallWindow()
    {
        Title = "Universe Widgets By CatsBlock Uninstall";
        Width = 480;
        Height = 250;
        ResizeMode = ResizeMode.NoResize;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        Background = new SolidColorBrush(Color.FromRgb(11, 12, 14));
        Foreground = new SolidColorBrush(Color.FromRgb(237, 239, 242));

        var stack = new StackPanel { Margin = new Thickness(24) };
        stack.Children.Add(new TextBlock { Text = "Universe Widgets By CatsBlock Uninstall", FontSize = 18, FontWeight = FontWeights.SemiBold, Foreground = Foreground });
        stack.Children.Add(new TextBlock
        {
            Text = "This removes installed application files, startup entry, and shortcuts.",
            FontSize = 13,
            Foreground = new SolidColorBrush(Color.FromRgb(164, 172, 184)),
            Margin = new Thickness(0, 6, 0, 14),
            TextWrapping = TextWrapping.Wrap
        });

        _removeDataCheck = new CheckBox
        {
            Content = "Also delete saved settings, layouts, and installed skins in AppData",
            IsChecked = false,
            Foreground = Foreground,
            Cursor = Cursors.Hand,
            Margin = new Thickness(0, 0, 0, 14)
        };
        stack.Children.Add(_removeDataCheck);

        _statusText = new TextBlock { Text = "", Foreground = new SolidColorBrush(Color.FromRgb(164, 172, 184)), Margin = new Thickness(0, 0, 0, 14) };
        stack.Children.Add(_statusText);

        _uninstallBtn = new Button
        {
            Content = "Uninstall",
            Padding = new Thickness(16, 7, 16, 7),
            HorizontalAlignment = HorizontalAlignment.Right,
            Cursor = Cursors.Hand,
            Background = new SolidColorBrush(Color.FromRgb(240, 106, 106)),
            Foreground = new SolidColorBrush(Color.FromRgb(8, 10, 13)),
            BorderThickness = new Thickness(0)
        };
        _uninstallBtn.Click += (_, _) =>
        {
            _uninstallBtn.IsEnabled = false;
            var res = UninstallerEngine.Uninstall(AppContext.BaseDirectory, _removeDataCheck.IsChecked == true);
            _statusText.Text = res.Message;
        };
        stack.Children.Add(_uninstallBtn);
        Content = stack;
    }
}
