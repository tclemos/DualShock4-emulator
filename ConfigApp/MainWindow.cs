using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
using IOPath = System.IO.Path;

namespace DS4EmulatorConfig
{
    public class MainWindow : Window
    {
        private const string KM = "KeyboardMouse";
        private const string AppSection = "ConfigApp";

        private readonly string _dir;
        private readonly string _cfgPath;
        private readonly string _profilesDir;
        private IniDocument _cfg;
        private readonly EngineHost _engine;
        private readonly DispatcherTimer _saveTimer;
        private readonly DispatcherTimer _noteTimer;

        private readonly StringBuilder _log = new StringBuilder();
        private TextBox _logBox;
        private string _activeProfile;
        private string _selectedProfile;
        private string _page = "dashboard";
        private bool _navigating;

        private readonly ContentControl _content = new ContentControl();
        private readonly TextBlock _saveNote = new TextBlock();
        private readonly Ellipse _statusDot = new Ellipse { Width = 10, Height = 10 };
        private readonly TextBlock _statusText = new TextBlock { FontWeight = FontWeights.SemiBold };
        private readonly TextBlock _statusProfile = new TextBlock { FontSize = 12 };
        private readonly Button _sideStartStop = new Button { Margin = new Thickness(0, 10, 0, 0) };
        private readonly Dictionary<string, RadioButton> _nav = new Dictionary<string, RadioButton>();

