using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Shapes;
using System.Windows.Threading;
using Microsoft.Win32;

namespace DeskVolt
{
    public sealed partial class UiController
    {
        private static readonly DropShadowEffect DialogShadow = CreateDialogShadow();

        private static DropShadowEffect CreateDialogShadow()
        {
            var shadow = new DropShadowEffect();
            shadow.BlurRadius = 28;
            shadow.ShadowDepth = 8;
            shadow.Opacity = 0.28;
            shadow.Color = Colors.Black;
            shadow.Freeze();
            return shadow;
        }

        private readonly Window window;
        private readonly bool demoMode;

        // Sidebar
        private readonly Border sidebarHost;
        private readonly StackPanel brandArea;
        private readonly TextBlock brandTitleText;
        private readonly Button sidebarToggleButton;
        private readonly Button batteryTab;
        private readonly Button deviceTab;
        private readonly Button settingsTab;
        private readonly Shape batteryNavIcon;
        private readonly Shape deviceNavIcon;
        private readonly Shape settingsNavIcon;
        private readonly TextBlock batteryNavLabel;
        private readonly TextBlock deviceNavLabel;
        private readonly TextBlock settingsNavLabel;
        private readonly Border navActiveBar;
        private readonly ScaleTransform navBarScale;
        private readonly TranslateTransform navBarSlide;
        private readonly Border sidebarFooterCard;
        private readonly StackPanel sidebarFooterStack;
        private readonly Ellipse footerDot;
        private readonly TextBlock railRefreshText;

        // Header & Content
        private readonly TextBlock pageTitle;
        private readonly Border demoBadge;
        private readonly Button refreshButton;
        private readonly ScaleTransform refreshPulseScale;
        private readonly Viewbox refreshSpinBox;
        private readonly RotateTransform refreshRotate;
        private readonly Viewbox refreshCheckBox;
        private readonly Border headerActionDivider;
        private readonly Button minButton;
        private readonly Button maxButton;
        private readonly Button closeButton;
        private readonly System.Windows.Shapes.Path maxGlyph;
        private readonly System.Windows.Shapes.Path restoreGlyph;
        private readonly Grid contentHost;
        private readonly ScaleTransform contentScale;
        private readonly TranslateTransform contentSlide;

        // Dashboard
        private readonly Grid dashboardView;
        private readonly Border heroStatusBadge;
        private readonly Ellipse summaryDot;
        private readonly TextBlock heroStatusBadgeText;
        private readonly TextBlock summaryValue;
        private readonly TextBlock summaryText;
        private readonly Button heroScanButton;
        private readonly TextBlock summaryFocusValue;
        private readonly TextBlock summaryDetail;
        private readonly Border summaryFocusBarTrack;
        private readonly Border summaryFocusBarFill;
        private readonly TextBlock scanTimeText;
        private readonly TextBlock scanSubText;
        private readonly TextBlock scanRateBadge;
        private readonly WrapPanel cardPanel;
        private readonly ScrollViewer cardScroll;
        private readonly StackPanel emptyState;
        private readonly Button emptyRescan;

        // Inventory
        private readonly Border inventoryView;
        private readonly Border invFilterThumb;
        private readonly TranslateTransform invFilterSlide;
        private readonly Button invFilterAllButton;
        private readonly Button invFilterSupportedButton;
        private readonly StackPanel inventoryPanel;
        private readonly TextBlock inventoryCount;
        private readonly TextBox inventorySearchBox;
        private readonly TextBlock inventorySearchHint;
        private readonly Button copyDiagButton;
        private readonly Button deviceRequestButton;

        // Settings
        private readonly ScrollViewer settingsView;
        private readonly Border themeSegThumb;
        private readonly TranslateTransform themeSegSlide;
        private readonly Button themeSystemOption;
        private readonly Button themeLightOption;
        private readonly Button themeDarkOption;
        private readonly Button accentBlueOption;
        private readonly Button accentYellowOption;
        private readonly Button accentGreenOption;
        private readonly Button accentPinkOption;
        private readonly Border refreshSegThumb;
        private readonly TranslateTransform refreshSegSlide;
        private readonly Button refresh30Option;
        private readonly Button refresh60Option;
        private readonly Button refresh300Option;
        private readonly Button refreshOffOption;
        private readonly ToggleButton autoStartSwitch;
        private readonly TextBlock autoStartHintText;
        private readonly ToggleButton trayEnabledSwitch;
        private readonly ToggleButton hoverEnabledSwitch;
        private readonly Border closeSegThumb;
        private readonly TranslateTransform closeSegSlide;
        private readonly Button closeAskOption;
        private readonly Button closeTrayOption;
        private readonly Button closeExitOption;
        private readonly ToggleButton taskbarEnabledSwitch;
        private readonly Border taskbarStyleSegThumb;
        private readonly TranslateTransform taskbarStyleSegSlide;
        private readonly Button taskbarStyleNameOption;
        private readonly Button taskbarStyleRingOption;
        private readonly Border taskbarBgSegThumb;
        private readonly TranslateTransform taskbarBgSegSlide;
        private readonly Button taskbarBgHcOption;
        private readonly Button taskbarBgThemeOption;
        private readonly Button taskbarBgTransparentOption;
        private readonly Border taskbarPosSegThumb;
        private readonly TranslateTransform taskbarPosSegSlide;
        private readonly Button taskbarPosAutoOption;
        private readonly Button taskbarPosLeftOption;
        private readonly Button taskbarPosRightOption;
        private readonly Button taskbarNormalColorButton;
        private readonly Button taskbarWarnColorButton;
        private readonly Button taskbarDangerColorButton;
        private readonly Button taskbarColorResetButton;
        private readonly TextBlock taskbarStatusText;
        private readonly Button settingsElevateButton;

        // Toast
        private readonly Border toast;
        private readonly TranslateTransform toastSlide;
        private readonly TextBlock toastText;

        private readonly DispatcherTimer refreshTimer;
        private readonly DispatcherTimer toastTimer;
        private readonly DispatcherTimer trimTimer;
        private readonly DispatcherTimer checkDoneTimer;
        private DispatcherTimer hintTimer;
        private DispatcherTimer trayRetryTimer;
        private int trayRetryAttempts;
        private TrayController tray;
        private bool started;
        private bool startedHidden;
        private bool windowLoadedHandled;
        private bool monitoringStarted;
        private bool demoAutoStart;
        private AutoStartStatus autoStartStatus = AutoStartStatus.Disabled;
        private bool exiting;
        private bool cleanedUp;
        private bool restarting;
        private volatile bool trimCancelled;
        private readonly bool lowIntegrity;
        private HwndSource hwndSource;
        private int refreshSeconds = 60;
        private bool trayEnabled = true;
        private bool hoverEnabled = true;
        private int closeAction;
        private int taskbarMode;
        private int taskbarPosition;
        private int taskbarStyle = TaskbarLayout.StyleName;
        private int taskbarBackground = TaskbarLayout.BackgroundHighContrast;
        private Color taskbarNormalColor = Color.FromRgb(0x4A, 0xDE, 0x80);
        private Color taskbarWarnColor = Color.FromRgb(0xFB, 0xBF, 0x24);
        private Color taskbarDangerColor = Color.FromRgb(0xF8, 0x71, 0x71);
        private TaskbarWidgetController taskbarWidget;
        private bool scanning;
        private bool showingDevices;
        private bool showingSettings;
        private bool sidebarCollapsed;
        private bool inventoryOnlySupported;
        private bool cardsDirty;
        private bool inventoryDirty;
        private bool adjustingCards;
        private int lastFocusPercent = -1;
        private string inventoryFilter = "";
        private DateTime lastUpdate = DateTime.MinValue;
        private List<DeviceReading> lastReadings = new List<DeviceReading>();
        private List<DeviceReading> lastConnectedReadings = new List<DeviceReading>();
        private int lastHidCount;
        private List<InventoryRow> lastInventory = new List<InventoryRow>();

