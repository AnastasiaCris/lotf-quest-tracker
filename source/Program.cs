using System.Diagnostics;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

namespace LotfQuestTracker;

static class Program
{
    [STAThread]
    static void Main()
    {
        ApplicationConfiguration.Initialize();
        Application.Run(new MainForm());
    }
}

/// <summary>
/// Hosts the quest tracker page in WebView2. The page is served from https://tracker.local/,
/// and the game's save folder is exposed read-only at https://saves.tracker.local/.
/// A file watcher tells the page when the game writes a save, so it can re-sync by itself.
/// </summary>
sealed class MainForm : Form
{
    const string Host = "tracker.local";
    static readonly string LocalAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
    static readonly string SaveDir = Path.Combine(LocalAppData, "LOTF2", "Saved", "SaveGames");
    static readonly string DataDir = Path.Combine(LocalAppData, "LotF Quest Tracker", "app-data");
    static readonly Regex SaveName = new(@"^Save\d+(_b\d+)?\.sav$", RegexOptions.IgnoreCase);
    const string SaveHost = "saves.tracker.local";
    const string NoCache = "Cache-Control: no-store\r\nAccess-Control-Allow-Origin: https://tracker.local\r\n";

    readonly WebView2 web = new() { Dock = DockStyle.Fill, DefaultBackgroundColor = Color.FromArgb(17, 16, 22) };
    readonly System.Windows.Forms.Timer debounce = new() { Interval = 3000 };
    FileSystemWatcher? watcher;

    public MainForm()
    {
        Text = "Lords of the Fallen Quests";
        Size = new Size(1280, 900);
        MinimumSize = new Size(420, 500);
        StartPosition = FormStartPosition.CenterScreen;
        BackColor = Color.FromArgb(17, 16, 22);
        try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }
        Controls.Add(web);
        debounce.Tick += (_, _) =>
        {
            debounce.Stop();
            try { web.CoreWebView2?.PostWebMessageAsString("saves-changed"); } catch { }
        };
        Load += async (_, _) => await InitAsync();
        FormClosed += (_, _) => watcher?.Dispose();
    }

    async Task InitAsync()
    {
        try
        {
            Directory.CreateDirectory(DataDir);
            var env = await CoreWebView2Environment.CreateAsync(null, DataDir);
            await web.EnsureCoreWebView2Async(env);
        }
        catch (Exception ex)
        {
            MessageBox.Show(this,
                "The tracker needs the Microsoft Edge WebView2 Runtime, which could not be started.\n\n" + ex.Message,
                Text, MessageBoxButtons.OK, MessageBoxIcon.Error);
            Close();
            return;
        }

        var core = web.CoreWebView2;
        core.Settings.IsStatusBarEnabled = false;
        core.Settings.AreDevToolsEnabled = false;
        core.Settings.IsZoomControlEnabled = true;
        core.SetVirtualHostNameToFolderMapping(Host, Path.Combine(AppContext.BaseDirectory, "web"),
            CoreWebView2HostResourceAccessKind.Allow);
        core.AddWebResourceRequestedFilter($"https://{SaveHost}/*", CoreWebView2WebResourceContext.All);
        core.WebResourceRequested += OnSaveRequest;

        // Links to guides and sources open in the normal browser, never inside the app.
        core.NewWindowRequested += (_, e) => { e.Handled = true; OpenExternal(e.Uri); };
        core.NavigationStarting += (_, e) =>
        {
            if (!e.Uri.StartsWith($"https://{Host}/", StringComparison.OrdinalIgnoreCase))
            {
                e.Cancel = true;
                OpenExternal(e.Uri);
            }
        };

        StartWatcher();
        core.Navigate($"https://{Host}/index.html");
    }

    static void OpenExternal(string uri)
    {
        if (uri.StartsWith("https://", StringComparison.OrdinalIgnoreCase) || uri.StartsWith("http://", StringComparison.OrdinalIgnoreCase))
        {
            try { Process.Start(new ProcessStartInfo(uri) { UseShellExecute = true }); } catch { }
        }
    }

    void OnSaveRequest(object? sender, CoreWebView2WebResourceRequestedEventArgs e)
    {
        var env = web.CoreWebView2.Environment;
        var name = Uri.UnescapeDataString(new Uri(e.Request.Uri).AbsolutePath).TrimStart('/');

        if (name == "list.json")
        {
            var exists = Directory.Exists(SaveDir);
            var files = exists
                ? new DirectoryInfo(SaveDir).GetFiles("Save*.sav")
                    .Where(f => SaveName.IsMatch(f.Name))
                    .Select(f => new { name = f.Name, size = f.Length, mtime = new DateTimeOffset(f.LastWriteTimeUtc).ToUnixTimeMilliseconds() })
                    .ToArray()
                : [];
            var json = JsonSerializer.SerializeToUtf8Bytes(new { folder = SaveDir, exists, files });
            e.Response = env.CreateWebResourceResponse(new MemoryStream(json), 200, "OK", NoCache + "Content-Type: application/json");
            return;
        }

        if (!SaveName.IsMatch(name))
        {
            e.Response = env.CreateWebResourceResponse(null, 404, "Not Found", NoCache);
            return;
        }

        try
        {
            // Read-only, and shared so the game can keep writing while we read.
            using var fs = new FileStream(Path.Combine(SaveDir, name), FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            var bytes = new byte[fs.Length];
            fs.ReadExactly(bytes);
            e.Response = env.CreateWebResourceResponse(new MemoryStream(bytes), 200, "OK", NoCache + "Content-Type: application/octet-stream");
        }
        catch (Exception ex)
        {
            e.Response = env.CreateWebResourceResponse(new MemoryStream(Encoding.UTF8.GetBytes(ex.Message)), 503, "Busy", NoCache + "Content-Type: text/plain");
        }
    }

    void StartWatcher()
    {
        if (!Directory.Exists(SaveDir)) return;
        watcher = new FileSystemWatcher(SaveDir, "Save*.sav")
        {
            NotifyFilter = NotifyFilters.LastWrite | NotifyFilters.FileName | NotifyFilters.Size
        };
        void Poke() { try { BeginInvoke(() => { debounce.Stop(); debounce.Start(); }); } catch { } }
        watcher.Changed += (_, _) => Poke();
        watcher.Created += (_, _) => Poke();
        watcher.Renamed += (_, _) => Poke();
        watcher.EnableRaisingEvents = true;
    }
}
