using Windows.ApplicationModel.DataTransfer;
using Windows.Storage;

namespace LastStop;

public sealed partial class MainPage : Page
{
    private const string Last = "menu";
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromMilliseconds(33) };
    private readonly System.Diagnostics.Stopwatch _clock = System.Diagnostics.Stopwatch.StartNew();
    private double _then;

    public MainPage()
    {
        Vm = new EveningViewModel(Link.Incoming, ApplicationData.Current.LocalSettings.Values[Last] as string);
        InitializeComponent();
        Map.Attach(Vm);
        Map.ListenOn(MapHands);
        foreach (var d in Core.Cookbook.Dishes.Select(d => d.Name).Append("Something else"))
        {
            var item = new MenuFlyoutItem { Text = d };
            item.Click += (_, _) => Vm.Add(d);
            Cookbook.Items.Add(item);
        }

        Vm.Kept += () => ApplicationData.Current.LocalSettings.Values[Last] = Vm.Code;
        // A line picked on the map opens in the list beside it.
        Vm.PropertyChanged += (_, _) => { if (_picked != (_picked = Vm.Picked) && _picked >= 0) DishesLeaf.IsChecked = true; };
        _timer.Tick += (_, _) =>
        {
            var now = _clock.Elapsed.TotalSeconds;
            Vm.Tick(Math.Min(.1, now - _then));
            _then = now;
        };
        Loaded += (_, _) => _timer.Start();
        Unloaded += (_, _) => _timer.Stop();
    }

    private int _picked = -1;

    public EveningViewModel Vm { get; }

    private Visibility Filled(string t) => t.Length > 0 ? Visibility.Visible : Visibility.Collapsed;

    private void OnLeaf(object sender, RoutedEventArgs e)
    {
        if (SharePage is null) return; // the page is still being built
        TimesPage.Visibility = TimesLeaf.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
        DishesPage.Visibility = DishesLeaf.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
        KitchenPage.Visibility = KitchenLeaf.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
        SharePage.Visibility = ShareLeaf.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
    }

    private void OnCourse(object sender, RoutedEventArgs e) => Vm.Pick((int)((FrameworkElement)sender).Tag);

    private void OnMenu(object sender, RoutedEventArgs e) => Vm.Serve((string)((Button)sender).Content);

    private void OnCopy(object sender, RoutedEventArgs e)
    {
        var data = new DataPackage();
        data.SetText(LinkBox.Text = Link.Around(Vm.Code));
        Clipboard.SetContent(data);
        Vm.Shared = "Copied.";
    }

    private void OnOpen(object sender, RoutedEventArgs e) => Vm.Shared = Vm.Open(LinkBox.Text) ? "Opened." : "This is not a Last Stop link. Copy the whole address and try again.";
}