        public UiController(Window window, bool demo)
        {
            this.window = window;
            this.demoMode = demo;
            window.MinWidth = 780;
            window.MinHeight = 500;
            window.SizeChanged += Window_SizeChanged;
            lowIntegrity = ProcessIntegrity.IsLow;
            Log.Info("Process integrity: " + ProcessIntegrity.LevelName);

            ThemeManager.Initialize(window);

            // Sidebar elements
            sidebarHost = Find<Border>("SidebarHost");
            brandArea = Find<StackPanel>("BrandArea");
            brandTitleText = Find<TextBlock>("BrandTitleText");
            sidebarToggleButton = Find<Button>("SidebarToggleButton");
            batteryTab = Find<Button>("BatteryTab");
            deviceTab = Find<Button>("DeviceTab");
            settingsTab = Find<Button>("SettingsTab");
            batteryNavIcon = Find<Shape>("BatteryNavIcon");
            deviceNavIcon = Find<Shape>("DeviceNavIcon");
            settingsNavIcon = Find<Shape>("SettingsNavIcon");
            batteryNavLabel = Find<TextBlock>("BatteryNavLabel");
            deviceNavLabel = Find<TextBlock>("DeviceNavLabel");
            settingsNavLabel = Find<TextBlock>("SettingsNavLabel");
            navActiveBar = Find<Border>("NavActiveBar");
            navBarScale = Find<ScaleTransform>("NavBarScale");
            navBarSlide = Find<TranslateTransform>("NavBarSlide");
            sidebarFooterCard = Find<Border>("SidebarFooterCard");
            sidebarFooterStack = Find<StackPanel>("SidebarFooterStack");
            footerDot = Find<Ellipse>("FooterDot");
            railRefreshText = Find<TextBlock>("RailRefreshText");

            // Header & Content
            pageTitle = Find<TextBlock>("PageTitle");
            demoBadge = Find<Border>("DemoBadge");
            refreshButton = Find<Button>("RefreshButton");
            refreshPulseScale = Find<ScaleTransform>("RefreshPulseScale");
            refreshSpinBox = Find<Viewbox>("RefreshSpinBox");
            refreshRotate = Find<RotateTransform>("RefreshRotate");
            refreshCheckBox = Find<Viewbox>("RefreshCheckBox");
            headerActionDivider = Find<Border>("HeaderActionDivider");
            minButton = Find<Button>("MinButton");
            maxButton = Find<Button>("MaxButton");
            closeButton = Find<Button>("CloseButton");
            maxGlyph = Find<System.Windows.Shapes.Path>("MaxGlyph");
            restoreGlyph = Find<System.Windows.Shapes.Path>("RestoreGlyph");
            contentHost = Find<Grid>("ContentHost");
            contentScale = Find<ScaleTransform>("ContentScale");
            contentSlide = Find<TranslateTransform>("ContentSlide");

            // Dashboard
            dashboardView = Find<Grid>("DashboardView");
            heroStatusBadge = Find<Border>("HeroStatusBadge");
            summaryDot = Find<Ellipse>("SummaryDot");
            heroStatusBadgeText = Find<TextBlock>("HeroStatusBadgeText");
            summaryValue = Find<TextBlock>("SummaryValue");
            summaryText = Find<TextBlock>("SummaryText");
            heroScanButton = Find<Button>("HeroScanButton");
            summaryFocusValue = Find<TextBlock>("SummaryFocusValue");
            summaryDetail = Find<TextBlock>("SummaryDetail");
            summaryFocusBarTrack = Find<Border>("SummaryFocusBarTrack");
            summaryFocusBarFill = Find<Border>("SummaryFocusBarFill");
            scanTimeText = Find<TextBlock>("ScanTimeText");
            scanSubText = Find<TextBlock>("ScanSubText");
            scanRateBadge = Find<TextBlock>("ScanRateBadge");
            cardPanel = Find<WrapPanel>("CardPanel");
            cardScroll = Find<ScrollViewer>("CardScroll");
            cardScroll.SizeChanged += (s, e) => UpdateCardLayout();
            if (summaryFocusBarTrack != null)
                summaryFocusBarTrack.SizeChanged += (s, e) => UpdateFocusMiniBar(false);
            emptyState = Find<StackPanel>("EmptyState");
            emptyRescan = Find<Button>("EmptyRescan");

            // Inventory
            inventoryView = Find<Border>("InventoryView");
            invFilterThumb = Find<Border>("InvFilterThumb");
            invFilterSlide = Find<TranslateTransform>("InvFilterSlide");
            invFilterAllButton = Find<Button>("InvFilterAllButton");
            invFilterSupportedButton = Find<Button>("InvFilterSupportedButton");
            inventoryPanel = Find<StackPanel>("InventoryPanel");
            inventoryCount = Find<TextBlock>("InventoryCount");
            inventorySearchBox = Find<TextBox>("InventorySearchBox");
            inventorySearchHint = Find<TextBlock>("InventorySearchHint");
            copyDiagButton = Find<Button>("CopyDiagButton");
            deviceRequestButton = Find<Button>("DeviceRequestButton");

            // Settings
            settingsView = Find<ScrollViewer>("SettingsView");
            themeSegThumb = Find<Border>("ThemeSegThumb");
            themeSegSlide = Find<TranslateTransform>("ThemeSegSlide");
            themeSystemOption = Find<Button>("ThemeSystemOption");
            themeLightOption = Find<Button>("ThemeLightOption");
            themeDarkOption = Find<Button>("ThemeDarkOption");
            accentBlueOption = Find<Button>("AccentBlueOption");
            accentYellowOption = Find<Button>("AccentYellowOption");
            accentGreenOption = Find<Button>("AccentGreenOption");
            accentPinkOption = Find<Button>("AccentPinkOption");
            refreshSegThumb = Find<Border>("RefreshSegThumb");
            refreshSegSlide = Find<TranslateTransform>("RefreshSegSlide");
            refresh30Option = Find<Button>("Refresh30Option");
            refresh60Option = Find<Button>("Refresh60Option");
            refresh300Option = Find<Button>("Refresh300Option");
            refreshOffOption = Find<Button>("RefreshOffOption");
            autoStartSwitch = Find<ToggleButton>("AutoStartSwitch");
            autoStartHintText = Find<TextBlock>("AutoStartHintText");
            trayEnabledSwitch = Find<ToggleButton>("TrayEnabledSwitch");
            hoverEnabledSwitch = Find<ToggleButton>("HoverEnabledSwitch");
            closeSegThumb = Find<Border>("CloseSegThumb");
            closeSegSlide = Find<TranslateTransform>("CloseSegSlide");
            closeAskOption = Find<Button>("CloseAskOption");
            closeTrayOption = Find<Button>("CloseTrayOption");
            closeExitOption = Find<Button>("CloseExitOption");
            taskbarEnabledSwitch = Find<ToggleButton>("TaskbarEnabledSwitch");
            taskbarStyleSegThumb = Find<Border>("TaskbarStyleSegThumb");
            taskbarStyleSegSlide = Find<TranslateTransform>("TaskbarStyleSegSlide");
            taskbarStyleNameOption = Find<Button>("TaskbarStyleNameOption");
            taskbarStyleRingOption = Find<Button>("TaskbarStyleRingOption");
            taskbarBgSegThumb = Find<Border>("TaskbarBgSegThumb");
            taskbarBgSegSlide = Find<TranslateTransform>("TaskbarBgSegSlide");
            taskbarBgHcOption = Find<Button>("TaskbarBgHcOption");
            taskbarBgThemeOption = Find<Button>("TaskbarBgThemeOption");
            taskbarBgTransparentOption = Find<Button>("TaskbarBgTransparentOption");
            taskbarPosSegThumb = Find<Border>("TaskbarPosSegThumb");
            taskbarPosSegSlide = Find<TranslateTransform>("TaskbarPosSegSlide");
            taskbarPosAutoOption = Find<Button>("TaskbarPosAutoOption");
            taskbarPosLeftOption = Find<Button>("TaskbarPosLeftOption");
            taskbarPosRightOption = Find<Button>("TaskbarPosRightOption");
            taskbarNormalColorButton = Find<Button>("TaskbarNormalColorButton");
            taskbarWarnColorButton = Find<Button>("TaskbarWarnColorButton");
            taskbarDangerColorButton = Find<Button>("TaskbarDangerColorButton");
            taskbarColorResetButton = Find<Button>("TaskbarColorResetButton");
            taskbarStatusText = Find<TextBlock>("TaskbarStatusText");
            settingsElevateButton = Find<Button>("SettingsElevateButton");

            // Toast
            toast = Find<Border>("Toast");
            toastSlide = Find<TranslateTransform>("ToastSlide");
            toastText = Find<TextBlock>("ToastText");

            refreshTimer = new DispatcherTimer();
            refreshTimer.Tick += (s, e) => { if (!scanning && !TaskbarGeometry.IsFullscreenForeground()) Scan(false); };
            toastTimer = new DispatcherTimer();
            toastTimer.Interval = TimeSpan.FromSeconds(2.2);
            toastTimer.Tick += (s, e) => { toastTimer.Stop(); HideToast(); };
            checkDoneTimer = new DispatcherTimer();
            checkDoneTimer.Interval = TimeSpan.FromMilliseconds(950);
            checkDoneTimer.Tick += (s, e) => { checkDoneTimer.Stop(); ResetRefreshCheckIcon(); };
            trimTimer = new DispatcherTimer();
            trimTimer.Interval = TimeSpan.FromMilliseconds(600);
            trimTimer.Tick += (s, e) =>
            {
                trimTimer.Stop();
                if (!exiting && window != null && !window.IsVisible)
                {
                    trimCancelled = false;
                    Task.Factory.StartNew(() =>
                    {
                        if (!exiting && !trimCancelled) Win32Helper.TrimWorkingSet();
                    });
                }
            };

            LoadSettings();

            if (inventorySearchBox != null)
            {
                inventorySearchBox.TextChanged += (s, e) =>
                {
                    inventoryFilter = (inventorySearchBox.Text ?? "").Trim();
                    if (inventorySearchHint != null)
                        inventorySearchHint.Visibility = inventoryFilter.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
                    if (showingDevices) RenderInventory(lastInventory);
                };
            }

            if (sidebarToggleButton != null) sidebarToggleButton.Click += (s, e) => ToggleSidebar();
            if (heroScanButton != null) heroScanButton.Click += (s, e) => Scan();
            if (invFilterAllButton != null) invFilterAllButton.Click += (s, e) => SetInventoryFilterMode(false, true);
            if (invFilterSupportedButton != null) invFilterSupportedButton.Click += (s, e) => SetInventoryFilterMode(true, true);

            refreshButton.Click += (s, e) => Scan();
            emptyRescan.Click += (s, e) => Scan();
            minButton.Click += (s, e) => window.WindowState = WindowState.Minimized;
            maxButton.Click += (s, e) => ToggleMaximize();
            closeButton.Click += (s, e) => window.Close();
            window.StateChanged += (s, e) => UpdateMaximizeGlyph();
            window.Closing += Window_Closing;
            copyDiagButton.Click += (s, e) => CopyDiagnostics();
            deviceRequestButton.Click += (s, e) => OpenDeviceRequest();
            Find<Button>("SettingsLogButton").Click += (s, e) => OpenLog();
            Find<Button>("SettingsTrayHelpButton").Click += (s, e) => ShowTrayHelp();
            Find<Button>("SettingsFolderButton").Click += (s, e) => OpenExeFolder();
            Find<Button>("SettingsElevateButton").Click += (s, e) => { RestartAsAdministrator(); };
            Find<Button>("SettingsExitButton").Click += (s, e) => ExitApplication();
            batteryTab.Click += (s, e) => ShowTab(false);
            deviceTab.Click += (s, e) => ShowTab(true);
            settingsTab.Click += (s, e) => ShowSettings();
            themeSystemOption.Click += (s, e) => SetThemeMode(ThemeMode.System);
            themeLightOption.Click += (s, e) => SetThemeMode(ThemeMode.Light);
            themeDarkOption.Click += (s, e) => SetThemeMode(ThemeMode.Dark);
            accentBlueOption.Click += (s, e) => SetAccentPreset(AccentPreset.Blue);
            accentYellowOption.Click += (s, e) => SetAccentPreset(AccentPreset.Yellow);
            accentGreenOption.Click += (s, e) => SetAccentPreset(AccentPreset.Green);
            accentPinkOption.Click += (s, e) => SetAccentPreset(AccentPreset.Pink);
            refresh30Option.Click += (s, e) => SetRefreshSeconds(30);
            refresh60Option.Click += (s, e) => SetRefreshSeconds(60);
            refresh300Option.Click += (s, e) => SetRefreshSeconds(300);
            refreshOffOption.Click += (s, e) => SetRefreshSeconds(0);
            if (autoStartSwitch != null) autoStartSwitch.Click += (s, e) => SetAutoStart(autoStartSwitch.IsChecked == true);
            trayEnabledSwitch.Click += (s, e) => SetTrayEnabled(trayEnabledSwitch.IsChecked == true);
            hoverEnabledSwitch.Click += (s, e) => SetHoverEnabled(hoverEnabledSwitch.IsChecked == true);
            closeAskOption.Click += (s, e) => SetCloseAction(0);
            closeTrayOption.Click += (s, e) => SetCloseAction(1);
            closeExitOption.Click += (s, e) => SetCloseAction(2);
            taskbarEnabledSwitch.Click += (s, e) => SetTaskbarMode(taskbarEnabledSwitch.IsChecked == true ? 1 : 0);
            taskbarStyleNameOption.Click += (s, e) => SetTaskbarStyle(TaskbarLayout.StyleName);
            taskbarStyleRingOption.Click += (s, e) => SetTaskbarStyle(TaskbarLayout.StyleRing);
            taskbarBgHcOption.Click += (s, e) => SetTaskbarBackground(TaskbarLayout.BackgroundHighContrast);
            taskbarBgThemeOption.Click += (s, e) => SetTaskbarBackground(TaskbarLayout.BackgroundTheme);
            taskbarBgTransparentOption.Click += (s, e) => SetTaskbarBackground(TaskbarLayout.BackgroundTransparent);
            taskbarPosAutoOption.Click += (s, e) => SetTaskbarPosition(TaskbarLayout.PositionAuto);
            taskbarPosLeftOption.Click += (s, e) => SetTaskbarPosition(TaskbarLayout.PositionLeft);
            taskbarPosRightOption.Click += (s, e) => SetTaskbarPosition(TaskbarLayout.PositionRight);
            taskbarNormalColorButton.Click += (s, e) => PickTaskbarColor(0);
            taskbarWarnColorButton.Click += (s, e) => PickTaskbarColor(1);
            taskbarDangerColorButton.Click += (s, e) => PickTaskbarColor(2);
            taskbarColorResetButton.Click += (s, e) => ResetTaskbarColors();
            ThemeManager.Changed += ThemeManager_Changed;
            SystemEvents.UserPreferenceChanged += OnSystemUserPreferenceChanged;
            window.KeyDown += Window_KeyDown;
            window.Loaded += Window_Loaded;
            window.SourceInitialized += (s, e) =>
            {
                IntPtr hwnd = new WindowInteropHelper(window).Handle;
                hwndSource = HwndSource.FromHwnd(hwnd);
                if (hwndSource != null) hwndSource.AddHook(WndProc);
            };
            window.Closed += (s, e) => CleanupResources();

            demoBadge.Visibility = demo ? Visibility.Visible : Visibility.Collapsed;
            ApplySidebarVisual(false);
            ShowTab(false);
            UpdateMaximizeGlyph();
            RefreshSettingsState(false);
            UpdateInventoryFilterVisual(false);

            if (demo)
            {
                if (railRefreshText != null) railRefreshText.Text = "演示模式";
                footerDot.Fill = Theme.Warn;
            }
        }

