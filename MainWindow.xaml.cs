using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Interop;

namespace Shelf;

public partial class MainWindow : Window
{
    [DllImport("dwmapi.dll")]
    static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);

    readonly List<Game> library = Store.Load();
    string tab = "Library";
    readonly Settings settings = Store.LoadSettings();
    int view, session, banner;
    bool launching, inGame;

    public MainWindow()
    {
        InitializeComponent();
        MusicBox.IsChecked = settings.Music;
        ClicksBox.IsChecked = settings.Clicks;
        AddHandler(ButtonBase.ClickEvent, new RoutedEventHandler((_, _) => { if (settings.Clicks) Sound.Click(); }), true);
        try { StartMenu.TakeOver(); }
        catch (Exception ex) { Status.Text = $"Couldn't update the Start menu: {ex.Message}"; }
        SourceInitialized += (_, _) =>
        {
            int on = 1;
            DwmSetWindowAttribute(new WindowInteropHelper(this).Handle, 20, ref on, sizeof(int));
        };
        Loaded += async (_, _) =>
        {
            Show(tab);
            await Safe(() => { UpdateMusic(); return Task.CompletedTask; });
            var first = library.MaxBy(g => g.LastPlayed);
            if (first?.LastPlayed == null && library.Count > 0) first = library[Random.Shared.Next(library.Count)];
            if (first != null) await Safe(() => ShowBanner(first));
            await Safe(Refresh);
        };
    }

    async Task Safe(Func<Task> work)
    {
        try { await work(); }
        catch (Exception ex) { Status.Text = $"Couldn't finish that: {ex.Message}"; }
    }

    async Task Refresh()
    {
        foreach (var fresh in await Roblox.Details(library.Select(g => g.UniverseId)))
        {
            var g = library.First(x => x.UniverseId == fresh.UniverseId);
            (g.Name, g.Icon, g.Playing, g.Genre) = (fresh.Name, fresh.Icon ?? g.Icon, fresh.Playing, fresh.Genre);
        }
        Store.Save(library);
        if (tab is not ("Recommended" or "Search")) Show(tab);
    }

    void Show(string name)
    {
        tab = name;
        view++;
        IEnumerable<Game> games = name switch
        {
            "Recent" => library.Where(g => g.LastPlayed != null).OrderByDescending(g => g.LastPlayed),
            "Favorites" => library.Where(g => g.Favorite),
            "Most played" => library.Where(g => g.Minutes > 0).OrderByDescending(g => g.Minutes),
            _ => library.OrderBy(g => g.Name)
        };
        var list = games.ToList();
        SetCards(list);
        Status.Text = list.Count > 0 ? "" : "Nothing here yet. Search for a game above, then press Play or the star.";
    }

    async void Nav_Click(object sender, RoutedEventArgs e)
    {
        var name = (string)((RadioButton)sender).Content;
        if (name != "Recommended") { Show(name); return; }
        tab = name;
        await Safe(Recommend);
    }

    // Weights genres by your play time and favorites, then searches them.
    async Task Recommend()
    {
        int mine = ++view;
        Cards.ItemsSource = null;
        var genres = library.Where(g => g.Genre is { Length: > 0 } && g.Genre != "All")
            .GroupBy(g => g.Genre)
            .OrderByDescending(x => x.Sum(g => g.Minutes + (g.Favorite ? 60 : 0) + 1))
            .Take(3).Select(x => x.Key).ToList();
        if (genres.Count == 0) { Status.Text = "Add and play a few games first, then check back."; return; }
        Status.Text = "Finding games…";
        var ids = new List<long>();
        foreach (var genre in genres) ids.AddRange((await Roblox.Search(genre)).Take(12));
        var owned = library.Select(g => g.UniverseId).ToHashSet();
        var found = await Roblox.Details(ids.Where(i => !owned.Contains(i)));
        if (mine != view) return;
        SetCards(found.OrderByDescending(g => g.Playing).ToList());
        Status.Text = "Because you play: " + string.Join(", ", genres);
    }

    async void Search_KeyDown(object sender, KeyEventArgs e)
    {
        var text = SearchBox.Text.Trim();
        if (e.Key != Key.Enter || text.Length == 0) return;
        await Safe(async () =>
        {
            int mine = ++view;
            tab = "Search";
            foreach (RadioButton b in Nav.Children) b.IsChecked = false;
            Cards.ItemsSource = null;
            Status.Text = "Searching…";
            var link = Regex.Match(text, @"^(?:\d+$|.*roblox\.com/(?:[a-z-]+/)?games/(\d+))");
            var ids = link.Success
                ? new List<long> { await Roblox.UniverseOf(long.Parse(link.Groups[1].Success ? link.Groups[1].Value : text)) }
                : await Roblox.Search(text);
            var found = await Roblox.Details(ids);
            if (mine != view) return;
            SetCards(found.Select(f => library.FirstOrDefault(g => g.UniverseId == f.UniverseId) ?? f).ToList());
            Status.Text = found.Count == 0 ? "No games found. Try another name or paste the game's link." : "";
        });
    }

    void SetCards(IEnumerable<Game> games)
    {
        Cards.ItemsSource = games;
        var time = TimeSpan.FromMilliseconds(250);
        Cards.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, time));
        Cards.RenderTransform.BeginAnimation(TranslateTransform.YProperty,
            new DoubleAnimation(16, 0, time) { EasingFunction = new CubicEase() });
    }

    // Picks a random one of the game's thumbnails and fades it in.
    async Task ShowBanner(Game g)
    {
        int mine = ++banner;
        var urls = await Roblox.Thumbnails(g.UniverseId);
        if (urls.Count == 0 || mine != banner) return;
        var bytes = await Roblox.Download(urls[Random.Shared.Next(urls.Count)]);
        if (mine != banner) return;
        var image = new BitmapImage();
        image.BeginInit();
        image.CacheOption = BitmapCacheOption.OnLoad;
        image.StreamSource = new MemoryStream(bytes);
        image.EndInit();
        BannerImage.Source = image;
        BannerName.Text = g.Name;
        Banner.Visibility = Visibility.Visible;
        BannerImage.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(500)));
    }

    async void Card_Click(object sender, MouseButtonEventArgs e) => await Safe(() => ShowBanner(GameOf(sender)));

    // Music stays quiet while a game is running.
    void UpdateMusic() => Sound.Music(settings.Music && !inGame);

    void Settings_Click(object sender, RoutedEventArgs e) => SettingsMenu.IsOpen = true;

    async void Setting_Changed(object sender, RoutedEventArgs e) => await Safe(() =>
    {
        settings.Music = MusicBox.IsChecked == true;
        settings.Clicks = ClicksBox.IsChecked == true;
        UpdateMusic();
        Store.SaveSettings(settings);
        return Task.CompletedTask;
    });

    async void Studio_Click(object sender, RoutedEventArgs e) => await Safe(() =>
    {
        Roblox.OpenStudio();
        Close();
        return Task.CompletedTask;
    });

    static Game GameOf(object sender) => (Game)((FrameworkElement)sender).DataContext;

    Game Keep(Game g)
    {
        var existing = library.FirstOrDefault(x => x.UniverseId == g.UniverseId);
        if (existing != null) return existing;
        library.Add(g);
        return g;
    }

    void Redraw() { Cards.Items.Refresh(); Store.Save(library); }

    void Star_Click(object sender, RoutedEventArgs e)
    {
        var g = Keep(GameOf(sender));
        g.Favorite = !g.Favorite;
        if (tab == "Favorites") { Store.Save(library); Show(tab); } else Redraw();
    }

    void Remove_Click(object sender, RoutedEventArgs e)
    {
        library.RemoveAll(x => x.UniverseId == GameOf(sender).UniverseId);
        Store.Save(library);
        if (tab is not ("Search" or "Recommended")) Show(tab);
    }

    async void Play_Click(object sender, RoutedEventArgs e)
    {
        if (launching) return;
        launching = true;
        var g = Keep(GameOf(sender));
        await Safe(async () =>
        {
            string server = null;
            if (BestBox.IsChecked == true)
            {
                Status.Text = "Picking a server…";
                try { server = await Roblox.BestServer(g.PlaceId); }
                catch (Exception) { server = null; } // rate limited: let Roblox choose
            }
            Roblox.Launch(g.PlaceId, server);
            inGame = true;
            UpdateMusic();
            g.LastPlayed = DateTime.Now;
            Redraw();
            Status.Text = $"Launching {g.Name}" + (server == null ? "" : " on the picked server");
            _ = Track(g, ++session);
            _ = Safe(() => ShowBanner(g));
        });
        launching = false;
    }

    async Task Track(Game g, int mine)
    {
        var launched = DateTime.UtcNow;
        // Give an already open client time to close before looking for the new one.
        await Task.Delay(8000);
        for (int i = 0; i < 45 && !Roblox.Running; i++) await Task.Delay(2000);
        var last = DateTime.UtcNow;
        while (mine == session && Roblox.Running)
        {
            await Task.Delay(2000);
            if (mine != session) return;
            g.Minutes += (DateTime.UtcNow - last).TotalMinutes;
            last = DateTime.UtcNow;
            Store.Save(library);
            if (LeftGame(launched))
            {
                CloseRoblox();
                WindowState = WindowState.Normal;
                Activate();
                break;
            }
        }
        if (mine != session) return;
        inGame = false;
        UpdateMusic();
        Cards.Items.Refresh();
    }

    // Roblox writes this line to its log when you leave a game for its home screen.
    static bool LeftGame(DateTime since)
    {
        try
        {
            var dir = new DirectoryInfo(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Roblox", "logs"));
            var log = dir.GetFiles("*Player*.log").Where(f => f.CreationTimeUtc >= since)
                .OrderByDescending(f => f.LastWriteTimeUtc).FirstOrDefault();
            if (log == null) return false;
            using var reader = new StreamReader(new FileStream(log.FullName, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete));
            return reader.ReadToEnd().Contains("leaveUGCGameInternal");
        }
        catch (IOException) { return false; }
    }

    static void CloseRoblox()
    {
        foreach (var p in Process.GetProcessesByName("RobloxPlayerBeta"))
            using (p)
            {
                try { if (!p.CloseMainWindow() || !p.WaitForExit(3000)) p.Kill(); }
                catch (Exception) { } // it already exited
            }
    }
}
