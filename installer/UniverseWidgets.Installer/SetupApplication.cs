using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Microsoft.Win32;

namespace UniverseWidgets.Installer;

public sealed class SetupApplication : System.Windows.Application
{
    [STAThread]
    public static int Main(string[] args)
    {
        if (args.Any(a => a.Equals("--silent", StringComparison.OrdinalIgnoreCase)))
        {
            string dir = GetArg(args, "--dir") ?? InstallerEngine.DefaultInstallDirectory;
            string? extPayload = GetArg(args, "--payload");
            bool noShortcuts = args.Any(a => a.Equals("--no-shortcuts", StringComparison.OrdinalIgnoreCase));
            bool noRegistry = args.Any(a => a.Equals("--no-registry", StringComparison.OrdinalIgnoreCase));
            bool noStartup = args.Any(a => a.Equals("--no-startup", StringComparison.OrdinalIgnoreCase));

            var opts = new InstallOptions(dir, !noStartup, !noShortcuts, !noShortcuts, !noRegistry, extPayload);
            var res = InstallerEngine.RunAsync(opts).GetAwaiter().GetResult();
            Console.WriteLine(res.Message);
            return res.Success ? 0 : 1;
        }

        var app = new SetupApplication();
        return app.Run(new SetupWindow());
    }

    private static string? GetArg(string[] args, string name)
    {
        for (int i = 0; i < args.Length - 1; i++)
        {
            if (args[i].Equals(name, StringComparison.OrdinalIgnoreCase))
            {
                return args[i + 1];
            }
        }
        return null;
    }
}

public sealed class SetupWindow : Window
{
    private readonly TextBox _dirBox;
    private readonly CheckBox _startupCheck;
    private readonly CheckBox _desktopCheck;
    private readonly CheckBox _startMenuCheck;
    private readonly ProgressBar _progressBar;
    private readonly TextBlock _statusText;
    private readonly Button _installButton;
    private readonly Button _launchButton;

