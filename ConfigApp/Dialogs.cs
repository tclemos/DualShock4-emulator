using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace DS4EmulatorConfig
{
    /// <summary>Modal window that waits for one key or mouse button and returns its emulator key name.</summary>
    public class KeyCaptureWindow : Window
    {
        public string Result { get; private set; }
        private bool _armed;

        public KeyCaptureWindow(Window owner, string action)
        {
            Owner = owner;
            Title = "Capturar tecla";
            Width = 420;
            Height = 190;
            ResizeMode = ResizeMode.NoResize;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;
            ShowInTaskbar = false;
            Background = (Brush)Application.Current.FindResource("Card");
            Content = new Border
            {
                Padding = new Thickness(20),
                Child = new StackPanel
                {
                    Children =
                    {
                        new TextBlock { Text = action, FontSize = 16, FontWeight = FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap },
                        new TextBlock { Margin = new Thickness(0, 10, 0, 0), TextWrapping = TextWrapping.Wrap,
                            Text = "Pressione a tecla ou clique com o botão do mouse dentro desta janela.\nEsc também é uma tecla válida. Para cancelar, feche esta janela." },
                    }
                }
            };
            // Ignore the click/keypress that opened this window
            Loaded += (s, e) => Dispatcher.BeginInvoke(new System.Action(() => _armed = true), System.Windows.Threading.DispatcherPriority.Input);
            PreviewKeyDown += OnKey;
            PreviewKeyUp += (s, e) => { if (_armed && e.Key == Key.Snapshot) Accept(KeyNames.FromKey(Key.Snapshot)); e.Handled = true; };
            PreviewMouseDown += (s, e) => { if (_armed) Accept(KeyNames.FromMouse(e.ChangedButton)); e.Handled = true; };
        }

        private void OnKey(object sender, KeyEventArgs e)
        {
            e.Handled = true;
            if (!_armed || e.IsRepeat) return;
            Key key = e.Key == Key.System ? e.SystemKey : e.Key;
            if (key == Key.ImeProcessed || key == Key.DeadCharProcessed) return;
            Accept(KeyNames.FromKey(key));
        }

        private void Accept(string name)
        {
            if (string.IsNullOrEmpty(name)) return;
            Result = name;
            DialogResult = true;
        }
    }

    /// <summary>Simple text prompt.</summary>
    public class InputDialog : Window
    {
        private readonly TextBox _box;
        public string Value => _box.Text.Trim();

        public InputDialog(Window owner, string title, string prompt, string initial)
        {
            Owner = owner;
            Title = title;
            Width = 400;
            SizeToContent = SizeToContent.Height;
            ResizeMode = ResizeMode.NoResize;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;
            ShowInTaskbar = false;
            Background = (Brush)Application.Current.FindResource("Card");
            _box = new TextBox { Text = initial ?? "", Margin = new Thickness(0, 8, 0, 12), Padding = new Thickness(4) };
            var ok = new Button { Content = "OK", Width = 90, IsDefault = true, Margin = new Thickness(0, 0, 8, 0) };
            var cancel = new Button { Content = "Cancelar", Width = 90, IsCancel = true };
            ok.Click += (s, e) => { if (Value.Length > 0) DialogResult = true; };
            Content = new StackPanel
            {
                Margin = new Thickness(16),
                Children =
                {
                    new TextBlock { Text = prompt, TextWrapping = TextWrapping.Wrap },
                    _box,
                    new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Children = { ok, cancel } }
                }
            };
            Loaded += (s, e) => { _box.Focus(); _box.SelectAll(); };
        }
    }
}