        private void ThemeManager_Changed(object sender, EventArgs e) { OnThemeChanged(); }

        private void OnSystemUserPreferenceChanged(object sender, UserPreferenceChangedEventArgs e)
        {
            if (exiting || window == null) return;
            try
            {
                if (window.Dispatcher.CheckAccess()) ThemeManager.RefreshSystem();
                else window.Dispatcher.BeginInvoke(new Action(ThemeManager.RefreshSystem));
            }
            catch { }
        }

        private void CleanupResources()
        {
            if (cleanedUp) return;
            cleanedUp = true;
            trimCancelled = true;
            refreshTimer.Stop();
            toastTimer.Stop();
            trimTimer.Stop();
            checkDoneTimer.Stop();
            if (hintTimer != null) { hintTimer.Stop(); hintTimer = null; }
            if (trayRetryTimer != null) { trayRetryTimer.Stop(); trayRetryTimer = null; }
            ThemeManager.Changed -= ThemeManager_Changed;
            try { SystemEvents.UserPreferenceChanged -= OnSystemUserPreferenceChanged; } catch { }
            if (hwndSource != null) { try { hwndSource.RemoveHook(WndProc); } catch { } hwndSource = null; }
            if (tray != null) { try { tray.Dispose(); } catch { } tray = null; }
            if (taskbarWidget != null) { try { taskbarWidget.Dispose(); } catch { } taskbarWidget = null; }
            if (!demoMode)
            {
                ChargeHistory.Store.Flush();
                BatteryUsage.Store.Flush();
                BatteryCache.Flush();
                DeviceHistory.Flush();
            }
        }

        private T Find<T>(string name) where T : class { return window.FindName(name) as T; }

        private void CreateTray()
        {
            if (tray != null || !trayEnabled || lowIntegrity) return;
            try
            {
                tray = new TrayController();
                tray.HoverEnabled = hoverEnabled;
                tray.OpenRequested += (s, e) => ShowMainWindow();
                tray.MenuRequested += (s, e) => TrayMenuWindow.Show(e.ScreenX, e.ScreenY, e.Readings, ShowMainWindow, Scan, ExitApplication);
                tray.Update(lastConnectedReadings);
            }
            catch (Exception ex) { Log.Error("Tray icon creation failed: " + ex); tray = null; }
        }

        private void Window_SizeChanged(object sender, SizeChangedEventArgs e)
        {
            if (window.WindowState != WindowState.Normal) return;
            if (window.ActualWidth < 779.5) window.Width = 780;
            if (window.ActualHeight < 499.5) window.Height = 500;
            UpdateCardLayout();
        }

        internal static bool ShouldStartHidden(bool requested, bool demo, bool lowIntegrity, bool trayEnabled, bool hasTray)
        {
            return requested && !demo && !lowIntegrity && trayEnabled && hasTray;
        }

        internal static string BuildAutoStartHint(AutoStartStatus status, bool trayEnabled, bool lowIntegrity, bool demo)
        {
            if (lowIntegrity && !demo) return "低权限运行，无法修改开机启动项";
            switch (status)
            {
                case AutoStartStatus.Enabled:
                    return trayEnabled ? "已开启 · 登录 Windows 时静默驻留托盘" : "已开启 · 托盘已关闭，开机时将显示主窗口";
                case AutoStartStatus.OtherPath:
                    return "当前启动项指向其他位置的程序，开启将更新为当前路径";
                case AutoStartStatus.DisabledBySystem:
                    return "已被 Windows 启动应用禁用，开启即可恢复";
                default:
                    return "登录 Windows 时自动在后台启动";
            }
        }

        public void Start(bool startHidden)
        {
            if (started) return;
            started = true;

            if (lowIntegrity)
            {
                if (!demoMode && sidebarFooterCard != null)
                    sidebarFooterCard.ToolTip = "低权限 · 托盘不可用";
            }
            else
            {
                if (trayEnabled) CreateTray();
                else if (!demoMode && sidebarFooterCard != null)
                    sidebarFooterCard.ToolTip = "托盘关闭 · 关闭将退出";
            }

            bool hidden = ShouldStartHidden(startHidden, demoMode, lowIntegrity, trayEnabled, tray != null);
            startedHidden = hidden;

            if (hidden)
            {
                Log.Info("Auto-start: running silently in system tray");
                cardsDirty = true;
                inventoryDirty = true;
                window.Dispatcher.BeginInvoke(new Action(EnsureTrayVisibleWithRetry), DispatcherPriority.Loaded);
                StartBackgroundMonitoring();
                trimTimer.Stop();
                trimTimer.Start();
            }
            else
            {
                if (startHidden)
                    Log.Info("Auto-start: falling back to visible window (tray disabled or unavailable)");
                window.Show();
            }
        }

        private void EnsureTrayVisibleWithRetry()
        {
            if (exiting || tray == null || tray.IsIconAdded) return;
            tray.EnsureVisible();
            if (tray.IsIconAdded) return;
            trayRetryAttempts = 0;
            if (trayRetryTimer == null)
            {
                trayRetryTimer = new DispatcherTimer();
                trayRetryTimer.Interval = TimeSpan.FromSeconds(2);
                trayRetryTimer.Tick += (s, e) =>
                {
                    if (exiting || tray == null || tray.IsIconAdded)
                    {
                        if (trayRetryTimer != null) trayRetryTimer.Stop();
                        return;
                    }
                    if (trayRetryAttempts >= 5)
                    {
                        if (trayRetryTimer != null) trayRetryTimer.Stop();
                        if (window != null && !window.IsVisible)
                        {
                            Log.Info("Auto-start: tray icon unavailable after retries, falling back to main window");
                            ShowMainWindow();
                        }
                        return;
                    }
                    trayRetryAttempts++;
                    tray.EnsureVisible();
                    if (tray.IsIconAdded && trayRetryTimer != null) trayRetryTimer.Stop();
                };
            }
            trayRetryTimer.Stop();
            trayRetryTimer.Start();
        }

        private void StartBackgroundMonitoring()
        {
            if (monitoringStarted) return;
            monitoringStarted = true;
            if (taskbarMode != 0)
            {
                if (taskbarWidget == null) taskbarWidget = new TaskbarWidgetController(SetTaskbarStatus);
                ApplyTaskbarColors();
                taskbarWidget.SetPosition(taskbarPosition);
                taskbarWidget.Update(lastConnectedReadings);
                taskbarWidget.SetMode(taskbarMode);
            }
            if (demoMode) { ApplyResult(BuildDemoResult()); return; }
            Scan();
            if (refreshSeconds > 0) refreshTimer.Start();
        }

        private void Window_Loaded(object sender, RoutedEventArgs e)
        {
            ThemeManager.ApplyTitleBar();
            if (!started)
            {
                Start(false);
                return;
            }
            if (windowLoadedHandled) return;
            windowLoadedHandled = true;

            if (lowIntegrity)
            {
                if (!demoMode)
                {
                    if (sidebarFooterCard != null) sidebarFooterCard.ToolTip = "低权限 · 托盘不可用";
                    if (ElevationPromptWindow.Show(window) && RestartAsAdministrator()) return;
                }
            }
            if (!startedHidden && tray != null)
            {
                if (!tray.IsIconAdded) tray.EnsureVisible();
                hintTimer = new DispatcherTimer();
                hintTimer.Interval = TimeSpan.FromMilliseconds(800);
                hintTimer.Tick += (s, args) =>
                {
                    if (hintTimer != null) { hintTimer.Stop(); hintTimer = null; }
                    if (exiting || window == null) return;
                    if (tray != null)
                    {
                        tray.ShowStartupHint();
                        if (!demoMode) ShowToast("托盘后台已启用 · 若任务栏没有图标，请点 ^ 拖出");
                    }
                    else ShowToast("托盘创建失败：关闭窗口将直接退出");
                };
                hintTimer.Start();
            }
            if (!monitoringStarted) StartBackgroundMonitoring();
        }