        public MainWindow()
        {
            _dir = AppDomain.CurrentDomain.BaseDirectory.TrimEnd('\\', '/');
            _cfgPath = IOPath.Combine(_dir, "Config.ini");
            _profilesDir = IOPath.Combine(_dir, "Profiles");
            Directory.CreateDirectory(_profilesDir);
            _cfg = new IniDocument(_cfgPath);

            Title = "DS4 Emulator v" + AppVersion;
            Width = 1100; Height = 800; MinWidth = 700; MinHeight = 560;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            Background = R("Bg");
            FontFamily = new FontFamily("Segoe UI");
            TextOptions.SetTextFormattingMode(this, TextFormattingMode.Display);
            try { Icon = System.Windows.Media.Imaging.BitmapFrame.Create(new Uri("pack://application:,,,/DS4Emulator;component/Icon.ico")); } catch { }

            _saveTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(500) };
            _saveTimer.Tick += (s, e) => { _saveTimer.Stop(); SaveConfigNow(); };
            _noteTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2.5) };
            _noteTimer.Tick += (s, e) => { _noteTimer.Stop(); _saveNote.Text = ""; };

            _engine = new EngineHost(_dir);
            _engine.Output += line => Dispatcher.BeginInvoke(new Action(() => OnEngineLine(line)));
            _engine.Exited += () => Dispatcher.BeginInvoke(new Action(UpdateStatus));

            Content = BuildShell();
            _sideStartStop.Click += (s, e) => ToggleEngine();
            SourceInitialized += (s, e) => UseDarkTitleBar();
            Loaded += (s, e) =>
            {
                Navigate("dashboard");
                if (_cfg.Get(AppSection, "AutoStart", "1") != "0") StartEngine();
                UpdateStatus();
            };
            Closing += (s, e) => { FlushSave(); FlushProfileSave(); _engine.Dispose(); };
        }

        // ───────────────────────────── shell ─────────────────────────────

        private static string AppVersion
        {
            get { var v = System.Reflection.Assembly.GetExecutingAssembly().GetName().Version; return v.Major + "." + v.Minor + "." + v.Build; }
        }

        private Brush R(string key) => (Brush)Application.Current.FindResource(key);
        private Style S(string key) => (Style)Application.Current.FindResource(key);

        private UIElement BuildShell()
        {
            var root = new Grid();
            root.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(200) });
            root.ColumnDefinitions.Add(new ColumnDefinition());

            var side = new DockPanel { Background = R("Sidebar") };
            var sideBorder = new Border { BorderBrush = R("Border"), BorderThickness = new Thickness(0, 0, 1, 0), Child = side };
            root.Children.Add(sideBorder);

            var brand = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(20, 22, 20, 18) };
            brand.Children.Add(new Border
            {
                Width = 34, Height = 34, CornerRadius = new CornerRadius(9), Background = R("Accent"),
                Child = new TextBlock { Text = "DS4", FontSize = 11, FontWeight = FontWeights.Bold, Foreground = Brushes.White, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center }
            });
            brand.Children.Add(new StackPanel
            {
                Margin = new Thickness(10, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center,
                Children = { new TextBlock { Text = "DS4 Emulator", FontSize = 15, FontWeight = FontWeights.SemiBold },
                             new TextBlock { Text = "v" + AppVersion, FontSize = 11, Foreground = R("Muted") } }
            });
            DockPanel.SetDock(brand, Dock.Top);
            side.Children.Add(brand);

            // status card at the bottom of the sidebar
            var status = new Border
            {
                Margin = new Thickness(12), Padding = new Thickness(14), CornerRadius = new CornerRadius(10),
                Background = R("Card"), BorderBrush = R("Border"), BorderThickness = new Thickness(1)
            };
            var st = new StackPanel();
            var row = new StackPanel { Orientation = Orientation.Horizontal };
            _statusDot.Margin = new Thickness(0, 0, 8, 0);
            _statusDot.VerticalAlignment = VerticalAlignment.Center;
            row.Children.Add(_statusDot);
            row.Children.Add(_statusText);
            st.Children.Add(row);
            _statusProfile.Foreground = R("Muted");
            _statusProfile.Margin = new Thickness(0, 4, 0, 0);
            _statusProfile.TextTrimming = TextTrimming.CharacterEllipsis;
            st.Children.Add(_statusProfile);
            st.Children.Add(_sideStartStop);
            status.Child = st;
            DockPanel.SetDock(status, Dock.Bottom);
            side.Children.Add(status);

            var nav = new StackPanel();
            nav.Children.Add(Section("JOGAR"));
            nav.Children.Add(NavItem("dashboard", "⌂   Painel"));
            nav.Children.Add(NavItem("mapping", "◎   Mapeamento"));
            nav.Children.Add(Section("CONFIGURAR"));
            nav.Children.Add(NavItem("settings", "⌨   Teclado e mouse"));
            nav.Children.Add(NavItem("profiles", "▤   Perfis"));
            nav.Children.Add(NavItem("mechanic", "✦   Modo mecânica"));
            nav.Children.Add(Section("SISTEMA"));
            nav.Children.Add(NavItem("logs", "≡   Logs"));
            side.Children.Add(nav);

            var main = new Grid();
            Grid.SetColumn(main, 1);
            main.Children.Add(_content);
            _saveNote.HorizontalAlignment = HorizontalAlignment.Right;
            _saveNote.VerticalAlignment = VerticalAlignment.Bottom;
            _saveNote.Margin = new Thickness(0, 0, 40, 8);
            _saveNote.Foreground = R("Good");
            _saveNote.FontSize = 12;
            _saveNote.IsHitTestVisible = false;
            main.Children.Add(_saveNote);
            root.Children.Add(main);
            return root;
        }

        private UIElement Section(string text) => new TextBlock
        {
            Text = text, FontSize = 10.5, FontWeight = FontWeights.SemiBold, Foreground = R("Accent"),
            Margin = new Thickness(22, 16, 0, 6)
        };

        private UIElement NavItem(string key, string text)
        {
            var rb = new RadioButton { Content = text, GroupName = "nav", Style = S("Nav") };
            rb.Checked += (s, e) => { if (!_navigating) Navigate(key); };
            _nav[key] = rb;
            return rb;
        }

        private void Navigate(string page)
        {
            FlushSave();
            FlushProfileSave();
            _cfg = new IniDocument(_cfgPath);
            _page = page;
            _navigating = true;
            if (_nav.TryGetValue(page, out var rb) && rb.IsChecked != true) rb.IsChecked = true;
            _navigating = false;
            _logBox = null;
            UIElement body;
            switch (page)
            {
                case "mapping": body = BuildMapping(); break;
                case "settings": body = BuildSettings(); break;
                case "mechanic": body = BuildMechanic(); break;
                case "profiles": body = BuildProfiles(); break;
                case "logs": body = BuildLogs(); break;
                default: body = BuildDashboard(); break;
            }
            _content.Content = body;
        }

        private void Refresh() => Navigate(_page);

        private void UseDarkTitleBar()
        {
            try
            {
                var hwnd = new WindowInteropHelper(this).Handle;
                int on = 1;
                if (DwmSetWindowAttribute(hwnd, 20, ref on, 4) != 0) DwmSetWindowAttribute(hwnd, 19, ref on, 4);
            }
            catch { }
        }

        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);

        // ───────────────────────────── helpers ─────────────────────────────

        private FrameworkElement Page(string title, string subtitle, UIElement body, UIElement actions = null, bool scroll = true)
        {
            var dp = new DockPanel { Margin = new Thickness(24, 20, 24, 20) };
            var header = new DockPanel { Margin = new Thickness(0, 0, 0, 18) };
            if (actions != null) { DockPanel.SetDock(actions, Dock.Right); header.Children.Add(actions); }
            header.Children.Add(new StackPanel
            {
                Children = { new TextBlock { Text = title, FontSize = 26, FontWeight = FontWeights.SemiBold },
                             new TextBlock { Text = subtitle, Foreground = R("Muted"), Margin = new Thickness(0, 4, 0, 0), TextWrapping = TextWrapping.Wrap } }
            });
            DockPanel.SetDock(header, Dock.Top);
            dp.Children.Add(header);
            dp.Children.Add(scroll ? (UIElement)new ScrollViewer { Content = body, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Padding = new Thickness(0, 0, 8, 0) } : body);
            return dp;
        }

        private Border Card(UIElement child, string title = null, double bottom = 14)
        {
            UIElement inner = child;
            if (title != null)
            {
                var sp = new StackPanel();
                sp.Children.Add(new TextBlock { Text = title, FontSize = 14, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 12) });
                sp.Children.Add(child);
                inner = sp;
            }
            return new Border
            {
                Background = R("Card"), BorderBrush = R("Border"), BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(10), Padding = new Thickness(18), Margin = new Thickness(0, 0, 0, bottom), Child = inner
            };
        }

        private Border Badge(string text, Brush fg, Brush bg) => new Border
        {
            Background = bg, CornerRadius = new CornerRadius(4), Padding = new Thickness(7, 2, 7, 2), Margin = new Thickness(6, 0, 0, 0),
            VerticalAlignment = VerticalAlignment.Center,
            Child = new TextBlock { Text = text, FontSize = 11, Foreground = fg, FontWeight = FontWeights.SemiBold }
        };

        private Border KeyChip(string name) => new Border
        {
            Background = R("Input"), BorderBrush = R("Border"), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(4),
            Padding = new Thickness(6, 1, 6, 1), Margin = new Thickness(0, 0, 4, 0), VerticalAlignment = VerticalAlignment.Center,
            Child = new TextBlock { Text = KeyNames.Display(name), FontSize = 11.5, FontFamily = new FontFamily("Consolas") }
        };

        private Button Btn(string text, RoutedEventHandler onClick, string style = null)
        {
            var b = new Button { Content = text, Margin = new Thickness(8, 0, 0, 0) };
            if (style != null) b.Style = S(style);
            b.Click += onClick;
            return b;
        }

        private string Capture(string action)
        {
            var w = new KeyCaptureWindow(this, action);
            return w.ShowDialog() == true ? w.Result : null;
        }

        private void ShowNote(string text)
        {
            _saveNote.Text = text;
            _noteTimer.Stop();
            _noteTimer.Start();
        }

        private void QueueSave() { _saveTimer.Stop(); _saveTimer.Start(); }

        private void FlushSave() { if (_saveTimer.IsEnabled) { _saveTimer.Stop(); SaveConfigNow(); } }

        private void SaveConfigNow()
        {
            try
            {
                _cfg.Save();
                ShowNote(_engine.IsRunning ? "✓ Salvo e aplicado" : "✓ Salvo");
            }
            catch (Exception ex) { MessageBox.Show(this, "Não foi possível salvar o Config.ini:\n" + ex.Message, "Erro"); }
        }

        // ───────────────────────────── profiles (files) ─────────────────────────────

        private List<string> ProfileFiles()
        {
            var list = Directory.Exists(_profilesDir)
                ? Directory.GetFiles(_profilesDir, "*.ini").Select(IOPath.GetFileName).ToList()
                : new List<string>();
            list.Sort((a, b) =>
            {
                bool da = a.Equals("Default.ini", StringComparison.OrdinalIgnoreCase), db = b.Equals("Default.ini", StringComparison.OrdinalIgnoreCase);
                if (da != db) return da ? -1 : 1;
                return string.Compare(a, b, StringComparison.OrdinalIgnoreCase);
            });
            return list;
        }

        private static string DisplayName(string file) => file.EndsWith(".ini", StringComparison.OrdinalIgnoreCase) ? file.Substring(0, file.Length - 4) : file;

        private string DefaultProfile => _cfg.Get(KM, "DefaultProfile", "Default.ini");

        private bool IsActiveProfile(string file) => _engine.IsRunning && _activeProfile != null &&
            string.Equals(_activeProfile, DisplayName(file), StringComparison.OrdinalIgnoreCase);

        private string EnsureSelectedProfile()
        {
            var files = ProfileFiles();
            if (_selectedProfile != null && files.Any(f => f.Equals(_selectedProfile, StringComparison.OrdinalIgnoreCase))) return _selectedProfile;
            _selectedProfile = files.FirstOrDefault(f => _activeProfile != null && DisplayName(f).Equals(_activeProfile, StringComparison.OrdinalIgnoreCase))
                               ?? files.FirstOrDefault(f => f.Equals(DefaultProfile, StringComparison.OrdinalIgnoreCase))
                               ?? files.FirstOrDefault();
            return _selectedProfile;
        }

        private bool InCycle(string file) => OpenProfile(file).Get("Profile", "Cycle", "1") != "0";

        private IniDocument OpenProfile(string file) => new IniDocument(IOPath.Combine(_profilesDir, file));

        private int MappedCount(string file)
        {
            var doc = OpenProfile(file);
            return Schema.BindingGroups.SelectMany(g => g.Items).Count(b => !IsNone(doc.Get("Keys", b.Key, "NONE")));
        }

        private static bool IsNone(string v) => string.IsNullOrWhiteSpace(v) || v.Equals("NONE", StringComparison.OrdinalIgnoreCase);

        private static bool ValidProfileName(string name) =>
            !string.IsNullOrWhiteSpace(name) && name.IndexOfAny(IOPath.GetInvalidFileNameChars()) < 0 && !name.StartsWith(".");

        private string AskNewName(string title, string initial)
        {
            while (true)
            {
                var d = new InputDialog(this, title, "Nome do perfil:", initial);
                if (d.ShowDialog() != true) return null;
                string name = d.Value;
                if (name.EndsWith(".ini", StringComparison.OrdinalIgnoreCase)) name = name.Substring(0, name.Length - 4);
                if (!ValidProfileName(name)) { MessageBox.Show(this, "Nome inválido.", title); initial = name; continue; }
                if (File.Exists(IOPath.Combine(_profilesDir, name + ".ini"))) { MessageBox.Show(this, "Já existe um perfil com esse nome.", title); initial = name; continue; }
                return name + ".ini";
            }
        }

        private void NewProfile()
        {
            string file = AskNewName("Novo perfil", "Novo perfil");
            if (file == null) return;
            var sb = new StringBuilder("[Keys]\r\n");
            foreach (var g in Schema.BindingGroups)
                foreach (var b in g.Items) sb.Append(b.Key).Append("=NONE\r\n");
            File.WriteAllText(IOPath.Combine(_profilesDir, file), sb.ToString(), new UTF8Encoding(false));
            _selectedProfile = file;
            Refresh();
        }

        private void DuplicateProfile(string file)
        {
            string target = AskNewName("Duplicar perfil", DisplayName(file) + " (cópia)");
            if (target == null) return;
            File.Copy(IOPath.Combine(_profilesDir, file), IOPath.Combine(_profilesDir, target));
            _selectedProfile = target;
            Refresh();
        }

        private void RenameProfile(string file)
        {
            string target = AskNewName("Renomear perfil", DisplayName(file));
            if (target == null) return;
            File.Move(IOPath.Combine(_profilesDir, file), IOPath.Combine(_profilesDir, target));
            if (DefaultProfile.Equals(file, StringComparison.OrdinalIgnoreCase)) { _cfg.Set(KM, "DefaultProfile", target); SaveConfigNow(); }
            _selectedProfile = target;
            Refresh();
        }

        private void DeleteProfile(string file)
        {
            var files = ProfileFiles();
            if (files.Count <= 1) { MessageBox.Show(this, "Não dá para excluir o único perfil.", "Excluir perfil"); return; }
            if (MessageBox.Show(this, "Excluir o perfil \"" + DisplayName(file) + "\"? O arquivo será apagado.", "Excluir perfil",
                    MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes) return;
            File.Delete(IOPath.Combine(_profilesDir, file));
            if (DefaultProfile.Equals(file, StringComparison.OrdinalIgnoreCase))
            {
                _cfg.Set(KM, "DefaultProfile", ProfileFiles().First());
                SaveConfigNow();
            }
            _selectedProfile = null;
            Refresh();
        }

        private void SetDefaultProfile(string file)
        {
            _cfg.Set(KM, "DefaultProfile", file);
            SaveConfigNow();
            Refresh();
        }

        // ───────────────────────────── engine ─────────────────────────────

        private void StartEngine()
        {
            try { _engine.Start(); }
            catch (Exception ex) { MessageBox.Show(this, "Não foi possível iniciar o emulador:\n" + ex.Message, "Erro"); }
            UpdateStatus();
        }

        private void ToggleEngine()
        {
            if (_engine.IsRunning) { _engine.Stop(); _activeProfile = null; }
            else StartEngine();
            UpdateStatus();
        }

        private void UpdateStatus()
        {
            bool on = _engine.IsRunning;
            if (!on) _activeProfile = null;
            _statusDot.Fill = on ? R("Good") : R("Muted");
            _statusText.Text = on ? "Emulador ativo" : "Emulador parado";
            _statusProfile.Text = on ? "Perfil: " + (_activeProfile ?? "…") : "Clique em Iniciar para jogar";
            _sideStartStop.Content = on ? "Parar" : "Iniciar";
            _sideStartStop.Style = on ? S("DangerBtn") : S("Primary");
            if (_page == "dashboard" && _content.Content != null) _content.Content = BuildDashboard();
        }

        private void OnEngineLine(string line)
        {
            int ff = line.LastIndexOf('\f');
            if (ff >= 0) { _log.Clear(); line = line.Substring(ff + 1); if (_logBox != null) _logBox.Clear(); }
            const string marker = "Active profile:";
            int m = line.IndexOf(marker, StringComparison.Ordinal);
            if (m >= 0)
            {
                _activeProfile = line.Substring(m + marker.Length).Trim();
                UpdateStatus();
            }
            if (_log.Length > 200000) _log.Remove(0, 100000);
            _log.AppendLine(line);
            if (_logBox != null) { _logBox.AppendText(line + Environment.NewLine); _logBox.ScrollToEnd(); }
        }

        // ───────────────────────────── dashboard ─────────────────────────────

        private UIElement BuildDashboard()
        {
            bool on = _engine.IsRunning;
            var body = new StackPanel();

            // engine card
            var eng = new Grid();
            eng.ColumnDefinitions.Add(new ColumnDefinition());
            eng.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var left = new StackPanel();
            var head = new StackPanel { Orientation = Orientation.Horizontal };
            head.Children.Add(new TextBlock { Text = "Emular um controle", FontSize = 16, FontWeight = FontWeights.SemiBold });
            head.Children.Add(on ? Badge("Ativo", R("Good"), R("GoodSoft")) : Badge("Parado", R("Muted"), R("Input")));
            left.Children.Add(head);
            string win = _cfg.Get(KM, "ActivateOnlyInWindow", "PlayStation Plus");
            bool any = _cfg.Get(KM, "ActivateInAnyWindow", "0") != "0";
            left.Children.Add(new TextBlock
            {
                Text = any ? "Teclado e mouse viram um DualShock 4 em qualquer janela."
                           : "Teclado e mouse viram um DualShock 4 enquanto a janela \"" + win + "\" estiver em foco.",
                Foreground = R("Muted"), Margin = new Thickness(0, 6, 0, 0), TextWrapping = TextWrapping.Wrap
            });
            var auto = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 14, 0, 0) };
            var autoSw = new CheckBox { Style = S("Switch"), IsChecked = _cfg.Get(AppSection, "AutoStart", "1") != "0", VerticalAlignment = VerticalAlignment.Center };
            autoSw.Checked += (s, e) => { _cfg.Set(AppSection, "AutoStart", "1"); QueueSave(); };
            autoSw.Unchecked += (s, e) => { _cfg.Set(AppSection, "AutoStart", "0"); QueueSave(); };
            auto.Children.Add(autoSw);
            auto.Children.Add(new TextBlock { Text = "Iniciar o emulador ao abrir este app", Margin = new Thickness(10, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center });
            left.Children.Add(auto);
            eng.Children.Add(left);
            var big = new Button { Content = on ? "Parar" : "Iniciar", Style = on ? S("DangerBtn") : S("Primary"), FontSize = 15, Padding = new Thickness(28, 10, 28, 10), VerticalAlignment = VerticalAlignment.Center };
            big.Click += (s, e) => ToggleEngine();
            Grid.SetColumn(big, 1);
            eng.Children.Add(big);
            body.Children.Add(Card(eng));

            // profiles row
            string next = _cfg.Get(KM, "NextProfileKey", "NONE"), prev = _cfg.Get(KM, "PrevProfileKey", "NONE");
            var profHead = new DockPanel { Margin = new Thickness(0, 0, 0, 12) };
            var keysHint = new StackPanel { Orientation = Orientation.Horizontal };
            if (!IsNone(prev) || !IsNone(next))
            {
                keysHint.Children.Add(new TextBlock { Text = "Trocar:", Foreground = R("Muted"), FontSize = 12, Margin = new Thickness(0, 0, 6, 0), VerticalAlignment = VerticalAlignment.Center });
                if (!IsNone(prev)) keysHint.Children.Add(KeyChip(prev));
                if (!IsNone(next)) keysHint.Children.Add(KeyChip(next));
            }
            DockPanel.SetDock(keysHint, Dock.Right);
            profHead.Children.Add(keysHint);
            profHead.Children.Add(new TextBlock { Text = "Perfil de controle", FontSize = 14, FontWeight = FontWeights.SemiBold });
            var cards = new WrapPanel();
            foreach (var f in ProfileFiles()) cards.Children.Add(ProfileCard(f, compact: true));
            body.Children.Add(Card(new StackPanel { Children = { profHead, cards } }));

            // hotkeys
            string stopKey = _cfg.Get(KM, "StopCenteringKey", "C");
            var hk = new Grid();
            hk.ColumnDefinitions.Add(new ColumnDefinition());
            hk.ColumnDefinitions.Add(new ColumnDefinition());
            var items = new List<(string, string)>
            {
                ("Alt + " + KeyNames.Display(stopKey), "Prender / soltar o cursor (câmera)"),
                ("Alt + ↑ / ↓", "Perfil anterior / próximo"),
                (KeyNames.Display(_cfg.Get("MechanicMode", "HoldKey", "MOUSE-SIDE1-BTN")) + " (segurar)", "Modo mecânica (ligação direta, Slim Jim)"),
                ("Alt + F2", "Esconder o cursor"),
                ("Alt + F3", "Ativar em qualquer janela"),
                ("Alt + F10", "Tela cheia da janela do jogo"),
                ("Alt + Esc", "Encerrar o emulador"),
            };
            for (int i = 0; i < items.Count; i++)
            {
                if (i % 2 == 0) hk.RowDefinitions.Add(new RowDefinition());
                var r = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 4, 0, 4) };
                r.Children.Add(new Border
                {
                    MinWidth = 96, Background = R("Input"), CornerRadius = new CornerRadius(4), Padding = new Thickness(8, 2, 8, 2),
                    Child = new TextBlock { Text = items[i].Item1, FontFamily = new FontFamily("Consolas"), FontSize = 12 }
                });
                r.Children.Add(new TextBlock { Text = items[i].Item2, Foreground = R("Muted"), Margin = new Thickness(10, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center });
                Grid.SetRow(r, i / 2); Grid.SetColumn(r, i % 2);
                hk.Children.Add(r);
            }
            body.Children.Add(Card(hk, "Atalhos durante o jogo"));

            return Page("Painel", "Jogue no PS5 pelo chiaki-ng usando teclado e mouse.", body);
        }

        private Border ProfileCard(string file, bool compact)
        {
            bool selected = !compact && file.Equals(_selectedProfile, StringComparison.OrdinalIgnoreCase);
            bool active = IsActiveProfile(file);
            bool isDefault = file.Equals(DefaultProfile, StringComparison.OrdinalIgnoreCase);
            var sp = new StackPanel();
            var top = new DockPanel();
            var badges = new StackPanel { Orientation = Orientation.Horizontal };
            if (active) badges.Children.Add(Badge("Ativo", R("Good"), R("GoodSoft")));
            if (isDefault) badges.Children.Add(Badge("★ Inicial", R("Warn"), R("Input")));
            if (!InCycle(file)) badges.Children.Add(Badge("Fora do ciclo", R("Muted"), R("Card")));
            DockPanel.SetDock(badges, Dock.Right);
            top.Children.Add(badges);
            top.Children.Add(new TextBlock { Text = DisplayName(file), FontSize = 14, FontWeight = FontWeights.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center });
            sp.Children.Add(top);
            sp.Children.Add(new TextBlock { Text = MappedCount(file) + " botões mapeados", Foreground = R("Muted"), FontSize = 12, Margin = new Thickness(0, 6, 0, 0) });

            var card = new Border
            {
                Background = selected || active && compact ? R("AccentSoft") : R("Input"),
                BorderBrush = selected || active && compact ? R("Accent") : R("Border"),
                BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(8), Padding = new Thickness(14, 12, 14, 12),
                Margin = new Thickness(0, 0, 10, 10), Cursor = Cursors.Hand, Child = sp, Width = 220
            };
            card.MouseLeftButtonDown += (s, e) =>
            {
                _selectedProfile = file;
                e.Handled = true;
                if (compact || e.ClickCount > 1) Navigate("mapping");
                else Dispatcher.BeginInvoke(new Action(Refresh));
            };
            return card;
        }

        // ───────────────────────────── mapping ─────────────────────────────

        private class Spot
        {
            public string Key, Label; public double CX, CY, AX, AY;
            public Spot(string key, string label, double cx, double cy, double ax, double ay) { Key = key; Label = label; CX = cx; CY = cy; AX = ax; AY = ay; }
        }

        private const double OX = 225, OY = 120, CW = 160, CH = 42;

        private static readonly Spot[] Spots =
        {
            new Spot("L2", "L2", 10, 8, 160, 42), new Spot("L1", "L1", 10, 58, 132, 62),
            new Spot("SHARE", "Share / Create", 10, 108, 205, 88),
            new Spot("DPAD-UP", "D-pad ↑", 10, 158, 125, 106), new Spot("DPAD-LEFT", "D-pad ←", 10, 208, 100, 130),
            new Spot("DPAD-RIGHT", "D-pad →", 10, 258, 150, 130), new Spot("DPAD-DOWN", "D-pad ↓", 10, 308, 125, 154),
            new Spot("LEFT-STICK-UP", "Analógico esq. ↑", 10, 380, 225, 168), new Spot("LEFT-STICK-DOWN", "Analógico esq. ↓", 10, 430, 225, 222),
            new Spot("LEFT-STICK-LEFT", "Analógico esq. ←", 10, 480, 198, 195), new Spot("LEFT-STICK-RIGHT", "Analógico esq. →", 10, 530, 252, 195),
            new Spot("R2", "R2", 880, 8, 440, 42), new Spot("R1", "R1", 880, 58, 468, 62),
            new Spot("OPTIONS", "Options", 880, 108, 395, 88),
            new Spot("TRIANGLE", "△ Triângulo", 880, 158, 475, 106), new Spot("SQUARE", "□ Quadrado", 880, 208, 450, 130),
            new Spot("CIRCLE", "○ Círculo", 880, 258, 500, 130), new Spot("CROSS", "✕ Xis", 880, 308, 475, 154),
            new Spot("TOUCHPAD", "Touchpad (clique)", 445, 8, 300, 100),
            new Spot("L3", "L3", 265, 548, 225, 195), new Spot("PS", "PS", 445, 548, 300, 205), new Spot("R3", "R3", 625, 548, 375, 195),
        };

        private UIElement BuildMapping()
        {
            string file = EnsureSelectedProfile();
            var body = new StackPanel();
            if (file == null)
            {
                body.Children.Add(Card(new TextBlock { Text = "Nenhum perfil encontrado na pasta Profiles. Crie um em Perfis.", Foreground = R("Muted") }));
                return Page("Mapeamento", "", body);
            }
            var doc = OpenProfile(file);

            // profile pills
            var pills = new WrapPanel { Margin = new Thickness(0, 0, 0, 14) };
            foreach (var f in ProfileFiles())
            {
                bool sel = f.Equals(file, StringComparison.OrdinalIgnoreCase);
                var b = new Button { Content = DisplayName(f) + (IsActiveProfile(f) ? "  ●" : ""), Margin = new Thickness(0, 0, 8, 8) };
                if (sel) b.Style = S("Primary");
                b.Click += (s, e) => { _selectedProfile = f; Refresh(); };
                pills.Children.Add(b);
            }
            body.Children.Add(pills);

            // duplicates
            var usage = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
            var labelOf = Schema.BindingGroups.SelectMany(g => g.Items.Select(i => (i.Key, Label: g.Title + ": " + i.Label))).ToDictionary(x => x.Key, x => x.Label);
            foreach (var key in labelOf.Keys)
            {
                string v = doc.Get("Keys", key, "NONE");
                if (IsNone(v)) continue;
                if (!usage.TryGetValue(v, out var l)) usage[v] = l = new List<string>();
                l.Add(labelOf[key]);
            }
            foreach (var (cfgSection, cfgKey, what) in new[] { (KM, "NextProfileKey", "Próximo perfil"), (KM, "PrevProfileKey", "Perfil anterior"), ("MechanicMode", "HoldKey", "Modo mecânica (segurar)") })
            {
                string v = _cfg.Get(cfgSection, cfgKey, cfgKey == "HoldKey" ? "MOUSE-SIDE1-BTN" : "NONE");
                if (IsNone(v)) continue;
                if (!usage.TryGetValue(v, out var l)) usage[v] = l = new List<string>();
                l.Add(what + " (Teclado e mouse)");
            }

            // diagram
            var canvas = new Canvas { Width = 1050, Height = 600 };
            DrawController(canvas);
            foreach (var sp in Spots)
            {
                double ex = sp.CX < 200 ? sp.CX + CW : sp.CX > 800 ? sp.CX : sp.CX + CW / 2;
                double ey = sp.CX < 200 || sp.CX > 800 ? sp.CY + CH / 2 : (sp.CY < 100 ? sp.CY + CH : sp.CY);
                canvas.Children.Add(new Line { X1 = ex, Y1 = ey, X2 = OX + sp.AX, Y2 = OY + sp.AY, Stroke = R("Border"), StrokeThickness = 1, Opacity = 0.9 });
                var dot = new Ellipse { Width = 6, Height = 6, Fill = R("AccentText") };
                Canvas.SetLeft(dot, OX + sp.AX - 3); Canvas.SetTop(dot, OY + sp.AY - 3);
                canvas.Children.Add(dot);
            }
            foreach (var sp in Spots)
            {
                var btn = BindingButton(doc, sp.Key, sp.Label, usage, CW);
                btn.Height = CH;
                Canvas.SetLeft(btn, sp.CX); Canvas.SetTop(btn, sp.CY);
                canvas.Children.Add(btn);
            }
            var legend = new TextBlock
            {
                Text = "Clique num botão e pressione a tecla ou o botão do mouse  •  Botão direito limpa  •  Laranja = tecla repetida",
                Foreground = R("Muted"), FontSize = 12, Margin = new Thickness(0, 0, 0, 10)
            };
            body.Children.Add(Card(new StackPanel { Children = { legend, new Viewbox { Child = canvas, Stretch = Stretch.Uniform, MaxHeight = 620 } } }));

            // touchpad + motion
            var extra = new UniformGrid { Columns = 2 };
            foreach (var g in Schema.BindingGroups.Where(g => g.Title.StartsWith("Touchpad") || g.Title.StartsWith("Sensor")))
            {
                var sp = new StackPanel { Margin = new Thickness(0, 0, 16, 14) };
                sp.Children.Add(new TextBlock { Text = g.Title, Foreground = R("AccentText"), FontSize = 12, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 6) });
                var wrap = new WrapPanel();
                foreach (var it in g.Items)
                {
                    var b = BindingButton(doc, it.Key, it.Label, usage, 140);
                    b.Margin = new Thickness(0, 0, 8, 8);
                    wrap.Children.Add(b);
                }
                sp.Children.Add(wrap);
                extra.Children.Add(sp);
            }
            body.Children.Add(Card(extra, "Touchpad e sensor de movimento"));

            body.Children.Add(Card(ProfileMouseEditor(doc), "Mouse deste perfil"));

            var actions = new StackPanel { Orientation = Orientation.Horizontal };
            actions.Children.Add(Btn("Gerenciar perfis", (s, e) => Navigate("profiles")));
            return Page("Mapeamento", "Perfil \"" + DisplayName(file) + "\": qual tecla aciona cada botão do controle. Salva e aplica na hora.", body, actions);
        }

        private Button BindingButton(IniDocument doc, string key, string label, Dictionary<string, List<string>> usage, double width)
        {
            string v = doc.Get("Keys", key, "NONE");
            bool none = IsNone(v);
            bool dup = !none && usage.TryGetValue(v, out var users) && users.Count > 1;
            var sp = new StackPanel();
            sp.Children.Add(new TextBlock { Text = label, FontSize = 10.5, Foreground = R("Muted"), TextTrimming = TextTrimming.CharacterEllipsis });
            sp.Children.Add(new TextBlock
            {
                Text = none ? "—" : KeyNames.Display(v), FontSize = 13, FontWeight = FontWeights.SemiBold,
                Foreground = dup ? R("Warn") : none ? R("Muted") : R("Text"), TextTrimming = TextTrimming.CharacterEllipsis
            });
            var b = new Button
            {
                Content = sp, Width = width, Padding = new Thickness(10, 3, 10, 3), HorizontalContentAlignment = HorizontalAlignment.Left,
                Background = R("Card"), BorderBrush = dup ? R("Warn") : R("Border"),
                ToolTip = dup ? "Tecla também usada em:\n" + string.Join("\n", usage[v]) : "Clique para definir • botão direito limpa"
            };
            b.Click += (s, e) =>
            {
                string k = Capture(label);
                if (k == null) return;
                doc.Set("Keys", key, k);
                SaveProfile(doc);
            };
            b.MouseRightButtonUp += (s, e) => { doc.Set("Keys", key, "NONE"); SaveProfile(doc); e.Handled = true; };
            return b;
        }

        private DispatcherTimer _profileSaveTimer;
        private IniDocument _profileSaveDoc;

        private void QueueProfileSave(IniDocument doc)
        {
            _profileSaveDoc = doc;
            if (_profileSaveTimer == null)
            {
                _profileSaveTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(400) };
                _profileSaveTimer.Tick += (s, e) => { _profileSaveTimer.Stop(); FlushProfileSave(); };
            }
            _profileSaveTimer.Stop();
            _profileSaveTimer.Start();
        }

        private void FlushProfileSave()
        {
            if (_profileSaveDoc == null) return;
            var doc = _profileSaveDoc;
            _profileSaveDoc = null;
            try { doc.Save(); ShowNote(_engine.IsRunning ? "✓ Salvo e aplicado" : "✓ Salvo"); }
            catch (Exception ex) { MessageBox.Show(this, "Não foi possível salvar o perfil:\n" + ex.Message, "Erro"); }
        }

        private UIElement ProfileMouseEditor(IniDocument doc)
        {
            var sp = new StackPanel();
            sp.Children.Add(new TextBlock
            {
                Text = "Cada valor segue o padrão geral (página Teclado e mouse) ou pode ser específico deste perfil.",
                Foreground = R("Muted"), FontSize = 12, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 10)
            });
            var rows = new (string Key, string Label, string Section, string CfgKey, string Def, double Min, double Max, double Step, bool IsBool)[]
            {
                ("SensX", "Sensibilidade horizontal (X)", KM, "SensX", "15", 0.5, 100, 0.5, false),
                ("SensY", "Sensibilidade vertical (Y)", KM, "SensY", "15", 0.5, 100, 0.5, false),
                ("MouseSmoothing", "Suavização (ms)", KM, "MouseSmoothing", "20", 0, 60, 1, false),
                ("DeadZone", "Zona morta", KM, "DeadZone", "0", 0, 60, 1, false),
                ("InvertX", "Inverter eixo X", "Main", "InvertX", "0", 0, 1, 1, true),
                ("InvertY", "Inverter eixo Y", "Main", "InvertY", "0", 0, 1, 1, true),
            };
            foreach (var r in rows)
            {
                var row = new Grid { Margin = new Thickness(0, 4, 0, 4) };
                row.ColumnDefinitions.Add(new ColumnDefinition());
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(110) });
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                row.Children.Add(new TextBlock { Text = r.Label, VerticalAlignment = VerticalAlignment.Center });

                bool custom = doc.Has("Mouse", r.Key);
                string general = _cfg.Get(r.Section, r.CfgKey, r.Def);
                string value = custom ? doc.Get("Mouse", r.Key, general) : general;

                var sw = new CheckBox { Style = S("Switch"), IsChecked = custom, VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Left, ToolTip = "Ligado: valor específico deste perfil. Desligado: usa o padrão geral." };
                Grid.SetColumn(sw, 1);
                row.Children.Add(sw);
                var key = r.Key;
                sw.Click += (s, e) =>
                {
                    FlushProfileSave();
                    if (sw.IsChecked == true) doc.Set("Mouse", key, value); else doc.Remove("Mouse", key);
                    SaveProfile(doc);
                };

                FrameworkElement ed;
                if (r.IsBool)
                {
                    var cb = new CheckBox { Style = S("Switch"), IsChecked = value != "0", IsEnabled = custom, VerticalAlignment = VerticalAlignment.Center };
                    cb.Click += (s, e) => { doc.Set("Mouse", key, cb.IsChecked == true ? "1" : "0"); QueueProfileSave(doc); };
                    ed = cb;
                }
                else
                {
                    double.TryParse(value.Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out double cur);
                    var tb = new TextBox { Text = value, Width = 64, TextAlignment = TextAlignment.Right, IsEnabled = custom, VerticalAlignment = VerticalAlignment.Center };
                    var slider = new Slider { Minimum = r.Min, Maximum = r.Max, Value = cur, Width = 180, IsSnapToTickEnabled = true, TickFrequency = r.Step, IsEnabled = custom, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 10, 0) };
                    bool syncing = false;
                    slider.ValueChanged += (s, e) => { if (syncing) return; syncing = true; tb.Text = slider.Value.ToString("0.##", CultureInfo.InvariantCulture); syncing = false; };
                    tb.TextChanged += (s, e) =>
                    {
                        string t = tb.Text.Trim().Replace(',', '.');
                        bool ok = double.TryParse(t, NumberStyles.Float, CultureInfo.InvariantCulture, out double d);
                        tb.BorderBrush = ok ? R("Border") : R("Danger");
                        if (!ok) return;
                        doc.Set("Mouse", key, t);
                        QueueProfileSave(doc);
                        if (!syncing) { syncing = true; slider.Value = d; syncing = false; }
                    };
                    ed = new StackPanel { Orientation = Orientation.Horizontal, Children = { slider, tb } };
                }
                Grid.SetColumn(ed, 2);
                row.Children.Add(ed);
                sp.Children.Add(row);
            }
            return sp;
        }

        private void SaveProfile(IniDocument doc)
        {
            try { doc.Save(); ShowNote(_engine.IsRunning ? "✓ Salvo e aplicado" : "✓ Salvo"); }
            catch (Exception ex) { MessageBox.Show(this, "Não foi possível salvar o perfil:\n" + ex.Message, "Erro"); }
            Refresh();
        }

        private void DrawController(Canvas c)
        {
            Color C(byte r, byte g, byte b, byte a = 255) => Color.FromArgb(a, r, g, b);
            void Add(UIElement s, double x, double y) { Canvas.SetLeft(s, OX + x); Canvas.SetTop(s, OY + y); c.Children.Add(s); }
            var edge = new SolidColorBrush(C(0x3C, 0x3C, 0x4C));
            Brush Vert(Color top, Color bottom) => new LinearGradientBrush(top, bottom, 90);
            Rectangle RR(double w, double h, double r, Brush fill, Brush stroke = null) =>
                new Rectangle { Width = w, Height = h, RadiusX = r, RadiusY = r, Fill = fill, Stroke = stroke ?? edge, StrokeThickness = 1 };
            Ellipse Circ(double d, Brush fill, Brush stroke = null, double t = 1) =>
                new Ellipse { Width = d, Height = d, Fill = fill, Stroke = stroke ?? edge, StrokeThickness = t };

            // soft glow under the controller
            var glow = new Ellipse
            {
                Width = 560, Height = 120,
                Fill = new RadialGradientBrush(C(0x8B, 0x5C, 0xF6, 0x40), C(0x8B, 0x5C, 0xF6, 0x00))
            };
            Add(glow, 20, 270);

            // shoulders (behind the body)
            Add(RR(78, 26, 10, Vert(C(0x34, 0x34, 0x42), C(0x1A, 0x1A, 0x22))), 121, 30);
            Add(RR(78, 26, 10, Vert(C(0x34, 0x34, 0x42), C(0x1A, 0x1A, 0x22))), 401, 30);
            Add(RR(96, 20, 9, Vert(C(0x2E, 0x2E, 0x3A), C(0x1C, 0x1C, 0x24))), 92, 52);
            Add(RR(96, 20, 9, Vert(C(0x2E, 0x2E, 0x3A), C(0x1C, 0x1C, 0x24))), 412, 52);

            const string bodyData = "M 150,60 C 190,42 410,42 450,60 C 520,70 560,110 580,200 C 600,290 585,330 545,335 C 505,340 480,300 455,262 C 440,242 420,234 400,234 L 200,234 C 180,234 160,242 145,262 C 120,300 95,340 55,335 C 15,330 0,290 20,200 C 40,110 80,70 150,60 Z";
            var bodyFill = new LinearGradientBrush
            {
                StartPoint = new Point(0.5, 0), EndPoint = new Point(0.5, 1),
                GradientStops = { new GradientStop(C(0x2C, 0x2C, 0x38), 0), new GradientStop(C(0x1B, 0x1B, 0x23), 0.45), new GradientStop(C(0x11, 0x11, 0x16), 1) }
            };
            Add(new System.Windows.Shapes.Path { Data = Geometry.Parse(bodyData), Fill = bodyFill, Stroke = edge, StrokeThickness = 1.5 }, 0, 0);
            // top sheen
            Add(new System.Windows.Shapes.Path
            {
                Data = Geometry.Parse(bodyData),
                Fill = new RadialGradientBrush(C(0xFF, 0xFF, 0xFF, 0x16), C(0xFF, 0xFF, 0xFF, 0x00)) { Center = new Point(0.5, 0.1), GradientOrigin = new Point(0.5, 0.05), RadiusX = 0.6, RadiusY = 0.5 }
            }, 0, 0);
            // accent light strips along the touchpad
            Add(RR(3, 66, 1.5, new SolidColorBrush(C(0xA7, 0x8B, 0xFA, 0xC0)), Brushes.Transparent), 224, 68);
            Add(RR(3, 66, 1.5, new SolidColorBrush(C(0xA7, 0x8B, 0xFA, 0xC0)), Brushes.Transparent), 373, 68);

            // touchpad
            Add(RR(140, 80, 12, Vert(C(0x24, 0x24, 0x2E), C(0x15, 0x15, 0x1B))), 230, 61);
            // share / options
            Add(RR(10, 24, 5, Vert(C(0x3A, 0x3A, 0x48), C(0x22, 0x22, 0x2C))), 200, 76);
            Add(RR(10, 24, 5, Vert(C(0x3A, 0x3A, 0x48), C(0x22, 0x22, 0x2C))), 390, 76);

            // d-pad: four separate arrows
            var key = Vert(C(0x30, 0x30, 0x3C), C(0x1C, 0x1C, 0x24));
            Add(RR(22, 26, 5, key), 114, 95); Add(RR(22, 26, 5, key), 114, 141);
            Add(RR(26, 22, 5, key), 89, 119); Add(RR(26, 22, 5, key), 135, 119);

            // face buttons with drawn symbols
            var faceFill = Vert(C(0x2C, 0x2C, 0x38), C(0x18, 0x18, 0x20));
            var sym = new SolidColorBrush(C(0xC4, 0xB5, 0xFD));
            foreach (var (x, y) in new[] { (475.0, 106.0), (450.0, 130.0), (500.0, 130.0), (475.0, 154.0) })
                Add(Circ(28, faceFill), x - 14, y - 14);
            Add(new Polygon { Points = new PointCollection { new Point(475, 99), new Point(482, 111), new Point(468, 111) }, Stroke = sym, StrokeThickness = 1.6 }, 0, 0);
            Add(new Rectangle { Width = 11, Height = 11, Stroke = sym, StrokeThickness = 1.6 }, 444.5, 124.5);
            Add(new Ellipse { Width = 12, Height = 12, Stroke = sym, StrokeThickness = 1.6 }, 494, 124);
            Add(new Line { X1 = 470, Y1 = 149, X2 = 480, Y2 = 159, Stroke = sym, StrokeThickness = 1.6 }, 0, 0);
            Add(new Line { X1 = 480, Y1 = 149, X2 = 470, Y2 = 159, Stroke = sym, StrokeThickness = 1.6 }, 0, 0);

            // sticks
            foreach (var x in new[] { 225.0, 375.0 })
            {
                Add(Circ(68, new SolidColorBrush(C(0x0C, 0x0C, 0x10)), edge), x - 34, 161);
                Add(Circ(50, new RadialGradientBrush(C(0x3A, 0x3A, 0x48), C(0x1E, 0x1E, 0x27)) { GradientOrigin = new Point(0.4, 0.35) }, new SolidColorBrush(C(0x4A, 0x4A, 0x5C))), x - 25, 170);
                Add(Circ(34, Vert(C(0x22, 0x22, 0x2C), C(0x2E, 0x2E, 0x3A)), Brushes.Transparent), x - 17, 178);
            }
            // home button
            Add(Circ(22, new RadialGradientBrush(C(0x3A, 0x3A, 0x48), C(0x1E, 0x1E, 0x27))), 289, 194);
        }

        // ───────────────────────────── settings ─────────────────────────────

        private UIElement BuildSettings()
        {
            var body = new StackPanel();
            AddGroups(body, Schema.ConfigGroups);
            var actions = new StackPanel { Orientation = Orientation.Horizontal };
            actions.Children.Add(Btn("Abrir pasta", (s, e) => Process.Start("explorer.exe", "\"" + _dir + "\"")));
            return Page("Teclado e mouse", "Configurações gerais do emulador (Config.ini). Salvas e aplicadas automaticamente.", body, actions);
        }

        private void AddGroups(Panel body, IEnumerable<ConfigGroup> groups)
        {
            foreach (var group in groups)
            {
                var rows = new StackPanel();
                for (int i = 0; i < group.Fields.Count; i++)
                {
                    var f = group.Fields[i];
                    var row = new Grid { Margin = new Thickness(0, i == 0 ? 0 : 10, 0, 0) };
                    row.ColumnDefinitions.Add(new ColumnDefinition());
                    row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                    var txt = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 20, 0) };
                    txt.Children.Add(new TextBlock { Text = f.Label, FontSize = 13 });
                    string help = f.Help + (f.NeedsRestart ? (f.Help.Length > 0 ? " " : "") + "Vale ao reiniciar o emulador." : "");
                    if (help.Length > 0) txt.Children.Add(new TextBlock { Text = help, FontSize = 11.5, Foreground = R("Muted"), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 2, 0, 0) });
                    row.Children.Add(txt);
                    var ctl = FieldControl(f);
                    Grid.SetColumn(ctl, 1);
                    row.Children.Add(ctl);
                    rows.Children.Add(row);
                    if (i < group.Fields.Count - 1)
                        rows.Children.Add(new Border { Height = 1, Background = R("Border"), Margin = new Thickness(0, 10, 0, 0), Opacity = 0.6 });
                }
                body.Children.Add(Card(rows, group.Title));
            }
        }

        private UIElement BuildMechanic()
        {
            var body = new StackPanel();
            var how = new StackPanel();
            string hold = KeyNames.Display(_cfg.Get("MechanicMode", "HoldKey", "MOUSE-SIDE1-BTN"));
            string mirror = KeyNames.Display(_cfg.Get("MechanicMode", "MirrorKey", "F"));
            void Line(string t) => how.Children.Add(new TextBlock { Text = t, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 6), Foreground = R("Muted") });
            Line("Pensado para as mecânicas do GTA 6 que usam os analógicos: ligação direta, Slim Jim e clonador de chaves.");
            Line("•  Segure " + hold + ": todas as outras teclas e botões ficam desligados. O mouse passa a mover o analógico direito por posição: ele fica onde você parar, e mover para o lado oposto traz de volta passando pelo centro.");
            Line("•  Segure também " + mirror + ": o analógico esquerdo passa a espelhar o direito no eixo horizontal (ligação direta).");
            Line("•  Solte " + hold + ": os dois analógicos voltam ao centro e o perfil que estava ativo volta.");
            body.Children.Add(Card(how, "Como funciona"));
            AddGroups(body, new[] { Schema.MechanicGroup });
            return Page("Modo mecânica", "Modo especial do GTA 6, fora do ciclo de perfis. Salvo e aplicado automaticamente.", body);
        }

        private FrameworkElement FieldControl(ConfigField f)
        {
            string value = _cfg.Get(f.Section, f.Key, f.Default);
            switch (f.Kind)
            {
                case FieldKind.Bool:
                {
                    var cb = new CheckBox { Style = S("Switch"), IsChecked = value != "0" && !value.Equals("false", StringComparison.OrdinalIgnoreCase), VerticalAlignment = VerticalAlignment.Center };
                    cb.Checked += (s, e) => { _cfg.Set(f.Section, f.Key, "1"); QueueSave(); };
                    cb.Unchecked += (s, e) => { _cfg.Set(f.Section, f.Key, "0"); QueueSave(); };
                    return cb;
                }
                case FieldKind.Number:
                {
                    var tb = new TextBox { Text = value, Width = 80, TextAlignment = TextAlignment.Right, VerticalAlignment = VerticalAlignment.Center };
                    Slider slider = null;
                    bool syncing = false;
                    tb.TextChanged += (s, e) =>
                    {
                        string t = tb.Text.Trim().Replace(',', '.');
                        bool ok = double.TryParse(t, NumberStyles.Float, CultureInfo.InvariantCulture, out double d);
                        tb.BorderBrush = ok ? R("Border") : R("Danger");
                        if (!ok) return;
                        _cfg.Set(f.Section, f.Key, t);
                        QueueSave();
                        if (slider != null && !syncing) { syncing = true; slider.Value = d; syncing = false; }
                    };
                    var ranges = new Dictionary<string, (double Min, double Max, double Step)>
                    {
                        ["SensX"] = (0.5, 100, 0.5), ["SensY"] = (0.5, 100, 0.5),
                        ["MouseSmoothing"] = (0, 60, 1), ["DeadZone"] = (0, 60, 1), ["Sensitivity"] = (0.5, 20, 0.5),
                    };
                    if (ranges.TryGetValue(f.Key, out var rg))
                    {
                        double.TryParse(value.Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out double cur);
                        slider = new Slider { Minimum = rg.Min, Maximum = rg.Max, Width = 200, Value = cur, IsSnapToTickEnabled = true, TickFrequency = rg.Step, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 12, 0) };
                        slider.ValueChanged += (s, e) => { if (syncing) return; syncing = true; tb.Text = slider.Value.ToString("0.##", CultureInfo.InvariantCulture); syncing = false; };
                        return new StackPanel { Orientation = Orientation.Horizontal, Children = { slider, tb } };
                    }
                    return tb;
                }
                case FieldKind.Key:
                {
                    var b = new Button { Content = KeyNames.Display(value), MinWidth = 150, FontFamily = new FontFamily("Consolas"), ToolTip = "Clique para definir • botão direito limpa" };
                    b.Click += (s, e) =>
                    {
                        string k = Capture(f.Label);
                        if (k == null) return;
                        _cfg.Set(f.Section, f.Key, k);
                        b.Content = KeyNames.Display(k);
                        QueueSave();
                    };
                    b.MouseRightButtonUp += (s, e) => { _cfg.Set(f.Section, f.Key, "NONE"); b.Content = KeyNames.Display("NONE"); QueueSave(); e.Handled = true; };
                    return b;
                }
                case FieldKind.Profile:
                {
                    var b = new Button { Content = DisplayName(value) + "   ▾", MinWidth = 180, HorizontalContentAlignment = HorizontalAlignment.Left };
                    b.Click += (s, e) =>
                    {
                        var menu = new ContextMenu { PlacementTarget = b, Placement = PlacementMode.Bottom };
                        foreach (var p in ProfileFiles())
                        {
                            var mi = new MenuItem { Header = DisplayName(p) };
                            mi.Click += (s2, e2) => { _cfg.Set(f.Section, f.Key, p); b.Content = DisplayName(p) + "   ▾"; QueueSave(); };
                            menu.Items.Add(mi);
                        }
                        menu.IsOpen = true;
                    };
                    return b;
                }
                default:
                {
                    var tb = new TextBox { Text = value, Width = 240, VerticalAlignment = VerticalAlignment.Center };
                    tb.TextChanged += (s, e) => { _cfg.Set(f.Section, f.Key, tb.Text); QueueSave(); };
                    return tb;
                }
            }
        }

        // ───────────────────────────── profiles page ─────────────────────────────

        private UIElement BuildProfiles()
        {
            string sel = EnsureSelectedProfile();
            var grid = new Grid();
            var col2 = new ColumnDefinition { Width = new GridLength(300) };
            grid.ColumnDefinitions.Add(new ColumnDefinition());
            grid.ColumnDefinitions.Add(col2);
            grid.RowDefinitions.Add(new RowDefinition());
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            var cards = new WrapPanel { VerticalAlignment = VerticalAlignment.Top };
            foreach (var f in ProfileFiles()) cards.Children.Add(ProfileCard(f, compact: false));
            var left = new ScrollViewer { Content = cards, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Margin = new Thickness(0, 0, 14, 0) };
            grid.Children.Add(left);

            if (sel != null)
            {
                var d = new StackPanel();
                var top = new DockPanel();
                var badges = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Top };
                if (IsActiveProfile(sel)) badges.Children.Add(Badge("Ativo", R("Good"), R("GoodSoft")));
                DockPanel.SetDock(badges, Dock.Right);
                top.Children.Add(badges);
                top.Children.Add(new TextBlock { Text = DisplayName(sel), FontSize = 17, FontWeight = FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap });
                d.Children.Add(top);
                d.Children.Add(new TextBlock { Text = "Profiles\\" + sel, Foreground = R("Muted"), FontSize = 12, Margin = new Thickness(0, 4, 0, 16) });

                void Stat(string k, string v)
                {
                    var r = new DockPanel { Margin = new Thickness(0, 0, 0, 6) };
                    var val = new TextBlock { Text = v };
                    DockPanel.SetDock(val, Dock.Right);
                    r.Children.Add(val);
                    r.Children.Add(new TextBlock { Text = k, Foreground = R("Muted") });
                    d.Children.Add(r);
                }
                bool isDefault = sel.Equals(DefaultProfile, StringComparison.OrdinalIgnoreCase);
                Stat("Botões mapeados", MappedCount(sel).ToString());
                Stat("Perfil inicial", isDefault ? "Sim" : "Não");
                try { Stat("Alterado em", File.GetLastWriteTime(IOPath.Combine(_profilesDir, sel)).ToString("dd/MM/yyyy HH:mm")); } catch { }

                var cycleDoc = OpenProfile(sel);
                var cycleRow = new DockPanel { Margin = new Thickness(0, 12, 0, 0) };
                var cycleSw = new CheckBox { Style = S("Switch"), IsChecked = cycleDoc.Get("Profile", "Cycle", "1") != "0", VerticalAlignment = VerticalAlignment.Center };
                DockPanel.SetDock(cycleSw, Dock.Right);
                cycleSw.Click += (s, e) =>
                {
                    cycleDoc.Set("Profile", "Cycle", cycleSw.IsChecked == true ? "1" : "0");
                    try { cycleDoc.Save(); ShowNote("✓ Salvo"); } catch (Exception ex) { MessageBox.Show(this, ex.Message, "Erro"); }
                    Dispatcher.BeginInvoke(new Action(Refresh));
                };
                cycleRow.Children.Add(cycleSw);
                cycleRow.Children.Add(new StackPanel { Children = {
                    new TextBlock { Text = "Entra no ciclo de perfis" },
                    new TextBlock { Text = "Usado pelas teclas de trocar perfil.", Foreground = R("Muted"), FontSize = 11.5 } } });
                d.Children.Add(cycleRow);

                var edit = new Button { Content = "Editar mapeamento", Style = S("Primary"), Margin = new Thickness(0, 14, 0, 0) };
                edit.Click += (s, e) => Navigate("mapping");
                d.Children.Add(edit);
                if (!isDefault)
                {
                    var def = new Button { Content = "★  Definir como perfil inicial", Margin = new Thickness(0, 8, 0, 0) };
                    def.Click += (s, e) => SetDefaultProfile(sel);
                    d.Children.Add(def);
                }
                var ops = new UniformGrid { Columns = 2, Margin = new Thickness(0, 8, 0, 0) };
                var ren = new Button { Content = "Renomear", Margin = new Thickness(0, 0, 4, 0) };
                ren.Click += (s, e) => RenameProfile(sel);
                var dup = new Button { Content = "Duplicar", Margin = new Thickness(4, 0, 0, 0) };
                dup.Click += (s, e) => DuplicateProfile(sel);
                ops.Children.Add(ren); ops.Children.Add(dup);
                d.Children.Add(ops);
                var del = new Button { Content = "Excluir", Style = S("DangerBtn"), Margin = new Thickness(0, 8, 0, 0) };
                del.Click += (s, e) => DeleteProfile(sel);
                d.Children.Add(del);

                var panel = Card(d, null, 0);
                panel.VerticalAlignment = VerticalAlignment.Top;
                Grid.SetColumn(panel, 1);
                grid.Children.Add(panel);
                // narrow window (e.g. snapped to half a screen): details go below the cards
                grid.SizeChanged += (s, e) =>
                {
                    bool narrow = grid.ActualWidth < 640;
                    col2.Width = narrow ? new GridLength(0) : new GridLength(300);
                    Grid.SetColumn(panel, narrow ? 0 : 1);
                    Grid.SetRow(panel, narrow ? 1 : 0);
                    panel.Margin = new Thickness(0, narrow ? 4 : 0, 0, 0);
                    left.Margin = new Thickness(0, 0, narrow ? 0 : 14, 0);
                };
            }

            var actions = new StackPanel { Orientation = Orientation.Horizontal };
            actions.Children.Add(Btn("Abrir pasta", (s, e) => Process.Start("explorer.exe", "\"" + _profilesDir + "\"")));
            actions.Children.Add(Btn("Novo perfil", (s, e) => NewProfile(), "Primary"));
            return Page("Perfis", "Cada perfil guarda um mapeamento de teclas. Clique para selecionar, duplo clique para editar.", grid, actions, scroll: false);
        }

        // ───────────────────────────── logs ─────────────────────────────

        private UIElement BuildLogs()
        {
            _logBox = new TextBox
            {
                Text = _log.ToString(), IsReadOnly = true, FontFamily = new FontFamily("Consolas"), FontSize = 12.5,
                Background = new SolidColorBrush(Color.FromRgb(0x0A, 0x0A, 0x0E)), TextWrapping = TextWrapping.Wrap,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Padding = new Thickness(10)
            };
            _logBox.Loaded += (s, e) => _logBox?.ScrollToEnd();
            var actions = new StackPanel { Orientation = Orientation.Horizontal };
            actions.Children.Add(Btn("Copiar", (s, e) => { try { Clipboard.SetText(_log.ToString()); ShowNote("✓ Copiado"); } catch { } }));
            actions.Children.Add(Btn("Limpar", (s, e) => { _log.Clear(); _logBox?.Clear(); }));
            return Page("Logs", "Saída do emulador.", _logBox, actions, scroll: false);
        }
    }
}
