using System.IO;
using System.Windows.Media;

namespace Shelf;

// The MP3s are built into the exe. MediaPlayer can only open files, so they get copied out first.
public static class Sound
{
    static readonly MediaPlayer MusicPlayer = new() { Volume = 0.35 };
    static readonly MediaPlayer ClickPlayer = new();
    static bool musicOpened, clickOpened;

    public static void Click()
    {
        if (!clickOpened) { ClickPlayer.Open(Extract("click.mp3")); clickOpened = true; }
        ClickPlayer.Position = TimeSpan.Zero;
        ClickPlayer.Play();
    }

    public static void Music(bool on)
    {
        if (!on) { MusicPlayer.Pause(); return; }
        if (!musicOpened)
        {
            MusicPlayer.MediaEnded += (_, _) => { MusicPlayer.Position = TimeSpan.Zero; MusicPlayer.Play(); };
            MusicPlayer.Open(Extract("coolassmusicimade.mp3"));
            musicOpened = true;
        }
        MusicPlayer.Play();
    }

    static Uri Extract(string name)
    {
        Directory.CreateDirectory(Store.Dir);
        var path = Path.Combine(Store.Dir, name);
        using var source = typeof(Sound).Assembly.GetManifestResourceStream(name)!;
        // Rewrite only when the track changed, so a second copy of Shelf doesn't fight over the file.
        if (!File.Exists(path) || new FileInfo(path).Length != source.Length)
        {
            using var target = File.Create(path);
            source.CopyTo(target);
        }
        return new Uri(path);
    }
}