        private void Window_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.F5) { Scan(); e.Handled = true; }
            else if (e.Key == Key.Escape && (showingDevices || showingSettings)) { ShowTab(false); e.Handled = true; }
        }

        private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            const int WM_GETMINMAXINFO = 0x0024;
            const int WM_SIZE = 0x0005;
            const int WM_SETTINGCHANGE = 0x001A;
            if (msg == WM_SETTINGCHANGE)
            {
                ThemeManager.RefreshSystem();
                if (taskbarWidget != null) taskbarWidget.RefreshTheme();
            }
            long sizeType = msg == WM_SIZE ? wParam.ToInt64() : -1;
            if (msg == WM_SIZE && sizeType != 1 && sizeType != 2)
            {
                double dpi = 1.0;
                PresentationSource source = PresentationSource.FromVisual(window);
                if (source != null && source.CompositionTarget != null) dpi = source.CompositionTarget.TransformToDevice.M11;
                int minWidth = (int)Math.Ceiling(780 * dpi);
                int minHeight = (int)Math.Ceiling(500 * dpi);
                NativeMethods.Rect32 rect;
                if (NativeMethods.GetWindowRect(hwnd, out rect))
                {
                    int width = rect.Right - rect.Left;
                    int height = rect.Bottom - rect.Top;
                    if (width < minWidth || height < minHeight)
                    {
                        NativeMethods.SetWindowPos(hwnd, IntPtr.Zero, 0, 0,
                            Math.Max(width, minWidth), Math.Max(height, minHeight), 0x0002 | 0x0004 | 0x0010);
                    }
                }
            }
            if (msg == WM_GETMINMAXINFO)
            {
                IntPtr monitor = NativeMethods.MonitorFromWindow(hwnd, 2);
                var info = new NativeMethods.MonitorInfo();
                info.cbSize = Marshal.SizeOf(typeof(NativeMethods.MonitorInfo));
                if (NativeMethods.GetMonitorInfoW(monitor, ref info))
                {
                    var mmi = (NativeMethods.MinMaxInfo)Marshal.PtrToStructure(lParam, typeof(NativeMethods.MinMaxInfo));
                    int width = info.rcWork.Right - info.rcWork.Left;
                    int height = info.rcWork.Bottom - info.rcWork.Top;
                    mmi.MaxPosition.X = info.rcWork.Left - info.rcMonitor.Left;
                    mmi.MaxPosition.Y = info.rcWork.Top - info.rcMonitor.Top;
                    mmi.MaxSize.X = width; mmi.MaxSize.Y = height;
                    mmi.MaxTrackSize.X = width; mmi.MaxTrackSize.Y = height;
                    double scale = 1.0;
                    PresentationSource source = PresentationSource.FromVisual(window);
                    if (source != null && source.CompositionTarget != null) scale = source.CompositionTarget.TransformToDevice.M11;
                    mmi.MinTrackSize.X = Math.Max(mmi.MinTrackSize.X, (int)Math.Ceiling(780 * scale));
                    mmi.MinTrackSize.Y = Math.Max(mmi.MinTrackSize.Y, (int)Math.Ceiling(500 * scale));
                    Marshal.StructureToPtr(mmi, lParam, false);
                    handled = true;
                }
            }
            return IntPtr.Zero;
        }

        private void ToggleMaximize()
        {
            window.WindowState = window.WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;
        }

        private void UpdateMaximizeGlyph()
        {
            bool maximized = window.WindowState == WindowState.Maximized;
            if (maxGlyph != null) maxGlyph.Visibility = maximized ? Visibility.Collapsed : Visibility.Visible;
            if (restoreGlyph != null) restoreGlyph.Visibility = maximized ? Visibility.Visible : Visibility.Collapsed;
            maxButton.ToolTip = maximized ? "还原" : "最大化";
        }

        private void ToggleSidebar()
        {
            sidebarCollapsed = !sidebarCollapsed;
            SaveSettings();
            ApplySidebarVisual(true);
        }

        private void ApplySidebarVisual(bool animate)
        {
            if (sidebarHost == null) return;
            double targetWidth = sidebarCollapsed ? 64 : 184;
            Visibility textVis = sidebarCollapsed ? Visibility.Collapsed : Visibility.Visible;

            if (brandArea != null) brandArea.Visibility = textVis;
            if (sidebarToggleButton != null)
                sidebarToggleButton.HorizontalAlignment = sidebarCollapsed ? HorizontalAlignment.Center : HorizontalAlignment.Right;
            if (batteryNavLabel != null) batteryNavLabel.Visibility = textVis;
            if (deviceNavLabel != null) deviceNavLabel.Visibility = textVis;
            if (settingsNavLabel != null) settingsNavLabel.Visibility = textVis;
            if (railRefreshText != null) railRefreshText.Visibility = textVis;
            if (sidebarFooterStack != null)
                sidebarFooterStack.HorizontalAlignment = sidebarCollapsed ? HorizontalAlignment.Center : HorizontalAlignment.Left;
            if (sidebarFooterCard != null)
                sidebarFooterCard.Padding = sidebarCollapsed ? new Thickness(0, 10, 0, 10) : new Thickness(11, 8, 11, 8);

            if (animate)
            {
                var anim = FluentMotion.SplineAnim(null, targetWidth, 230, FluentMotion.FastOutSlowIn, 0);
                anim.Completed += (s, e) => UpdateCardLayout();
                sidebarHost.BeginAnimation(FrameworkElement.WidthProperty, anim);

                if (!sidebarCollapsed)
                {
                    if (brandArea != null) FluentMotion.AnimateDecelerate(brandArea, UIElement.OpacityProperty, 0.0, 1.0, 200, 60);
                    if (batteryNavLabel != null) FluentMotion.AnimateDecelerate(batteryNavLabel, UIElement.OpacityProperty, 0.0, 1.0, 200, 50);
                    if (deviceNavLabel != null) FluentMotion.AnimateDecelerate(deviceNavLabel, UIElement.OpacityProperty, 0.0, 1.0, 200, 65);
                    if (settingsNavLabel != null) FluentMotion.AnimateDecelerate(settingsNavLabel, UIElement.OpacityProperty, 0.0, 1.0, 200, 80);
                    if (railRefreshText != null) FluentMotion.AnimateDecelerate(railRefreshText, UIElement.OpacityProperty, 0.0, 1.0, 200, 70);
                }
            }
            else
            {
                sidebarHost.BeginAnimation(FrameworkElement.WidthProperty, null);
                sidebarHost.Width = targetWidth;
            }
        }

        public void ActivateFromSecondInstance()
        {
            if (window == null || exiting || restarting) return;
            try
            {
                window.Dispatcher.BeginInvoke(new Action(() =>
                {
                    if (!exiting && !restarting) ShowMainWindow();
                }));
            }
            catch { }
        }

        private void ShowMainWindow()
        {
            if (window == null || exiting) return;
            try
            {
                trimCancelled = true;
                trimTimer.Stop();
                if (!showingSettings)
                {
                    if (showingDevices) { if (inventoryDirty) RenderInventory(lastInventory); }
                    else { if (cardsDirty) RenderCards(lastReadings); }
                }
                window.Show();
                if (window.WindowState == WindowState.Minimized) window.WindowState = WindowState.Normal;
                window.Activate();
                window.Topmost = true; window.Topmost = false;
                window.Focus();
                if (!showingSettings && !showingDevices) cardScroll.Dispatcher.BeginInvoke(new Action(UpdateCardLayout));
            }
            catch (Exception ex) { Log.Debug("Show main window failed: " + ex.Message); }
        }

        private void HideToTray()
        {
            window.Hide();
            cardPanel.Children.Clear();
            inventoryPanel.Children.Clear();
            cardsDirty = true;
            inventoryDirty = true;
            trimTimer.Stop();
            trimTimer.Start();
            if (tray != null) tray.ShowBalloonOnce();
            if (taskbarWidget != null) taskbarWidget.OnMainWindowHidden();
        }

        private bool RestartAsAdministrator()
        {
            restarting = true;
            bool released = SingleInstance.ReleaseForRestart();
            try
            {
                string exe = System.Reflection.Assembly.GetExecutingAssembly().Location;
                var info = new ProcessStartInfo();
                info.FileName = exe;
                info.WorkingDirectory = System.IO.Path.GetDirectoryName(exe);
                info.UseShellExecute = true;
                info.Verb = "runas";
                string[] args = Environment.GetCommandLineArgs();
                var raw = new List<string>();
                for (int i = 1; i < args.Length; i++) raw.Add(args[i]);
                string[] filtered = StartupManager.StripAutoStartFlags(raw.ToArray());
                var parts = new List<string>();
                for (int i = 0; i < filtered.Length; i++)
                {
                    string arg = filtered[i];
                    if (arg.IndexOf(' ') >= 0) arg = "\"" + arg.Replace("\"", "\\\"") + "\"";
                    parts.Add(arg);
                }
                if (parts.Count > 0) info.Arguments = string.Join(" ", parts.ToArray());
                Process.Start(info);
                Log.Info("Restarted with administrator rights");
                ExitApplication();
                return true;
            }
            catch (Win32Exception ex)
            {
                restarting = false;
                if (released) SingleInstance.ReacquireAfterFailedRestart();
                ShowToast(ex.NativeErrorCode == 1223 ? "已取消管理员启动，继续低权限模式" : "无法以管理员身份重启：" + ex.Message);
            }
            catch (Exception ex)
            {
                restarting = false;
                if (released) SingleInstance.ReacquireAfterFailedRestart();
                Log.Error("Administrator restart failed: " + ex);
                ShowToast("无法以管理员身份重启");
            }
            return false;
        }

        private void ExitApplication()
        {
            if (exiting) return;
            exiting = true;
            CleanupResources();
            try { if (window != null) window.Close(); } catch { }
            try { if (Application.Current != null) Application.Current.Shutdown(); } catch { }
        }

        public void PrepareSystemExit() { exiting = true; CleanupResources(); }

        private void Window_Closing(object sender, CancelEventArgs e)
        {
            if (exiting || tray == null || !trayEnabled)
            {
                if (tray != null) { tray.Dispose(); tray = null; }
                return;
            }
            if (closeAction == 1) { e.Cancel = true; HideToTray(); return; }
            if (closeAction == 2)
            {
                exiting = true;
                if (tray != null) { tray.Dispose(); tray = null; }
                e.Cancel = false;
                return;
            }
            e.Cancel = true;
            bool remember;
            CloseChoice choice = CloseConfirmWindow.Show(window, out remember);
            if (choice == CloseChoice.Cancel) return;
            if (remember)
            {
                closeAction = choice == CloseChoice.Tray ? 1 : 2;
                SaveSettings();
                RefreshSettingsState(false);
            }
            if (choice == CloseChoice.Tray) HideToTray();
            else
            {
                exiting = true;
                if (tray != null) { tray.Dispose(); tray = null; }
                e.Cancel = false;
            }
        }

        private void OnThemeChanged()
        {
            if (tray != null) tray.Update(lastConnectedReadings);
            if (taskbarWidget != null) taskbarWidget.RefreshTheme();
            cardsDirty = true;
            inventoryDirty = true;
            if (window == null || !window.IsVisible)
            {
                cardPanel.Children.Clear();
                inventoryPanel.Children.Clear();
                UpdateNavState(showingSettings ? 2 : (showingDevices ? 1 : 0), false);
            }
            else if (showingSettings) { cardPanel.Children.Clear(); inventoryPanel.Children.Clear(); UpdateNavState(2, false); }
            else if (showingDevices) { cardPanel.Children.Clear(); RenderInventory(lastInventory); UpdateNavState(1, false); }
            else { inventoryPanel.Children.Clear(); RenderCards(lastReadings); UpdateNavState(0, false); }
            UpdateThemeDots();
            UpdateSummary();
            RefreshSettingsState(false);
            UpdateInventoryFilterVisual(false);
        }

        private void SetThemeMode(ThemeMode mode)
        {
            ThemeManager.SetMode(mode);
            RefreshSettingsState(true);
            ShowToast(mode == ThemeMode.System ? "外观：跟随系统" : mode == ThemeMode.Light ? "外观：浅色" : "外观：深色");
        }

        private void SetAccentPreset(AccentPreset preset)
        {
            ThemeManager.SetAccent(preset);
            RefreshSettingsState(false);
            ShowToast("强调色：" + AccentLabel(preset));
        }

        private static string AccentLabel(AccentPreset preset)
        {
            switch (preset)
            {
                case AccentPreset.Yellow: return "琥珀橙";
                case AccentPreset.Green: return "薄荷绿";
                case AccentPreset.Pink: return "樱花粉";
                default: return "曜石蓝";
            }
        }

        private static void ApplyAccentChipState(Button button, bool active)
        {
            if (button == null) return;
            button.Background = active ? Theme.Pill : Theme.CardHigh;
            button.Foreground = active ? Theme.PillForeground : Theme.Secondary;
            button.FontWeight = active ? FontWeights.SemiBold : FontWeights.Normal;
            button.BorderBrush = active ? Theme.Accent : Brushes.Transparent;
        }

        private void UpdateSegmentGroup(Border thumb, TranslateTransform slide, Button[] options, int activeIndex, bool animate)
        {
            if (options == null || options.Length == 0) return;
            if (activeIndex < 0 || activeIndex >= options.Length) activeIndex = 0;

            for (int i = 0; i < options.Length; i++)
            {
                if (options[i] == null) continue;
                bool active = i == activeIndex;
                options[i].Foreground = active ? Theme.SegmentThumbFg : Theme.Secondary;
                options[i].FontWeight = active ? FontWeights.SemiBold : FontWeights.Normal;
            }

            Button target = options[activeIndex];
            if (target == null || thumb == null || slide == null) return;

            Action place = () =>
            {
                if (target.ActualWidth <= 0) return;
                FrameworkElement container = VisualTreeHelper.GetParent(thumb) as FrameworkElement;
                if (container == null) return;
                try
                {
                    Point pos = target.TranslatePoint(new Point(0, 0), container);
                    FluentMotion.AnimateSegmentThumb(thumb, slide, pos.X, target.ActualWidth, animate);
                }
                catch { }
            };

            if (target.ActualWidth > 0) place();
            else window.Dispatcher.BeginInvoke(new Action(() =>
            {
                if (target.ActualWidth <= 0) return;
                FrameworkElement container = VisualTreeHelper.GetParent(thumb) as FrameworkElement;
                if (container == null) return;
                try
                {
                    Point pos = target.TranslatePoint(new Point(0, 0), container);
                    FluentMotion.AnimateSegmentThumb(thumb, slide, pos.X, target.ActualWidth, false);
                }
                catch { }
            }), DispatcherPriority.Loaded);
        }

        private void SetInventoryFilterMode(bool supportedOnly, bool animate)
        {
            inventoryOnlySupported = supportedOnly;
            UpdateInventoryFilterVisual(animate);
            if (showingDevices) RenderInventory(lastInventory);
        }

        private void UpdateInventoryFilterVisual(bool animate)
        {
            UpdateSegmentGroup(invFilterThumb, invFilterSlide,
                new Button[] { invFilterAllButton, invFilterSupportedButton },
                inventoryOnlySupported ? 1 : 0, animate);
        }

        private void UpdateThemeDots()
        {
            summaryDot.Fill = SummaryDotBrush();
            footerDot.Fill = lastConnectedReadings.Count == 0 ? Theme.Muted : Theme.Success;
        }

        private Brush SummaryDotBrush()
        {
            if (lastConnectedReadings.Count == 0) return Theme.Muted;
            var withLevel = lastConnectedReadings.Where(r => r.Percent.HasValue).ToList();
            if (withLevel.Count > 0)
            {
                int min = withLevel.Min(r => r.Percent.Value);
                return min <= 15 ? Theme.Danger : min <= 35 ? Theme.Warn : Theme.Success;
            }
            return lastConnectedReadings.All(r => r.Asleep) ? Theme.Warn : Theme.Muted;
        }

        private void LoadSettings()
        {
            object value = ReadSetting("RefreshSeconds");
            if (value is int)
            {
                int seconds = (int)value;
                if (seconds == 0 || seconds == 30 || seconds == 60 || seconds == 300) refreshSeconds = seconds;
            }
            if (refreshSeconds > 0) refreshTimer.Interval = TimeSpan.FromSeconds(refreshSeconds);
            object trayValue = ReadSetting("TrayEnabled");
            if (trayValue is int) trayEnabled = (int)trayValue != 0;
            object hoverValue = ReadSetting("TrayHover");
            if (hoverValue is int) hoverEnabled = (int)hoverValue != 0;
            object closeValue = ReadSetting("CloseAction");
            if (closeValue is int)
            {
                int action = (int)closeValue;
                if (action >= 0 && action <= 2) closeAction = action;
            }
            if (lowIntegrity || !trayEnabled) closeAction = 2;
            object taskbarValue = ReadSetting("TaskbarMode");
            if (taskbarValue is int)
            {
                int mode = (int)taskbarValue;
                if (mode >= 0 && mode <= 1) taskbarMode = mode;
            }
            object posValue = ReadSetting("TaskbarPosition");
            if (posValue is int)
            {
                int pos = (int)posValue;
                if (pos >= TaskbarLayout.PositionAuto && pos <= TaskbarLayout.PositionRight) taskbarPosition = pos;
            }
            object normalColor = ReadSetting("TaskbarNormalColor");
            if (normalColor is int) taskbarNormalColor = FromArgb((int)normalColor);
            object warnColor = ReadSetting("TaskbarWarnColor");
            if (warnColor is int) taskbarWarnColor = FromArgb((int)warnColor);
            object dangerColor = ReadSetting("TaskbarDangerColor");
            if (dangerColor is int) taskbarDangerColor = FromArgb((int)dangerColor);
            object styleValue = ReadSetting("TaskbarStyle");
            if (styleValue is int)
            {
                int st = (int)styleValue;
                if (st == TaskbarLayout.StyleName || st == TaskbarLayout.StyleRing) taskbarStyle = st;
            }
            taskbarBackground = TaskbarLayout.ResolveBackgroundSetting(
                ReadSetting("TaskbarBackground"), ReadSetting("TaskbarHighContrast"));
            object collapsed = ReadSetting("SidebarCollapsed");
            if (collapsed is int) sidebarCollapsed = (int)collapsed != 0;
        }

        private static int ToArgb(Color color) { return (color.A << 24) | (color.R << 16) | (color.G << 8) | color.B; }
        private static Color FromArgb(int argb) { unchecked { return Color.FromArgb((byte)(argb >> 24), (byte)(argb >> 16), (byte)(argb >> 8), (byte)argb); } }

        private static object ReadSetting(string name)
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(Program.RegistryRoot))
                {
                    if (key != null) return key.GetValue(name);
                }
            }
            catch { }
            return null;
        }

        private void SaveSettings()
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.CreateSubKey(Program.RegistryRoot))
                {
                    if (key != null)
                    {
                        key.SetValue("RefreshSeconds", refreshSeconds);
                        key.SetValue("TrayEnabled", trayEnabled ? 1 : 0);
                        key.SetValue("TrayHover", hoverEnabled ? 1 : 0);
                        key.SetValue("CloseAction", closeAction);
                        key.SetValue("TaskbarMode", taskbarMode);
                        key.SetValue("TaskbarPosition", taskbarPosition);
                        key.SetValue("TaskbarNormalColor", ToArgb(taskbarNormalColor));
                        key.SetValue("TaskbarWarnColor", ToArgb(taskbarWarnColor));
                        key.SetValue("TaskbarDangerColor", ToArgb(taskbarDangerColor));
                        key.SetValue("TaskbarStyle", taskbarStyle);
                        key.SetValue("TaskbarBackground", taskbarBackground);
                        key.SetValue("TaskbarHighContrast", taskbarBackground == TaskbarLayout.BackgroundHighContrast ? 1 : 0);
                        key.SetValue("SidebarCollapsed", sidebarCollapsed ? 1 : 0);
                    }
                }
            }
            catch { }
        }

        private void SetRefreshSeconds(int seconds)
        {
            refreshSeconds = seconds;
            SaveSettings();
            refreshTimer.Stop();
            if (refreshSeconds > 0) { refreshTimer.Interval = TimeSpan.FromSeconds(refreshSeconds); refreshTimer.Start(); }
            RefreshSettingsState(true);
            UpdateRefreshBadges();
            UpdateFooterStatus();
            ShowToast(refreshSeconds == 0 ? "已关闭自动刷新" : "自动刷新：" + AutoLabel());
        }

        private void UpdateRefreshBadges()
        {
            string label = AutoLabel();
            if (railRefreshText != null && !demoMode)
                railRefreshText.Text = refreshSeconds == 0 ? "手动" : label + " 自动";
            if (scanRateBadge != null) scanRateBadge.Text = refreshSeconds == 0 ? "手动" : label;
        }

        private void SetAutoStart(bool enabled)
        {
            if (demoMode)
            {
                demoAutoStart = enabled;
                RefreshSettingsState(false);
                ShowToast(enabled ? "演示模式：已模拟开启开机自启" : "演示模式：已模拟关闭开机自启");
                return;
            }
            if (lowIntegrity)
            {
                RefreshSettingsState(false);
                ShowToast("低权限运行，无法修改开机启动项");
                return;
            }
            string error;
            if (!StartupManager.SetEnabled(enabled, out error))
            {
                RefreshSettingsState(false);
                ShowToast("开机自启设置失败：" + (string.IsNullOrEmpty(error) ? "请检查权限" : error));
                return;
            }
            RefreshSettingsState(false);
            if (enabled)
                ShowToast(trayEnabled ? "已开启开机自启（登录时静默驻留托盘）" : "已开启开机自启（托盘关闭时将显示主窗口）");
            else
                ShowToast("已关闭开机自启");
        }

        private void SetTrayEnabled(bool enabled)
        {
            if (lowIntegrity) { ShowToast("低权限运行，托盘不可用"); return; }
            trayEnabled = enabled;
            if (!enabled && closeAction != 2) closeAction = 2;
            SaveSettings();
            if (!enabled) { if (tray != null) { tray.Dispose(); tray = null; } }
            else CreateTray();
            RefreshSettingsState(true);
            UpdateRefreshBadges();
            UpdateFooterStatus();
            ShowToast(enabled ? "托盘图标已开启" : "托盘图标已关闭");
        }

        private void UpdateFooterStatus()
        {
            if (demoMode || sidebarFooterCard == null) return;
            string refreshText = refreshSeconds == 0 ? "手动刷新" : AutoLabel() + " 自动刷新";
            if (lowIntegrity) sidebarFooterCard.ToolTip = "低权限 · 托盘不可用 · " + refreshText;
            else if (!trayEnabled) sidebarFooterCard.ToolTip = "托盘已关闭 · " + refreshText;
            else sidebarFooterCard.ToolTip = (tray == null ? "托盘不可用" : "托盘后台常驻") + " · " + refreshText;
        }

        private void SetHoverEnabled(bool enabled)
        {
            hoverEnabled = enabled;
            SaveSettings();
            if (tray != null) tray.HoverEnabled = enabled;
            RefreshSettingsState(false);
            ShowToast(enabled ? "悬停卡片已开启" : "悬停卡片已关闭");
        }

        private void SetCloseAction(int action)
        {
            if (action == 1 && (!trayEnabled || lowIntegrity)) { ShowToast("托盘不可用，无法选择关闭到托盘"); return; }
            closeAction = action;
            SaveSettings();
            RefreshSettingsState(true);
            ShowToast(action == 0 ? "关闭窗口时：每次询问" : action == 1 ? "关闭窗口时：关闭到托盘" : "关闭窗口时：直接退出");
        }

        private void RefreshSettingsState(bool animate)
        {
            if (themeSystemOption == null) return;
            int themeIdx = ThemeManager.Mode == ThemeMode.System ? 0 : ThemeManager.Mode == ThemeMode.Light ? 1 : 2;
            UpdateSegmentGroup(themeSegThumb, themeSegSlide,
                new Button[] { themeSystemOption, themeLightOption, themeDarkOption }, themeIdx, animate);

            ApplyAccentChipState(accentBlueOption, ThemeManager.Accent == AccentPreset.Blue);
            ApplyAccentChipState(accentYellowOption, ThemeManager.Accent == AccentPreset.Yellow);
            ApplyAccentChipState(accentGreenOption, ThemeManager.Accent == AccentPreset.Green);
            ApplyAccentChipState(accentPinkOption, ThemeManager.Accent == AccentPreset.Pink);

            int refreshIdx = refreshSeconds == 30 ? 0 : refreshSeconds == 60 ? 1 : refreshSeconds == 300 ? 2 : 3;
            UpdateSegmentGroup(refreshSegThumb, refreshSegSlide,
                new Button[] { refresh30Option, refresh60Option, refresh300Option, refreshOffOption }, refreshIdx, animate);

            if (autoStartSwitch != null)
            {
                autoStartStatus = demoMode
                    ? (demoAutoStart ? AutoStartStatus.Enabled : AutoStartStatus.Disabled)
                    : StartupManager.GetStatus();
                bool canEditAutoStart = demoMode || !lowIntegrity;
                autoStartSwitch.IsEnabled = canEditAutoStart;
                autoStartSwitch.IsChecked = autoStartStatus == AutoStartStatus.Enabled;
                string hint = BuildAutoStartHint(autoStartStatus, trayEnabled, lowIntegrity, demoMode);
                autoStartSwitch.ToolTip = hint;
                if (autoStartHintText != null) autoStartHintText.Text = hint;
            }

            if (lowIntegrity)
            {
                trayEnabledSwitch.IsChecked = false;
                trayEnabledSwitch.IsEnabled = false;
                trayEnabledSwitch.ToolTip = "低权限运行，托盘不可用";
            }
            else
            {
                trayEnabledSwitch.IsEnabled = true;
                trayEnabledSwitch.IsChecked = trayEnabled;
                trayEnabledSwitch.ToolTip = "显示或隐藏系统托盘电池图标";
            }
            bool hoverAvailable = trayEnabled && !lowIntegrity;
            hoverEnabledSwitch.IsEnabled = hoverAvailable;
            hoverEnabledSwitch.IsChecked = hoverEnabled && hoverAvailable;
            hoverEnabledSwitch.ToolTip = hoverAvailable ? "悬停显示电量卡片" : "需要先开启托盘图标";

            bool closeChoices = trayEnabled && !lowIntegrity;
            if (!closeChoices) closeAction = 2;
            closeAskOption.IsEnabled = closeChoices;
            closeTrayOption.IsEnabled = closeChoices;
            closeExitOption.IsEnabled = true;
            UpdateSegmentGroup(closeSegThumb, closeSegSlide,
                new Button[] { closeAskOption, closeTrayOption, closeExitOption }, closeAction, animate);

            taskbarEnabledSwitch.IsChecked = taskbarMode != 0;
            if (taskbarMode == 0) taskbarStatusText.Text = "已关闭";
            UpdateSegmentGroup(taskbarStyleSegThumb, taskbarStyleSegSlide,
                new Button[] { taskbarStyleNameOption, taskbarStyleRingOption }, taskbarStyle, animate);
            UpdateSegmentGroup(taskbarBgSegThumb, taskbarBgSegSlide,
                new Button[] { taskbarBgHcOption, taskbarBgThemeOption, taskbarBgTransparentOption }, taskbarBackground, animate);
            UpdateSegmentGroup(taskbarPosSegThumb, taskbarPosSegSlide,
                new Button[] { taskbarPosAutoOption, taskbarPosLeftOption, taskbarPosRightOption }, taskbarPosition, animate);
            settingsElevateButton.Visibility = lowIntegrity ? Visibility.Visible : Visibility.Collapsed;
            UpdateRefreshBadges();
            RefreshTaskbarColorButtons();
        }

        private void SetTaskbarMode(int mode)
        {
            taskbarMode = mode;
            SaveSettings();
            if (taskbarWidget == null) taskbarWidget = new TaskbarWidgetController(SetTaskbarStatus);
            ApplyTaskbarColors();
            taskbarWidget.SetPosition(taskbarPosition);
            taskbarWidget.Update(lastConnectedReadings);
            taskbarWidget.SetMode(mode);
            RefreshSettingsState(false);
            RenderCards(lastReadings);
            ShowToast(mode == 0 ? "任务栏电量条已关闭" : "任务栏电量条已开启");
        }

        private void SetTaskbarPosition(int pos)
        {
            if (pos < TaskbarLayout.PositionAuto || pos > TaskbarLayout.PositionRight)
                pos = TaskbarLayout.PositionAuto;
            taskbarPosition = pos;
            SaveSettings();
            if (taskbarWidget != null) taskbarWidget.SetPosition(pos);
            RefreshSettingsState(true);
            ShowToast(pos == TaskbarLayout.PositionLeft ? "任务栏显示位置：左侧"
                : pos == TaskbarLayout.PositionRight ? "任务栏显示位置：右侧"
                : "任务栏显示位置：自动");
        }

        private void SetTaskbarStyle(int style)
        {
            int next = style == TaskbarLayout.StyleRing ? TaskbarLayout.StyleRing : TaskbarLayout.StyleName;
            taskbarStyle = next;
            SaveSettings();
            if (taskbarWidget != null) taskbarWidget.SetStyle(next);
            RefreshSettingsState(true);
            ShowToast(next == TaskbarLayout.StyleRing ? "任务栏样式：圆环" : "任务栏样式：名称");
        }

        private void SetTaskbarBackground(int bg)
        {
            if (bg < TaskbarLayout.BackgroundHighContrast || bg > TaskbarLayout.BackgroundTransparent)
                bg = TaskbarLayout.BackgroundHighContrast;
            taskbarBackground = bg;
            SaveSettings();
            if (taskbarWidget != null) taskbarWidget.SetBackground(bg);
            RefreshSettingsState(true);
            ShowToast(bg == TaskbarLayout.BackgroundTransparent ? "任务栏背景：透明无底"
                : bg == TaskbarLayout.BackgroundTheme ? "任务栏背景：跟随主题"
                : "任务栏背景：高对比");
        }

        private void SetTaskbarStatus(string text) { if (taskbarStatusText != null) taskbarStatusText.Text = text; }

        private void ApplyTaskbarColors()
        {
            if (taskbarWidget != null)
            {
                taskbarWidget.SetStyle(taskbarStyle);
                taskbarWidget.SetBackground(taskbarBackground);
                taskbarWidget.SetColors(taskbarNormalColor, taskbarWarnColor, taskbarDangerColor);
            }
            RefreshTaskbarColorButtons();
        }

        private void RefreshTaskbarColorButtons()
        {
            if (taskbarNormalColorButton == null) return;
            StyleColorButton(taskbarNormalColorButton, taskbarNormalColor);
            StyleColorButton(taskbarWarnColorButton, taskbarWarnColor);
            StyleColorButton(taskbarDangerColorButton, taskbarDangerColor);
        }

        private static void StyleColorButton(Button button, Color color)
        {
            var bg = new SolidColorBrush(color); bg.Freeze();
            var border = new SolidColorBrush(DarkenColor(color, 0.78)); border.Freeze();
            button.Background = bg;
            button.BorderBrush = border;
            button.BorderThickness = new Thickness(1);
            double luminance = (0.299 * color.R + 0.587 * color.G + 0.114 * color.B) / 255.0;
            button.Foreground = luminance > 0.55 ? Brushes.Black : Brushes.White;
        }

        private static Color DarkenColor(Color color, double factor)
        {
            return Color.FromRgb(
                (byte)Math.Max(0, Math.Min(255, color.R * factor)),
                (byte)Math.Max(0, Math.Min(255, color.G * factor)),
                (byte)Math.Max(0, Math.Min(255, color.B * factor)));
        }

        private void PickTaskbarColor(int kind)
        {
            Color current = kind == 0 ? taskbarNormalColor : kind == 1 ? taskbarWarnColor : taskbarDangerColor;
            IntPtr ownerHwnd = new WindowInteropHelper(window).Handle;
            Color picked;
            if (!Win32Helper.PickColor(ownerHwnd, current, out picked)) return;
            if (kind == 0) taskbarNormalColor = picked;
            else if (kind == 1) taskbarWarnColor = picked;
            else taskbarDangerColor = picked;
            SaveSettings();
            ApplyTaskbarColors();
            ShowToast(kind == 0 ? "任务栏正常电量颜色已更新" : kind == 1 ? "任务栏偏低电量颜色已更新" : "任务栏低电量颜色已更新");
        }

        private void ResetTaskbarColors()
        {
            taskbarNormalColor = Color.FromRgb(0x4A, 0xDE, 0x80);
            taskbarWarnColor = Color.FromRgb(0xFB, 0xBF, 0x24);
            taskbarDangerColor = Color.FromRgb(0xF8, 0x71, 0x71);
            SaveSettings();
            ApplyTaskbarColors();
            ShowToast("任务栏状态颜色已恢复默认");
        }

        private string AutoLabel()
        {
            if (refreshSeconds == 30) return "30s";
            if (refreshSeconds == 60) return "60s";
            if (refreshSeconds == 300) return "5m";
            return "关闭";
        }

        private void Scan()
        {
            Scan(true);
        }

        private void Scan(bool forceBluetoothRefresh)
        {
            if (scanning) return;
            scanning = true;
            checkDoneTimer.Stop();
            ResetRefreshCheckIcon();
            refreshButton.IsEnabled = false;
            if (heroScanButton != null) heroScanButton.IsEnabled = false;
            StartRefreshSpin();

            summaryValue.Text = "…";
            summaryText.Text = "正在扫描";
            if (heroStatusBadgeText != null) heroStatusBadgeText.Text = "扫描中";
            if (heroStatusBadge != null) heroStatusBadge.Background = Theme.WarnBg;
            if (heroStatusBadgeText != null) heroStatusBadgeText.Foreground = Theme.Warn;
            summaryDot.Fill = Theme.Warn;
            summaryFocusValue.Text = "—";
            summaryFocusValue.Foreground = Theme.Text;
            summaryDetail.Text = "扫描中…";
            if (railRefreshText != null) railRefreshText.Text = "扫描中…";
            footerDot.Fill = Theme.Warn;

            Task.Factory.StartNew(() =>
            {
                try { return Scanner.Scan(forceBluetoothRefresh); }
                catch (Exception ex)
                {
                    Log.Error("Scan crashed: " + ex);
                    var failed = new ScanResult();
                    failed.Error = ex.Message;
                    return failed;
                }
            }).ContinueWith(t =>
            {
                if (exiting || window == null) return;
                try
                {
                    window.Dispatcher.BeginInvoke(new Action(() =>
                    {
                        if (exiting) return;
                        ApplyResult(t.Result);
                        if (!exiting && refreshSeconds > 0 && !refreshTimer.IsEnabled) refreshTimer.Start();
                    }));
                }
                catch { }
            });
        }

        private void StartRefreshSpin()
        {
            if (refreshRotate == null) return;
            var spin = new DoubleAnimation(0, 360, TimeSpan.FromMilliseconds(720));
            spin.RepeatBehavior = RepeatBehavior.Forever;
            refreshRotate.BeginAnimation(RotateTransform.AngleProperty, spin);
        }

        private void StopRefreshSpin()
        {
            if (refreshRotate == null) return;
            refreshRotate.BeginAnimation(RotateTransform.AngleProperty, null);
            refreshRotate.Angle = 0;
        }

        private void FlashRefreshDone()
        {
            if (refreshSpinBox != null) refreshSpinBox.Visibility = Visibility.Collapsed;
            if (refreshCheckBox != null) refreshCheckBox.Visibility = Visibility.Visible;
            if (refreshButton != null) refreshButton.Background = Theme.Success;
            FluentMotion.AnimatePulse(refreshPulseScale, 1.15);
            checkDoneTimer.Stop();
            checkDoneTimer.Start();
        }

        private void ResetRefreshCheckIcon()
        {
            if (refreshCheckBox != null) refreshCheckBox.Visibility = Visibility.Collapsed;
            if (refreshSpinBox != null) refreshSpinBox.Visibility = Visibility.Visible;
            if (refreshButton != null) refreshButton.ClearValue(Control.BackgroundProperty);
        }

        private void ApplyResult(ScanResult result)
        {
            if (exiting) return;
            scanning = false;
            refreshButton.IsEnabled = true;
            if (heroScanButton != null) heroScanButton.IsEnabled = true;
            StopRefreshSpin();

            if (result == null) { ShowToast("扫描失败"); return; }
            if (!string.IsNullOrEmpty(result.Error))
            {
                summaryValue.Text = "!";
                summaryText.Text = "扫描失败";
                if (heroStatusBadge != null) heroStatusBadge.Background = Theme.DangerBg;
                if (heroStatusBadgeText != null) { heroStatusBadgeText.Text = "异常"; heroStatusBadgeText.Foreground = Theme.Danger; }
                summaryFocusValue.Text = "—";
                summaryFocusValue.Foreground = Theme.Danger;
                summaryDetail.Text = result.Error;
                summaryDot.Fill = Theme.Danger;
                if (railRefreshText != null) railRefreshText.Text = "扫描失败";
                footerDot.Fill = Theme.Danger;
                ShowToast("扫描失败：" + result.Error);
                return;
            }

            lastUpdate = DateTime.Now;
            lastHidCount = result.HidCount;
            lastConnectedReadings = result.Readings;
            if (!demoMode)
            {
                DateTime nowUtc = DateTime.UtcNow;
                ChargeHistory.Store.Observe(result.Readings, nowUtc);
                BatteryUsage.Store.Observe(result.Readings, nowUtc);
                foreach (DeviceReading reading in result.Readings) BatteryCache.Apply(reading);
                BatteryCache.Save();
            }

            List<DeviceReading> display = result.Readings;
            if (!demoMode)
            {
                try { display = DeviceHistory.Merge(result.Readings); }
                catch (Exception ex) { Log.Error("Device history merge failed: " + ex); display = result.Readings; }
            }

            lastReadings = display;
            lastInventory = result.Inventory;
            inventoryCount.Text = "· " + result.Inventory.Count + " 个接口";
            if (tray != null) tray.Update(result.Readings);
            if (taskbarWidget != null) taskbarWidget.Update(result.Readings);

            if (window.IsVisible && !showingDevices && !showingSettings) RenderCards(display);
            else cardsDirty = true;
            if (window.IsVisible && showingDevices) RenderInventory(result.Inventory);
            else inventoryDirty = true;

            UpdateSummary();

            scanTimeText.Text = lastUpdate.ToString("HH:mm");
            scanSubText.Text = (result.HidCount + result.BluetoothCount) + " 个接口";
            UpdateRefreshBadges();
            footerDot.Fill = result.Readings.Count == 0 ? Theme.Muted : Theme.Success;
            if (!demoMode)
            {
                UpdateFooterStatus();
                FlashRefreshDone();
            }
        }

        private void UpdateSummary()
        {
            int connectedCount = lastConnectedReadings.Count;
            int historyCount = Math.Max(0, lastReadings.Count - connectedCount);
            if (connectedCount == 0)
            {
                summaryValue.Text = "0";
                summaryFocusValue.Text = "—";
                summaryFocusValue.Foreground = Theme.Muted;
                summaryDot.Fill = Theme.Muted;
                lastFocusPercent = -1;
                UpdateFocusMiniBar(false);
                if (heroStatusBadge != null) heroStatusBadge.Background = Theme.CardHigh;
                if (heroStatusBadgeText != null) { heroStatusBadgeText.Text = "待连接"; heroStatusBadgeText.Foreground = Theme.Secondary; }
                if (historyCount > 0)
                {
                    summaryText.Text = "台在线 · " + historyCount + " 历史";
                    summaryDetail.Text = "仅保留历史设备";
                }
                else
                {
                    summaryText.Text = "台在线";
                    summaryDetail.Text = lastHidCount == 0 ? "未找到接收器" : lastHidCount + " 个接口";
                }
                return;
            }

            int activeCount = lastConnectedReadings.Count(r => DevicePriority.IsLive(r));
            int standbyCount = connectedCount - activeCount;
            summaryValue.Text = activeCount.ToString(CultureInfo.InvariantCulture);
            var summaryParts = new List<string>();
            summaryParts.Add("台在线");
            if (standbyCount > 0) summaryParts.Add(standbyCount + " 待机");
            if (historyCount > 0) summaryParts.Add(historyCount + " 历史");
            summaryText.Text = string.Join(" · ", summaryParts.ToArray());

            int liveWithLevel = lastConnectedReadings.Count(r => DevicePriority.IsLive(r) && r.Percent.HasValue);
            int withLevel = lastConnectedReadings.Count(r => r.Percent.HasValue);
            int asleepCount = lastConnectedReadings.Count(r => r.Asleep);

            if (liveWithLevel >= 1)
            {
                DeviceReading lowest = DevicePriority.Primary(lastConnectedReadings)
                    ?? lastConnectedReadings.Where(r => DevicePriority.IsLive(r) && r.Percent.HasValue).OrderBy(r => r.Percent.Value).First();
                int level = lowest.Percent.Value;
                lastFocusPercent = level;
                Brush levelBrush = level <= 15 ? Theme.Danger : level <= 35 ? Theme.Warn : Theme.Success;
                summaryFocusValue.Text = level + "%";
                summaryFocusValue.Foreground = levelBrush;
                summaryDetail.Text = lowest.Name;
                summaryDot.Fill = levelBrush;
                if (summaryFocusBarFill != null) summaryFocusBarFill.Background = levelBrush;
                UpdateFocusMiniBar(true);

                if (heroStatusBadge != null && heroStatusBadgeText != null)
                {
                    if (level <= 15)
                    {
                        heroStatusBadge.Background = Theme.DangerBg;
                        heroStatusBadgeText.Text = "低电量提醒";
                        heroStatusBadgeText.Foreground = Theme.Danger;
                    }
                    else if (level <= 35)
                    {
                        heroStatusBadge.Background = Theme.WarnBg;
                        heroStatusBadgeText.Text = "留意电量";
                        heroStatusBadgeText.Foreground = Theme.Warn;
                    }
                    else
                    {
                        heroStatusBadge.Background = Theme.SuccessBg;
                        heroStatusBadgeText.Text = "状态良好";
                        heroStatusBadgeText.Foreground = Theme.SuccessFg;
                    }
                }
            }
            else if (withLevel >= 1)
            {
                DeviceReading cached = DevicePriority.Primary(lastConnectedReadings)
                    ?? lastConnectedReadings.Where(r => r.Percent.HasValue).OrderBy(r => r.Percent.Value).First();
                int level = cached.Percent.Value;
                lastFocusPercent = level;
                summaryFocusValue.Text = level + "%";
                summaryFocusValue.Foreground = Theme.Muted;
                summaryDetail.Text = cached.Name + " · 上次读数";
                summaryDot.Fill = Theme.Muted;
                if (summaryFocusBarFill != null) summaryFocusBarFill.Background = Theme.Muted;
                UpdateFocusMiniBar(true);
                if (heroStatusBadge != null && heroStatusBadgeText != null)
                {
                    heroStatusBadge.Background = Theme.CardHigh;
                    heroStatusBadgeText.Text = asleepCount == connectedCount ? "休眠中" : "待机中";
                    heroStatusBadgeText.Foreground = Theme.Secondary;
                }
            }
            else if (asleepCount == connectedCount)
            {
                lastFocusPercent = -1;
                UpdateFocusMiniBar(false);
                summaryFocusValue.Text = "休眠";
                summaryFocusValue.Foreground = Theme.Warn;
                summaryDetail.Text = "设备均已休眠";
                summaryDot.Fill = Theme.Warn;
                if (heroStatusBadge != null && heroStatusBadgeText != null)
                {
                    heroStatusBadge.Background = Theme.WarnBg;
                    heroStatusBadgeText.Text = "休眠中";
                    heroStatusBadgeText.Foreground = Theme.Warn;
                }
            }
            else
            {
                lastFocusPercent = -1;
                UpdateFocusMiniBar(false);
                summaryFocusValue.Text = "—";
                summaryFocusValue.Foreground = Theme.Warn;
                summaryDetail.Text = "暂未读到实时电量";
                summaryDot.Fill = Theme.Warn;
                if (heroStatusBadge != null && heroStatusBadgeText != null)
                {
                    heroStatusBadge.Background = Theme.CardHigh;
                    heroStatusBadgeText.Text = "等待上报";
                    heroStatusBadgeText.Foreground = Theme.Secondary;
                }
            }
        }

        private void UpdateFocusMiniBar(bool animate)
        {
            if (summaryFocusBarTrack == null || summaryFocusBarFill == null) return;
            double trackW = summaryFocusBarTrack.ActualWidth;
            if (trackW <= 0) return;
            double targetW = lastFocusPercent < 0
                ? 0
                : Math.Max(6.0, trackW * Math.Max(0.0, Math.Min(1.0, lastFocusPercent / 100.0)));
            if (animate)
                FluentMotion.AnimateDecelerate(summaryFocusBarFill, FrameworkElement.WidthProperty, null, targetW, 320, 0);
            else
            {
                summaryFocusBarFill.BeginAnimation(FrameworkElement.WidthProperty, null);
                summaryFocusBarFill.Width = targetW;
            }
        }

        private void ShowTab(bool devices)
        {
            bool changed = showingSettings || (showingDevices != devices);
            showingDevices = devices;
            showingSettings = false;
            settingsView.Visibility = Visibility.Collapsed;
            UpdateNavState(devices ? 1 : 0, changed);
            if (pageTitle != null) pageTitle.Text = devices ? "设备清单" : "仪表盘";
            if (refreshButton != null) refreshButton.Visibility = Visibility.Visible;
            if (headerActionDivider != null) headerActionDivider.Visibility = Visibility.Visible;
            if (devices)
            {
                if (inventoryDirty || (inventoryPanel.Children.Count == 0 && lastInventory.Count > 0))
                    RenderInventory(lastInventory);
                inventoryView.Visibility = Visibility.Visible;
                dashboardView.Visibility = Visibility.Collapsed;
                UpdateInventoryFilterVisual(false);
            }
            else
            {
                inventoryView.Visibility = Visibility.Collapsed;
                dashboardView.Visibility = Visibility.Visible;
                if (cardsDirty || (cardPanel.Children.Count == 0 && lastReadings.Count > 0))
                    RenderCards(lastReadings);
                bool empty = lastReadings.Count == 0;
                cardScroll.Visibility = empty ? Visibility.Collapsed : Visibility.Visible;
                emptyState.Visibility = empty ? Visibility.Visible : Visibility.Collapsed;
                cardScroll.Dispatcher.BeginInvoke(new Action(UpdateCardLayout), DispatcherPriority.Loaded);
                cardScroll.Dispatcher.BeginInvoke(new Action(UpdateCardLayout), DispatcherPriority.Render);
            }
            if (changed) FluentMotion.AnimatePageEntrance(contentHost, contentSlide, contentScale);
        }

        private void ShowSettings()
        {
            bool changed = !showingSettings;
            showingSettings = true;
            showingDevices = false;
            settingsView.Visibility = Visibility.Visible;
            inventoryView.Visibility = Visibility.Collapsed;
            dashboardView.Visibility = Visibility.Collapsed;
            if (pageTitle != null) pageTitle.Text = "设置";
            if (refreshButton != null) refreshButton.Visibility = Visibility.Collapsed;
            if (headerActionDivider != null) headerActionDivider.Visibility = Visibility.Collapsed;
            UpdateNavState(2, changed);
            RefreshSettingsState(false);
            if (changed) FluentMotion.AnimatePageEntrance(contentHost, contentSlide, contentScale);
        }

        private void UpdateNavState(int activeIndex, bool animate)
        {
            SetNavButtonState(batteryTab, batteryNavIcon, batteryNavLabel, activeIndex == 0);
            SetNavButtonState(deviceTab, deviceNavIcon, deviceNavLabel, activeIndex == 1);
            SetNavButtonState(settingsTab, settingsNavIcon, settingsNavLabel, activeIndex == 2);

            // Pitch per nav item: 40px height + 4px bottom margin = 44px
            double targetY = activeIndex * 44.0;
            FluentMotion.AnimateNavIndicator(navBarSlide, navBarScale, targetY, animate);
        }

        private static void SetNavButtonState(Button tab, Shape icon, TextBlock label, bool active)
        {
            if (tab != null) tab.Background = active ? Theme.RailActive : Brushes.Transparent;
            if (icon != null) icon.Stroke = active ? Theme.Text : Theme.Secondary;
            if (label != null)
            {
                label.Foreground = active ? Theme.Text : Theme.Secondary;
                label.FontWeight = active ? FontWeights.SemiBold : FontWeights.Normal;
            }
        }

        private void CopyDiagnostics()
        {
            if (lastInventory.Count == 0) { ShowToast("还没有可复制的设备信息"); return; }
            IEnumerable<InventoryRow> query = lastInventory;
            bool filtered = inventoryOnlySupported || !string.IsNullOrEmpty(inventoryFilter);
            if (inventoryOnlySupported) query = query.Where(r => r != null && r.IsSupported);
            if (!string.IsNullOrEmpty(inventoryFilter)) query = query.Where(r => MatchesFilter(r, inventoryFilter));
            List<InventoryRow> rows = query.ToList();
            if (rows.Count == 0) { rows = lastInventory; filtered = false; }

            var sb = new System.Text.StringBuilder();
            sb.AppendLine("DeskVolt 诊断信息");
            sb.AppendLine("时间：" + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
            sb.AppendLine("系统：" + Environment.OSVersion.VersionString + " / " + (Environment.Is64BitOperatingSystem ? "x64" : "x86"));
            sb.AppendLine("接口数：" + rows.Count + (filtered ? "（已筛选，总计 " + lastInventory.Count + "）" : ""));
            sb.AppendLine("========================================");
            foreach (InventoryRow row in rows)
            {
                sb.AppendLine(row.Detail);
                sb.AppendLine("----------------------------------------");
            }
            CopyText(sb.ToString(), filtered
                ? "已复制当前筛选的 " + rows.Count + " 条设备诊断信息"
                : "诊断信息已复制，可发给开发者适配新设备");
        }

        private void OpenDeviceRequest()
        {
            try
            {
                var info = new ProcessStartInfo();
                info.FileName = Program.DeviceRequestUrl;
                info.UseShellExecute = true;
                Process.Start(info);
                ShowToast("已打开设备适配表单，请附上诊断信息");
            }
            catch (Exception ex)
            {
                Log.Error("Open device request failed: " + ex.Message);
                ShowToast("无法打开浏览器，请手动访问 GitHub Issues");
            }
        }

        private void CopyText(string text, string message)
        {
            string safe = text ?? "";
            IntPtr ownerHwnd = window != null ? new WindowInteropHelper(window).Handle : IntPtr.Zero;
            string win32Err;
            if (Win32Helper.TrySetClipboardText(ownerHwnd, safe, out win32Err))
            {
                ShowToast(message);
                return;
            }
            try
            {
                Clipboard.SetDataObject(safe, true);
                ShowToast(message);
                return;
            }
            catch (Exception ex)
            {
                Log.Error("Clipboard failed (" + win32Err + "): " + ex.Message);
            }
            try
            {
                string logDir = Log.LogDirectory;
                if (!string.IsNullOrEmpty(logDir))
                {
                    Directory.CreateDirectory(logDir);
                    string fallbackPath = System.IO.Path.Combine(logDir, "diagnostics.txt");
                    File.WriteAllText(fallbackPath, safe, System.Text.Encoding.UTF8);
                    ShowToast("剪贴板被占用，已保存到 logs\\diagnostics.txt");
                    return;
                }
            }
            catch (Exception ex)
            {
                Log.Error("Diagnostics fallback write failed: " + ex.Message);
                ShowToast("复制失败，请使用 DeskVolt.exe --dump 导出");
            }
        }

        private void ShowTrayHelp()
        {
            string text;
            if (lowIntegrity)
                text = "当前程序以低权限（Low Integrity）运行。\n\nWindows 会阻止低权限进程注册系统托盘图标。\n\n请点击「设置 → 工具与维护 → 以管理员身份重启」，或以管理员身份运行 DeskVolt.exe。";
            else if (!trayEnabled)
                text = "托盘图标已在「设置 → 系统托盘」中关闭。\n\n开启后，关闭主窗口会隐藏到托盘；关闭状态下关闭窗口会直接退出。";
            else if (tray == null)
                text = "托盘图标创建失败，关闭窗口会直接退出。\n\n请点击「设置 → 工具与维护 → 打开日志」查看 app.log，或尝试以管理员身份运行。";
            else
            {
                tray.EnsureVisible();
                tray.ShowStartupHint();
                text = "托盘图标已启用。\n\nWindows 11 默认会把新图标放进任务栏右下角的 ^ 隐藏图标区。\n\n1. 点击任务栏的 ^\n2. 找到 DeskVolt 的电池图标\n3. 把它拖到任务栏上";
            }
            MessageBox.Show(window, text, "托盘图标", MessageBoxButton.OK, MessageBoxImage.Information);
        }

        private void OpenExeFolder()
        {
            try { Process.Start("explorer.exe", "/select,\"" + System.Reflection.Assembly.GetExecutingAssembly().Location + "\""); }
            catch (Exception ex) { Log.Error("Open exe folder failed: " + ex.Message); ShowToast("无法打开文件夹"); }
        }

        private void OpenLog()
        {
            try
            {
                if (!string.IsNullOrEmpty(Log.LogPath) && File.Exists(Log.LogPath))
                    Process.Start("explorer.exe", "/select,\"" + Log.LogPath + "\"");
                else
                    Process.Start("explorer.exe", System.IO.Path.GetDirectoryName(Log.LogPath));
            }
            catch (Exception ex) { Log.Error("Open log failed: " + ex.Message); ShowToast("无法打开日志目录"); }
        }

        private void ShowToast(string message)
        {
            toastText.Text = message;
            toast.BeginAnimation(UIElement.OpacityProperty, null);
            FluentMotion.AnimateDecelerate(toast, UIElement.OpacityProperty, 0.0, 1.0, 170, 0);
            if (toastSlide != null)
                FluentMotion.AnimateDecelerate(toastSlide, TranslateTransform.YProperty, 14.0, 0.0, 210, 0);
            toastTimer.Stop(); toastTimer.Start();
        }

        private void HideToast()
        {
            var fade = FluentMotion.SplineAnim(null, 0.0, 210, FluentMotion.Decelerate, 0);
            fade.Completed += (s, e) => { toast.Opacity = 0; };
            toast.BeginAnimation(UIElement.OpacityProperty, fade);
            if (toastSlide != null)
                FluentMotion.AnimateDecelerate(toastSlide, TranslateTransform.YProperty, null, 10.0, 210, 0);
        }
    }
}
