using Godot;
using System;
using System.Linq;
using System.Collections.Generic;

namespace TransportSandbox;

/// <summary>Gameplay HUD and its view/settings windows. Game systems own the actual state.</summary>
public partial class GameHUD : Control
{
    public event Action? PauseRequested;
    public event Action? SaveRequested;
    public WorldCamera Camera = null!;
    public TerrainWorld World = null!;
    public TrackEditor Editor = null!;
    public WindowManager Windows = null!;
    public string PreferencesFile = "user://game-ui.cfg";
    public SoundSettings SoundSettings = new();
    public GraphicsSettings GraphicsSettings = new();
    public Action ApplyGraphics = () => { };
    public WindowManager? SettingsManager;
    public HSlider MasterVolume = null!, EngineVolume = null!, WheelVolume = null!, CurveVolume = null!;
    public CheckBox MuteSound = null!;
    public CheckBox UseAiModelledVehicles = null!;
    public bool AiVehiclesEnabled;
    public Action<bool> AiVehiclesChanged = _ => { };
    public PanelContainer ActionBar = null!, DebugPanel = null!;
    public Button BuildButton = null!, VehiclesButton = null!, TrainsButton = null!, StationsButton = null!, CameraButton = null!, ViewButton = null!, MenuButton = null!;
    public Button IndustriesButton = null!;
    public GameWindow ViewWindow = null!, SettingsWindow = null!;
    public CheckBox Contours = null!, TrackAltitudes = null!;
    public OptionButton ContourInterval = null!, CameraMode = null!;
    public Label Hint = null!, ContourLegend = null!;
    private HBoxContainer _top = null!;
    private HBoxContainer _brand = null!;
    private Label _debug = null!;
    private VBoxContainer _settingsRoot = null!, _gameplayRoot = null!, _soundRoot = null!;
    private static readonly int[] Intervals = { 5, 10, 20, 50, 100 };
    private double _debugElapsed;
    private readonly Dictionary<Button, string> _topLabels = new();
    private readonly Dictionary<HSlider, Label> _volumeLabels = new();
    public override void _Ready()
    {
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        MouseFilter = MouseFilterEnum.Ignore;
        Theme = UiSkin.CreateTheme();
        _brand = new()
        {
            MouseFilter = MouseFilterEnum.Ignore
        };
        _brand.AddThemeConstantOverride("separation", 12);
        AddChild(_brand);
        var emblem = new PanelContainer { CustomMinimumSize = new(29, 32), MouseFilter = MouseFilterEnum.Ignore };
        emblem.AddThemeStyleboxOverride("panel", UiSkin.Box("00000000", "8baf9b66", 5, 3, 3));
        _brand.AddChild(emblem);
        emblem.AddChild(new TextureRect { Texture = UiSkin.Icon("trains"), ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered, CustomMinimumSize = new(22, 24), MouseFilter = MouseFilterEnum.Ignore });
        var brand = UiSkin.Label(_brand, "TRANSPORT SANDBOX", 12, "e8eddf");
        brand.MouseFilter = MouseFilterEnum.Ignore;
        brand.VerticalAlignment = VerticalAlignment.Center;
        brand.AddThemeFontOverride("font", new FontVariation { BaseFont = new SystemFont { FontNames = new[] { "Inter", "Segoe UI", "sans-serif" }, FontWeight = 600 }, SpacingGlyph = 2 });
        brand.AddThemeColorOverride("font_shadow_color", new("182c2b"));
        brand.AddThemeConstantOverride("shadow_offset_y", 1);
        brand.AddThemeConstantOverride("shadow_outline_size", 4);
        _top = new();
        _top.AddThemeConstantOverride("separation", 7);
        AddChild(_top);
        Button Top(string text, string icon, Action action)
        {
            var button = new Button { Text = text, Icon = UiSkin.Icon(icon), ExpandIcon = false };
            button.AddThemeConstantOverride("icon_max_width", 16);
            UiSkin.Button(button);
            button.Pressed += action;
            _top.AddChild(button);
            _topLabels[button] = text;
            return button;
        }
        CameraButton = Top("Overlook · C", "camera", () => { if (Camera.WalkingMode) Camera.SetWalkingMode(false); else Camera.SetFreeMode(!Camera.FreeMode); });
        CameraButton.TooltipText = "Switch camera mode (C)";
        ViewButton = Top("View", "view", () => Toggle(ViewWindow));
        var share = Top("Copy world seed", "copy", () => { });
        share.Pressed += () =>
        {
            DisplayServer.ClipboardSet(World.Generator.SeedText);
            _topLabels[share] = "Seed copied";
            LayoutHUD();
            GetTree().CreateTimer(2).Timeout += () => { if (IsInstanceValid(this)) { _topLabels[share] = "Copy world seed"; LayoutHUD(); } };
        };
        MenuButton = Top("Menu", "pause", () => PauseRequested?.Invoke());
        MenuButton.TooltipText = "Pause menu (Esc)";
        Top("Save · F5", "download", () => SaveRequested?.Invoke());
        ActionBar = new();
        var barStyle = UiSkin.Box("1c302bef", "b2c6b455", 9, 7, 7);
        barStyle.ShadowColor = new("07151055");
        barStyle.ShadowSize = 12;
        ActionBar.AddThemeStyleboxOverride("panel", barStyle);
        AddChild(ActionBar);
        var actions = new HBoxContainer();
        actions.AddThemeConstantOverride("separation", 7);
        ActionBar.AddChild(actions);
        Button ActionButton(string text, string icon)
        {
            var button = new Button { Text = text, Icon = UiSkin.Icon(icon), ExpandIcon = false, CustomMinimumSize = new(0, 44) };
            button.AddThemeConstantOverride("icon_max_width", 22);
            UiSkin.Button(button, true);
            actions.AddChild(button);
            return button;
        }
        BuildButton = ActionButton("", "fence");
        BuildButton.IconAlignment = HorizontalAlignment.Center;
        BuildButton.TooltipText = "Build track";
        BuildButton.ToggleMode = true;
        BuildButton.Toggled += Editor.SetEnabled;
        VehiclesButton = ActionButton("Vehicles", "vehicles");
        VehiclesButton.Disabled = true;
        VehiclesButton.TooltipText = "Vehicle purchasing is not ported yet.";
        TrainsButton = ActionButton("Trains", "trains");
        TrainsButton.Disabled = true;
        TrainsButton.TooltipText = "Train windows are not ported yet.";
        StationsButton = ActionButton("", "station");
        StationsButton.IconAlignment = HorizontalAlignment.Center;
        StationsButton.TooltipText = "Stations";
        IndustriesButton = ActionButton("", "industry");
        IndustriesButton.IconAlignment = HorizontalAlignment.Center; IndustriesButton.TooltipText = "Industries";
        Editor.EnabledChanged += SynchronizeBuild;
        Hint = UiSkin.Label(this, "", 9, "edf1e6");
        Hint.MouseFilter = MouseFilterEnum.Ignore;
        Hint.HorizontalAlignment = HorizontalAlignment.Center;
        Hint.AddThemeColorOverride("font_shadow_color", new("12241d"));
        Hint.AddThemeConstantOverride("shadow_offset_y", 1);
        Hint.AddThemeConstantOverride("shadow_outline_size", 3);
        DebugPanel = new()
        {
            Visible = false,
            MouseFilter = MouseFilterEnum.Ignore
        };
        DebugPanel.AddThemeStyleboxOverride("panel", UiSkin.Box("07110dbb", "00000000", 0, 6, 0));
        AddChild(DebugPanel);
        _debug = new()
        {
            MouseFilter = MouseFilterEnum.Ignore
        };
        _debug.AddThemeFontOverride("font", new SystemFont { FontNames = new[] { "Consolas", "monospace" } });
        _debug.AddThemeFontSizeOverride("font_size", 12);
        DebugPanel.AddChild(_debug);
        BuildViewWindow();
        BuildSettingsWindow();
        LoadPreferences();
        Camera.ModeChanged += RefreshCamera;
        Windows.ModalChanged += BlockCamera;
        if (SettingsManager != null) SettingsManager.ModalChanged += BlockCamera;
        GetViewport().SizeChanged += LayoutHUD;
        RefreshCamera();
        SynchronizeBuild(Editor.Enabled);
        LayoutHUD();
    }
    private static void Toggle(GameWindow window)
    {
        if (window.Visible)
            window.Close();
        else
            window.Open();
    }
    private void BlockCamera(bool blocked) => Camera.InputBlocked = blocked;
    private void SynchronizeBuild(bool enabled) => BuildButton.SetPressedNoSignal(enabled);
    private void BuildViewWindow()
    {
        ViewWindow = Windows.Create("View options", WindowPlacement.TopRight, new Vector2(300, 260), new(0, 116));
        Contours = new()
        {
            Text = "Show terrain contours"
        };
        Contours.AddThemeFontSizeOverride("font_size", 14);
        ViewWindow.Body.AddChild(Contours);
        UiSkin.Label(ViewWindow.Body, "ELEVATION INTERVAL", 9, "c0cbbd");
        ContourInterval = new();
        foreach (int interval in Intervals)
            ContourInterval.AddItem($"{interval} metres", interval);
        ContourInterval.Select(1);
        UiSkin.Selector(ContourInterval);
        ViewWindow.Body.AddChild(ContourInterval);
        ContourLegend = UiSkin.Label(ViewWindow.Body, "", 11, "b5c3b1");
        ContourLegend.AutowrapMode = TextServer.AutowrapMode.Word;
        TrackAltitudes = new() { Text = "Show track altitudes", TooltipText = "Metres above sea level at nodes and segment midpoints (within 800 m)." };
        ViewWindow.Body.AddChild(TrackAltitudes);
        TrackAltitudes.Toggled += _ => ApplyView();
        Contours.Toggled += _ => ApplyView();
        ContourInterval.ItemSelected += _ => ApplyView();
    }
    private void ApplyView()
    {
        int interval = Intervals[ContourInterval.Selected];
        World.ShowContours(Contours.ButtonPressed);
        Editor.Renderer.AltitudeTags.SetAltitudesVisible(TrackAltitudes.ButtonPressed);
        World.SetContourInterval(interval);
        ContourLegend.Text = $"Bold contours every {interval * 5} m, measured from sea level. Trees are hidden while contours are shown.";
        SavePreferences();
    }
    private void BuildSettingsWindow()
    {
        SettingsWindow = (SettingsManager ?? Windows).Create("Settings", WindowPlacement.Center, new Vector2(440, 360), minimum: new(300, 240), modal: true);
        _settingsRoot = new();
        SettingsWindow.Body.AddChild(_settingsRoot);
        var gameplay = new Button { Text = "Gameplay  →", CustomMinimumSize = new(0, 58) };
        UiSkin.Button(gameplay);
        _settingsRoot.AddChild(gameplay);
        gameplay.Pressed += () => { _settingsRoot.Hide(); _gameplayRoot.Show(); SettingsWindow.RefreshFocus(); CameraMode.GrabFocus(); };
        _gameplayRoot = new()
        {
            Visible = false
        };
        _gameplayRoot.AddThemeConstantOverride("separation", 12);
        SettingsWindow.Body.AddChild(_gameplayRoot);
        var back = new Button { Text = "← Settings" };
        UiSkin.Button(back);
        _gameplayRoot.AddChild(back);
        back.Pressed += () => { _gameplayRoot.Hide(); _settingsRoot.Show(); SettingsWindow.RefreshFocus(); gameplay.GrabFocus(); };
        UiSkin.Label(_gameplayRoot, "Gameplay", 18, "e8eddf");
        UiSkin.Label(_gameplayRoot, "SAVED WORLD", 9, "c0cbbd");
        UseAiModelledVehicles = new CheckBox { Text = "Use AI modelled vehicles", ButtonPressed = AiVehiclesEnabled };
        _gameplayRoot.AddChild(UseAiModelledVehicles);
        UseAiModelledVehicles.Toggled += enabled => AiVehiclesChanged(enabled);
        var christmas = new CheckBox { Text = "Christmas world (saved with this world)", ButtonPressed = World.Generator.Settings.Christmas };
        _gameplayRoot.AddChild(christmas);
        christmas.Toggled += enabled => { if (GetTree().GetFirstNodeInGroup("winter_world") is WinterWorld winter) winter.SetEnabled(enabled); };
        var plantTree = new Button { Text = "Plant Christmas tree beside camera target" };
        UiSkin.Button(plantTree); _gameplayRoot.AddChild(plantTree);
        plantTree.Pressed += () => { if (GetTree().GetFirstNodeInGroup("winter_world") is WinterWorld winter) winter.PlantTree(); };
        var cycle = new CheckBox { Text = "Day / night cycle", ButtonPressed = true };
        _gameplayRoot.AddChild(cycle);
        cycle.Toggled += enabled => { if (GetTree().GetFirstNodeInGroup("winter_world") is WinterWorld winter) winter.State.DayNight = enabled; };
        SettingsWindow.Opened += () => {
            if (GetTree().GetFirstNodeInGroup("winter_world") is not WinterWorld winter) return;
            christmas.SetPressedNoSignal(winter.State.Enabled); cycle.SetPressedNoSignal(winter.State.DayNight);
        };
        UiSkin.Label(_gameplayRoot, "CAMERA MODE", 9, "c0cbbd");
        CameraMode = new();
        CameraMode.AddItem("Overlook (default)");
        CameraMode.AddItem("Free camera");
        CameraMode.AddItem("Walk (first person · P)");
        UiSkin.Selector(CameraMode);
        _gameplayRoot.AddChild(CameraMode);
        CameraMode.ItemSelected += index => { if (index == 2) Camera.SetWalkingMode(true); else Camera.SetFreeMode(index == 1); };
        BuildSoundMenu();
        BuildGraphicsMenu();
        UiSkin.Label(_gameplayRoot, "Overlook pans and orbits above the terrain. Free camera lets you fly. Walk explores the terrain at eye level.", 12, "b5c3b1").AutowrapMode = TextServer.AutowrapMode.Word;
        UiSkin.Label(_gameplayRoot, "C switches overlook/free camera. P toggles walking and returns to your previous camera.", 11, "b5c3b1").AutowrapMode = TextServer.AutowrapMode.Word;
    }
    public void OpenSettings()
    {
        Editor.Cancel();
        _settingsRoot.Show();
        _gameplayRoot.Hide();
        _soundRoot.Hide();
        _graphicsRoot.Hide();
        SettingsWindow.Open();
    }
    public void OpenSoundSettings()
    {
        OpenSettings();
        _settingsRoot.Hide();
        _soundRoot.Show();
        MasterVolume.SetValueNoSignal(SoundSettings.MasterVolume * 100);
        EngineVolume.SetValueNoSignal(SoundSettings.Engines * 100);
        WheelVolume.SetValueNoSignal(SoundSettings.Wheels * 100);
        CurveVolume.SetValueNoSignal(SoundSettings.Curves * 100);
        MuteSound.SetPressedNoSignal(SoundSettings.Muted);
        // Refresh the percentage labels along with externally changed preferences.
        foreach (var (slider, label) in _volumeLabels) label.Text = $"{slider.Value:0}%";
        SettingsWindow.RefreshFocus();
        MasterVolume.GrabFocus();
    }
    private void BuildSoundMenu()
    {
        var sound = new Button { Text = "Sound →", CustomMinimumSize = new(0, 58) };
        UiSkin.Button(sound);
        _settingsRoot.AddChild(sound);
        sound.Pressed += OpenSoundSettings;
        _soundRoot = new() { Visible = false };
        _soundRoot.AddThemeConstantOverride("separation", 9);
        SettingsWindow.Body.AddChild(_soundRoot);
        var back = new Button { Text = "← Settings" };
        UiSkin.Button(back);
        _soundRoot.AddChild(back);
        back.Pressed += () => { _soundRoot.Hide(); _settingsRoot.Show(); SettingsWindow.RefreshFocus(); sound.GrabFocus(); };
        UiSkin.Label(_soundRoot, "Sound", 18, "e8eddf");
        HSlider Volume(string name, float initial, Action<float> apply)
        {
            var row = new HBoxContainer();
            _soundRoot.AddChild(row);
            UiSkin.Label(row, name, 12, "e8eddf").CustomMinimumSize = new(120, 24);
            var percentage = UiSkin.Label(row, $"{initial * 100:0}%", 12, "b5c3b1");
            percentage.CustomMinimumSize = new(34, 24);
            percentage.HorizontalAlignment = HorizontalAlignment.Right;
            var slider = new HSlider { Scrollable = false, MinValue = 0, MaxValue = 100, Step = 1, Value = initial * 100, CustomMinimumSize = new(60, 24), SizeFlagsHorizontal = SizeFlags.ExpandFill, TooltipText = name };
            row.AddChild(slider);
            row.MoveChild(slider, 1);
            _volumeLabels.Add(slider, percentage);
            slider.ValueChanged += value => { percentage.Text = $"{value:0}%"; apply((float)value / 100); SoundSettings.Save(); };
            return slider;
        }
        MasterVolume = Volume("Master volume", SoundSettings.MasterVolume, value => SoundSettings.MasterVolume = value);
        EngineVolume = Volume("Locomotive engines", SoundSettings.Engines, value => SoundSettings.Engines = value);
        WheelVolume = Volume("Wheels", SoundSettings.Wheels, value => SoundSettings.Wheels = value);
        CurveVolume = Volume("Curve whine", SoundSettings.Curves, value => SoundSettings.Curves = value);
        MuteSound = new CheckBox { Text = "Mute all sounds", ButtonPressed = SoundSettings.Muted };
        _soundRoot.AddChild(MuteSound);
        MuteSound.Toggled += muted => { SoundSettings.Muted = muted; SoundSettings.Save(); };
    }
    private void RefreshCamera()
    {
        _topLabels[CameraButton] = Camera.WalkingMode ? "Walking · P" : Camera.FreeMode ? "Free camera · C" : "Overlook · C";
        CameraMode.Select(Camera.WalkingMode ? 2 : Camera.FreeMode ? 1 : 0);
        Hint.Text = Camera.WalkingMode ? "WASD: walk · Mouse: look · Shift: faster · Esc: release mouse · Click world: resume · P: previous camera"
            : (Camera.FreeMode ? "WASD: move · Right drag: look · Q / E: down / up · Shift: faster · C: overlook · F3: debug" : "WASD: pan · Right drag: pan · Middle drag: orbit / tilt · Scroll: zoom · Shift: faster · C: free camera · F3: debug") + " · P: walk";
        SavePreferences();
        LayoutHUD();
    }
    public void LayoutHUD()
    {
        var viewport = GetViewportRect().Size;
        bool compact = viewport.X <= 700;
        foreach (var (button, text) in new[] { (VehiclesButton, "Vehicles"), (TrainsButton, "Trains") })
        {
            button.Text = viewport.X < 460 ? "" : text;
            button.IconAlignment = viewport.X < 460 ? HorizontalAlignment.Center : HorizontalAlignment.Left;
            if (viewport.X < 460 && !button.Disabled)
                button.TooltipText = text;
        }
        ActionBar.Size = ActionBar.GetCombinedMinimumSize();
        ActionBar.Position = new((viewport.X - ActionBar.Size.X) / 2, viewport.Y - (compact ? 65 : 46) - ActionBar.Size.Y);
        _brand.Position = new(viewport.X * .03f, 22);
        foreach (var (button, text) in _topLabels)
        {
            button.Text = compact ? "" : text;
            button.IconAlignment = compact ? HorizontalAlignment.Center : HorizontalAlignment.Left;
            button.TooltipText = text;
        }
        _top.Size = _top.GetCombinedMinimumSize();
        _top.Position = new(Math.Max(12, viewport.X - viewport.X * .03f - _top.Size.X), 85);
        Hint.Position = new(12, viewport.Y - 35);
        Hint.Size = new(Math.Max(0, viewport.X - 24), 18);
        Hint.ClipText = true;
        DebugPanel.Position = new(compact ? 12 : viewport.X * .03f, compact ? 132 : 80);
        DebugPanel.Size = DebugPanel.GetCombinedMinimumSize();
    }
    public override void _Process(double delta)
    {
        if (!DebugPanel.Visible)
            return;
        _debugElapsed += delta;
        if (_debugElapsed < .25)
            return;
        _debugElapsed = 0;
        var p = Camera.WorldPosition;
        _debug.Text = $"TRANSPORT SANDBOX · DEBUG · F3 TO HIDE\n{(Camera.WalkingMode ? "WALKING" : Camera.FreeMode ? "FREE CAMERA" : "OVERLOOK CAMERA")}\nSeed: {World.Generator.SeedText}\nX {p.X:F1}  Y {p.Y:F1}  Z {p.Z:F1}\nChunks: {World.Chunks.Count} / {World.Wanted.Count}\nTerrain workers: {World.WorkerLimit}   FPS: {Engine.GetFramesPerSecond()}";
    }
    public override void _UnhandledInput(InputEvent input)
    {
        if (input is InputEventKey { Pressed: true, Echo: false, Keycode: Key.F3 } && GetViewport().GuiGetFocusOwner() is not LineEdit && !Windows.HasModal)
        {
            DebugPanel.Visible = !DebugPanel.Visible;
            _debugElapsed = 1;
            _Process(0);
            GetViewport().SetInputAsHandled();
        }
    }
    private void LoadPreferences()
    {
        using var file = new ConfigFile();
        if (file.Load(PreferencesFile) == Error.Ok)
        {
            Contours.SetPressedNoSignal(file.GetValue("view", "contours", false).AsBool());
            TrackAltitudes.SetPressedNoSignal(file.GetValue("view", "track_altitudes", false).AsBool());
            int index = Array.IndexOf(Intervals, file.GetValue("view", "interval", 10).AsInt32());
            ContourInterval.Select(index >= 0 ? index : 1);
            Camera.SetFreeMode(file.GetValue("camera", "free", false).AsBool());
        }
        ApplyView();
    }
    private void SavePreferences()
    {
        using var file = new ConfigFile();
        file.SetValue("view", "contours", Contours.ButtonPressed);
        file.SetValue("view", "track_altitudes", TrackAltitudes.ButtonPressed);
        file.SetValue("view", "interval", Intervals[ContourInterval.Selected]);
        file.SetValue("camera", "free", Camera.FreeMode);
        file.Save(PreferencesFile);
    }
    public override void _ExitTree()
    {
        Camera.ModeChanged -= RefreshCamera;
        Editor.EnabledChanged -= SynchronizeBuild;
        Windows.ModalChanged -= BlockCamera;
        if (SettingsManager != null) SettingsManager.ModalChanged -= BlockCamera;
        GetViewport().SizeChanged -= LayoutHUD;
    }
}
