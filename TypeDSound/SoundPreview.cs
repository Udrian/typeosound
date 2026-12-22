using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Threading;
using TypeD.Models.Data.Hooks;
using TypeD.Models.Interfaces;
using TypeOEngine.Typedeaf.Sound;
using AudioContent = TypeOEngine.Typedeaf.Sound.Contents.Sound;

namespace TypeDSound;

internal sealed class SoundPreview : IDisposable
{
    private readonly ILogModel Log;
    private readonly DispatcherTimer Timer;
    private SoundFilePlayer Player;
    private string Path;
    private bool Disposed;
    private event Action Changed;

    internal SoundPreview(ILogModel log)
    {
        Log = log;
        Timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(100) };
        Timer.Tick += (_, _) => Run(Refresh);
    }

    internal void CreatePreview(ContentPreviewHook hook)
    {
        var path = hook.GetPath?.Invoke();
        if (hook.Presentation == ContentPreviewPresentation.Inline)
        {
            if (hook.ContentType == null || !typeof(AudioContent).IsAssignableFrom(hook.ContentType)) return;
            hook.Result = CreateInline(hook.GetPath, hook.PathSource);
            return;
        }
        if (!IsSound(path)) return;
        hook.Result = hook.Presentation == ContentPreviewPresentation.Menu
            ? CreateMenu(path)
            : CreateSelector(path);
    }

    private static bool IsSound(string path)
    {
        var extension = System.IO.Path.GetExtension(path);
        return string.Equals(extension, ".wav", StringComparison.OrdinalIgnoreCase)
            || string.Equals(extension, ".ogg", StringComparison.OrdinalIgnoreCase)
            || string.Equals(extension, ".mp3", StringComparison.OrdinalIgnoreCase);
    }

    private MenuItem CreateMenu(string path)
    {
        var item = new MenuItem { Header = IsPlaying(path) ? "Stop playing" : "Play" };
        item.Click += (_, _) => Run(() => Toggle(path));
        return item;
    }

    private Control CreateInline(Func<string> getPath, System.ComponentModel.INotifyPropertyChanged pathSource)
    {
        var button = new Button { Padding = new Thickness(8, 0), MinHeight = 0, VerticalAlignment = VerticalAlignment.Stretch };
        void Update()
        {
            var path = getPath();
            button.Content = IsPlaying(path) ? "■" : "▶";
            ToolTip.SetTip(button, IsPlaying(path) ? "Stop playing" : "Play sound");
            button.IsEnabled = !Disposed && IsSound(path) && File.Exists(path);
        }
        System.ComponentModel.PropertyChangedEventHandler pathChanged = (_, _) => Update();
        button.AttachedToVisualTree += (_, _) =>
        {
            Changed += Update;
            if (pathSource != null) pathSource.PropertyChanged += pathChanged;
            Update();
        };
        button.DetachedFromVisualTree += (_, _) =>
        {
            Changed -= Update;
            if (pathSource != null) pathSource.PropertyChanged -= pathChanged;
        };
        button.Click += (_, _) => Run(() => Toggle(getPath()));
        return button;
    }

    private Control CreateSelector(string path)
    {
        var play = new Button { Content = "▶" };
        var pause = new Button { Content = "Ⅱ" };
        var stop = new Button { Content = "■" };
        ToolTip.SetTip(play, "Play");
        ToolTip.SetTip(pause, "Pause");
        ToolTip.SetTip(stop, "Stop");
        var current = new TextBlock { VerticalAlignment = VerticalAlignment.Center, Text = "0:00" };
        var total = new TextBlock { VerticalAlignment = VerticalAlignment.Center, Text = "0:00" };
        var slider = new Slider { Minimum = 0, Maximum = 1, VerticalAlignment = VerticalAlignment.Center };
        var panel = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,Auto,Auto,Auto,*,Auto"), ColumnSpacing = 6 };
        panel.Children.Add(play);
        Grid.SetColumn(pause, 1); panel.Children.Add(pause);
        Grid.SetColumn(stop, 2); panel.Children.Add(stop);
        Grid.SetColumn(current, 3); panel.Children.Add(current);
        Grid.SetColumn(slider, 4); panel.Children.Add(slider);
        Grid.SetColumn(total, 5); panel.Children.Add(total);
        var updating = false;
        void Update()
        {
            var player = SamePath(path) ? Player : null;
            updating = true;
            try
            {
                var position = player?.Position ?? TimeSpan.Zero;
                var duration = player?.Duration ?? TimeSpan.Zero;
                slider.Maximum = Math.Max(0.001, duration.TotalSeconds);
                slider.Value = Math.Clamp(position.TotalSeconds, 0, slider.Maximum);
                current.Text = Format(position);
                total.Text = Format(duration);
                play.IsEnabled = player != null && !player.IsPlaying;
                pause.IsEnabled = player?.IsPlaying == true;
                stop.IsEnabled = player != null;
                slider.IsEnabled = player != null;
            }
            finally { updating = false; }
        }
        panel.AttachedToVisualTree += (_, _) =>
        {
            Changed += Update;
            Run(() => Load(path));
            Update();
        };
        panel.DetachedFromVisualTree += (_, _) =>
        {
            Changed -= Update;
            if (SamePath(path)) Run(Clear);
        };
        play.Click += (_, _) => Run(() => { if (SamePath(path)) Player.Play(); Refresh(); });
        pause.Click += (_, _) => Run(() => { if (SamePath(path)) Player.Pause(); Refresh(); });
        stop.Click += (_, _) => Run(() => { if (SamePath(path)) Player.Stop(); Refresh(); });
        slider.ValueChanged += (_, _) =>
        {
            if (!updating && SamePath(path))
                Run(() => { Player.Position = TimeSpan.FromSeconds(Math.Min(slider.Value, Player.Duration.TotalSeconds)); Refresh(); });
        };
        return panel;
    }

    private static string Format(TimeSpan value) => value.TotalHours >= 1
        ? $"{(int)value.TotalHours}:{value.Minutes:00}:{value.Seconds:00}.{value.Milliseconds / 10:00}"
        : $"{(int)value.TotalMinutes}:{value.Seconds:00}.{value.Milliseconds / 10:00}";

    private bool SamePath(string path) => Player != null && string.Equals(Path, path,
        OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal);
    private bool IsPlaying(string path) => SamePath(path) && Player.IsPlaying;

    private void Toggle(string path)
    {
        if (!IsSound(path) || !File.Exists(path))
            throw new FileNotFoundException("The selected sound file is unavailable.", path);
        if (IsPlaying(path))
            Player.Stop();
        else
        {
            Load(path);
            Player.Play();
        }
        Refresh();
    }

    private void Load(string path)
    {
        if (SamePath(path)) return;
        Clear();
        Player = new SoundFilePlayer(path);
        Path = path;
        Timer.Start();
        Refresh();
    }

    private void Refresh() => Changed?.Invoke();

    private void Clear()
    {
        Timer.Stop();
        Player?.Dispose();
        Player = null;
        Path = null;
        Refresh();
    }

    private void Run(Action action)
    {
        try
        {
            ObjectDisposedException.ThrowIf(Disposed, this);
            action();
        }
        catch (Exception ex) { Log.Log($"Could not preview sound: {ex}"); }
    }

    public void Dispose()
    {
        if (Disposed) return;
        Disposed = true;
        Clear();
        Changed = null;
    }
}