    public SetupWindow()
    {
        Title = "Universe Widgets By CatsBlock Setup";
        Width = 580;
        Height = 400;
        ResizeMode = ResizeMode.NoResize;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        Background = new SolidColorBrush(Color.FromRgb(11, 12, 14));
        Foreground = new SolidColorBrush(Color.FromRgb(237, 239, 242));

        var root = new StackPanel { Margin = new Thickness(28) };
        root.Children.Add(new TextBlock
        {
            Text = "Universe Widgets By CatsBlock Setup",
            FontSize = 20,
            FontWeight = FontWeights.SemiBold,
            Foreground = Foreground
        });
        root.Children.Add(new TextBlock
        {
            Text = "Per-user installation without administrator privileges.",
            FontSize = 13,
            Foreground = new SolidColorBrush(Color.FromRgb(164, 172, 184)),
            Margin = new Thickness(0, 4, 0, 20)
        });

        root.Children.Add(new TextBlock { Text = "Installation directory", FontSize = 12, Foreground = new SolidColorBrush(Color.FromRgb(164, 172, 184)) });
        var dirRow = new DockPanel { Margin = new Thickness(0, 4, 0, 14) };
        var browseBtn = MakeButton("Browse", false);
        DockPanel.SetDock(browseBtn, Dock.Right);
        browseBtn.Margin = new Thickness(8, 0, 0, 0);
        browseBtn.Click += (_, _) =>
        {
            var dlg = new OpenFolderDialog();
            if (dlg.ShowDialog() == true) _dirBox!.Text = dlg.FolderName;
        };
        _dirBox = new TextBox
        {
            Text = InstallerEngine.DefaultInstallDirectory,
            Background = new SolidColorBrush(Color.FromRgb(26, 29, 34)),
            Foreground = Foreground,
            BorderBrush = new SolidColorBrush(Color.FromRgb(94, 103, 117)),
            Padding = new Thickness(8, 5, 8, 5)
        };
        dirRow.Children.Add(browseBtn);
        dirRow.Children.Add(_dirBox);
        root.Children.Add(dirRow);

        _startupCheck = MakeCheck("Start Universe Widgets when I sign in to Windows (Recommended)", true);
        _desktopCheck = MakeCheck("Create Desktop shortcut", true);
        _startMenuCheck = MakeCheck("Create Start Menu shortcut", true);
        root.Children.Add(_startupCheck);
        root.Children.Add(_desktopCheck);
        root.Children.Add(_startMenuCheck);

        _progressBar = new ProgressBar
        {
            Height = 6,
            Minimum = 0,
            Maximum = 100,
            Margin = new Thickness(0, 18, 0, 8),
            Background = new SolidColorBrush(Color.FromRgb(26, 29, 34)),
            Foreground = new SolidColorBrush(Color.FromRgb(91, 155, 248)),
            BorderThickness = new Thickness(0)
        };
        root.Children.Add(_progressBar);

        _statusText = new TextBlock
        {
            Text = "Ready to install.",
            FontSize = 12,
            Foreground = new SolidColorBrush(Color.FromRgb(164, 172, 184)),
            Margin = new Thickness(0, 0, 0, 18),
            TextWrapping = TextWrapping.Wrap
        };
        root.Children.Add(_statusText);

        var actions = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
        _launchButton = MakeButton("Launch Universe Widgets", true);
        _launchButton.Visibility = Visibility.Collapsed;
        _launchButton.Margin = new Thickness(0, 0, 8, 0);
        _launchButton.Click += (_, _) =>
        {
            string exe = Path.Combine(_dirBox.Text, "UniverseWidgets.exe");
            if (File.Exists(exe))
            {
                Process.Start(new ProcessStartInfo(exe)
                {
                    UseShellExecute = true,
                    WorkingDirectory = _dirBox.Text
                });
            }
            Close();
        };

        _installButton = MakeButton("Install", true);
        _installButton.Click += async (_, _) => await RunInstallAsync();

        actions.Children.Add(_launchButton);
        actions.Children.Add(_installButton);
        root.Children.Add(actions);

        Content = root;
    }

    private async Task RunInstallAsync()
    {
        _installButton.IsEnabled = false;
        var opts = new InstallOptions(
            _dirBox.Text,
            _startupCheck.IsChecked == true,
            _desktopCheck.IsChecked == true,
            _startMenuCheck.IsChecked == true,
            RegisterUninstallEntry: true);

        var progress = new Progress<(int Percent, string Status)>(p =>
        {
            _progressBar.Value = p.Percent;
            _statusText.Text = p.Status;
        });

        var result = await Task.Run(() => InstallerEngine.RunAsync(opts, progress));
        _statusText.Text = result.Message;
        if (result.Success)
        {
            _installButton.Visibility = Visibility.Collapsed;
            _launchButton.Visibility = Visibility.Visible;
        }
        else
        {
            _installButton.IsEnabled = true;
        }
    }

    private CheckBox MakeCheck(string text, bool isChecked) => new()
    {
        Content = text,
        IsChecked = isChecked,
        Foreground = Foreground,
        Margin = new Thickness(0, 4, 0, 4),
        Cursor = Cursors.Hand
    };

    private static Button MakeButton(string text, bool primary) => new()
    {
        Content = text,
        Padding = new Thickness(16, 7, 16, 7),
        Cursor = Cursors.Hand,
        Background = new SolidColorBrush(primary ? Color.FromRgb(91, 155, 248) : Color.FromRgb(26, 29, 34)),
        Foreground = new SolidColorBrush(primary ? Color.FromRgb(8, 10, 13) : Color.FromRgb(237, 239, 242)),
        BorderBrush = new SolidColorBrush(primary ? Color.FromRgb(91, 155, 248) : Color.FromRgb(94, 103, 117)),
        BorderThickness = new Thickness(1)
    };
}
