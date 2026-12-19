using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Shell;
using Microsoft.Win32;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;

namespace MomentNext
{
    public static class Program
    {
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern bool SetDllDirectory(string lpPathName);

        private static string _libDir;

        [STAThread]
        public static void Main(string[] args)
        {
            string appDir = AppDomain.CurrentDomain.BaseDirectory;
            _libDir = Path.Combine(appDir, "shell", "lib");
            if (Directory.Exists(_libDir))
            {
                SetDllDirectory(_libDir);
            }

            AppDomain.CurrentDomain.AssemblyResolve += ResolveWebView2Assembly;

            RunApplication(appDir);
        }

        private static Assembly ResolveWebView2Assembly(object sender, ResolveEventArgs args)
        {
            try
            {
                string simpleName = new AssemblyName(args.Name).Name;
                if (string.IsNullOrEmpty(simpleName)) return null;
                string candidate = Path.Combine(_libDir, simpleName + ".dll");
                if (File.Exists(candidate))
                {
                    return Assembly.LoadFrom(candidate);
                }
            }
            catch
            {
            }
            return null;
        }

        private static void RunApplication(string appDir)
        {
            Application app = new Application();
            app.ShutdownMode = ShutdownMode.OnMainWindowClose;
            MainWindow window = new MainWindow(appDir);
            app.Run(window);
        }
    }

    public class MainWindow : Window
    {
        [DllImport("dwmapi.dll", PreserveSig = true)]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

        private readonly string _appDir;
        private readonly string _libraryRoot;
        private readonly JavaScriptSerializer _json = new JavaScriptSerializer();
        private WebView2 _webView;
        private Grid _splashLayer;
        private Border _splashLogoHost;
        private ScaleTransform _splashLogoScale;
        private System.Windows.Shapes.Ellipse _splashSeedDot;
        private Border _progressFill;
        private TextBlock _statusText;
        private Process _backendProc;
        private int _port;
        private string _token;
        private System.Windows.Forms.Timer _borderPulseTimer;

        public MainWindow(string appDir)
        {
            _appDir = appDir;
            _libraryRoot = ResolveLibraryRoot(appDir);

            Title = "映集 Moment";
            WindowStyle = WindowStyle.None;
            ResizeMode = ResizeMode.CanResize;
            MinWidth = 960;
            MinHeight = 640;
            Width = 1320;
            Height = 840;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            Background = new SolidColorBrush(Color.FromRgb(255, 255, 255));

            WindowChrome chrome = new WindowChrome();
            chrome.CaptionHeight = 0;
            chrome.ResizeBorderThickness = new Thickness(6);
            chrome.GlassFrameThickness = new Thickness(0);
            chrome.CornerRadius = new CornerRadius(0);
            WindowChrome.SetWindowChrome(this, chrome);

            Grid rootGrid = new Grid();
            rootGrid.Background = new SolidColorBrush(Color.FromRgb(247, 249, 252));

            _webView = new WebView2();
            _webView.DefaultBackgroundColor = System.Drawing.Color.FromArgb(255, 247, 249, 252);
            _webView.Visibility = Visibility.Hidden;
            rootGrid.Children.Add(_webView);

            _splashLayer = BuildSplashLayer(appDir);
            rootGrid.Children.Add(_splashLayer);

            Content = rootGrid;

            Closed += delegate { _startupTimeout.Stop(); };
            SourceInitialized += OnSourceInitialized;
            Loaded += OnWindowLoaded;
            Closed += OnWindowClosed;
        }

        private void OnSourceInitialized(object sender, EventArgs e)
        {
            try
            {
                IntPtr hwnd = new System.Windows.Interop.WindowInteropHelper(this).Handle;
                if (hwnd != IntPtr.Zero)
                {
                    int preference = 3; // DWMWCP_ROUNDSMALL
                    DwmSetWindowAttribute(hwnd, 33, ref preference, sizeof(int));
                }
            }
            catch
            {
                // Gracefully ignored on Windows versions prior to Windows 11
            }
        }

        private Grid BuildSplashLayer(string appDir)
        {
            Grid splash = new Grid();
            LinearGradientBrush bgBrush = new LinearGradientBrush(
                Color.FromRgb(255, 255, 255),
                Color.FromRgb(248, 250, 252),
                90.0
            );
            splash.Background = bgBrush;

            // Soft airy sky-blue & lavender liquid-glass ambient highlights
            System.Windows.Shapes.Ellipse glowTop = new System.Windows.Shapes.Ellipse();
            glowTop.Width = 620;
            glowTop.Height = 620;
            glowTop.HorizontalAlignment = HorizontalAlignment.Left;
            glowTop.VerticalAlignment = VerticalAlignment.Top;
            glowTop.Margin = new Thickness(-180, -200, 0, 0);
            RadialGradientBrush topBrush = new RadialGradientBrush();
            topBrush.GradientStops.Add(new GradientStop(Color.FromArgb(42, 56, 189, 248), 0.0));
            topBrush.GradientStops.Add(new GradientStop(Color.FromArgb(14, 125, 211, 252), 0.55));
            topBrush.GradientStops.Add(new GradientStop(Color.FromArgb(0, 56, 189, 248), 1.0));
            glowTop.Fill = topBrush;
            splash.Children.Add(glowTop);

            System.Windows.Shapes.Ellipse glowBottom = new System.Windows.Shapes.Ellipse();
            glowBottom.Width = 640;
            glowBottom.Height = 640;
            glowBottom.HorizontalAlignment = HorizontalAlignment.Right;
            glowBottom.VerticalAlignment = VerticalAlignment.Bottom;
            glowBottom.Margin = new Thickness(0, 0, -180, -200);
            RadialGradientBrush bottomBrush = new RadialGradientBrush();
            bottomBrush.GradientStops.Add(new GradientStop(Color.FromArgb(40, 167, 139, 250), 0.0));
            bottomBrush.GradientStops.Add(new GradientStop(Color.FromArgb(14, 196, 181, 253), 0.55));
            bottomBrush.GradientStops.Add(new GradientStop(Color.FromArgb(0, 167, 139, 250), 1.0));
            glowBottom.Fill = bottomBrush;
            splash.Children.Add(glowBottom);

            StackPanel center = new StackPanel();
            center.HorizontalAlignment = HorizontalAlignment.Center;
            center.VerticalAlignment = VerticalAlignment.Center;

            // Animated logo stage: rotating orbital compass ring + floating breathing logo + luminous sheen
            Grid logoStage = new Grid();
            logoStage.Width = 148;
            logoStage.Height = 148;
            logoStage.HorizontalAlignment = HorizontalAlignment.Center;

            // Outer rotating orbital/compass glow ring
            Grid orbitHost = new Grid();
            orbitHost.Width = 136;
            orbitHost.Height = 136;
            orbitHost.HorizontalAlignment = HorizontalAlignment.Center;
            orbitHost.VerticalAlignment = VerticalAlignment.Center;
            orbitHost.RenderTransformOrigin = new Point(0.5, 0.5);
            orbitHost.CacheMode = new BitmapCache();
            RotateTransform orbitRotate = new RotateTransform(32);
            orbitHost.RenderTransform = orbitRotate;

            // Squircle luminous liquid-glass orbit ring matching the new dynamic Moment logo
            Border squircleOrbit = new Border();
            squircleOrbit.Width = 112;
            squircleOrbit.Height = 112;
            squircleOrbit.CornerRadius = new CornerRadius(30);
            squircleOrbit.BorderThickness = new Thickness(3.6);
            squircleOrbit.HorizontalAlignment = HorizontalAlignment.Center;
            squircleOrbit.VerticalAlignment = VerticalAlignment.Center;
            LinearGradientBrush ringStroke = new LinearGradientBrush();
            ringStroke.StartPoint = new Point(0.05, 0.05);
            ringStroke.EndPoint = new Point(0.95, 0.95);
            ringStroke.GradientStops.Add(new GradientStop(Color.FromArgb(245, 56, 189, 248), 0.0));
            ringStroke.GradientStops.Add(new GradientStop(Color.FromArgb(235, 59, 130, 246), 0.36));
            ringStroke.GradientStops.Add(new GradientStop(Color.FromArgb(225, 139, 92, 246), 0.68));
            ringStroke.GradientStops.Add(new GradientStop(Color.FromArgb(18, 139, 92, 246), 0.92));
            ringStroke.GradientStops.Add(new GradientStop(Color.FromArgb(0, 56, 189, 248), 1.0));
            ringStroke.Freeze();
            squircleOrbit.BorderBrush = ringStroke;
            orbitHost.Children.Add(squircleOrbit);

            DoubleAnimation orbitAnim = new DoubleAnimation(32.0, 392.0, new Duration(TimeSpan.FromSeconds(3.8)));
            orbitAnim.RepeatBehavior = RepeatBehavior.Forever;
            orbitRotate.BeginAnimation(RotateTransform.AngleProperty, orbitAnim);
            logoStage.Children.Add(orbitHost);

            // Subtle counter-rotating soft squircle echo ring
            Border echoOrbit = new Border();
            echoOrbit.Width = 122;
            echoOrbit.Height = 122;
            echoOrbit.CornerRadius = new CornerRadius(34);
            echoOrbit.BorderThickness = new Thickness(1.4);
            echoOrbit.HorizontalAlignment = HorizontalAlignment.Center;
            echoOrbit.VerticalAlignment = VerticalAlignment.Center;
            echoOrbit.RenderTransformOrigin = new Point(0.5, 0.5);
            echoOrbit.CacheMode = new BitmapCache();
            LinearGradientBrush echoStroke = new LinearGradientBrush();
            echoStroke.StartPoint = new Point(1, 0);
            echoStroke.EndPoint = new Point(0, 1);
            echoStroke.GradientStops.Add(new GradientStop(Color.FromArgb(85, 56, 189, 248), 0.0));
            echoStroke.GradientStops.Add(new GradientStop(Color.FromArgb(20, 99, 102, 241), 0.55));
            echoStroke.GradientStops.Add(new GradientStop(Color.FromArgb(0, 139, 92, 246), 1.0));
            echoStroke.Freeze();
            echoOrbit.BorderBrush = echoStroke;
            RotateTransform echoRotate = new RotateTransform(-18);
            echoOrbit.RenderTransform = echoRotate;
            DoubleAnimation echoAnim = new DoubleAnimation(-18.0, -378.0, new Duration(TimeSpan.FromSeconds(6.4)));
            echoAnim.RepeatBehavior = RepeatBehavior.Forever;
            echoRotate.BeginAnimation(RotateTransform.AngleProperty, echoAnim);
            logoStage.Children.Add(echoOrbit);

            // Floating + breathing logo container
            Border logoHost = new Border();
            logoHost.Width = 96;
            logoHost.Height = 96;
            logoHost.CornerRadius = new CornerRadius(24);
            logoHost.HorizontalAlignment = HorizontalAlignment.Center;
            logoHost.VerticalAlignment = VerticalAlignment.Center;
            logoHost.RenderTransformOrigin = new Point(0.5, 0.5);

            TransformGroup logoTransform = new TransformGroup();
            ScaleTransform logoScale = new ScaleTransform(0.16, 0.16);
            TranslateTransform logoFloat = new TranslateTransform(0.0, 0.0);
            logoTransform.Children.Add(logoScale);
            logoTransform.Children.Add(logoFloat);
            logoHost.RenderTransform = logoTransform;
            logoHost.Opacity = 0.0;
            _splashLogoHost = logoHost;
            _splashLogoScale = logoScale;

            System.Windows.Shapes.Ellipse seedDot = new System.Windows.Shapes.Ellipse();
            seedDot.Width = 18;
            seedDot.Height = 18;
            seedDot.Fill = Brushes.White;
            seedDot.Stroke = new SolidColorBrush(Color.FromArgb(150, 56, 189, 248));
            seedDot.StrokeThickness = 1.5;
            seedDot.HorizontalAlignment = HorizontalAlignment.Center;
            seedDot.VerticalAlignment = VerticalAlignment.Center;
            seedDot.CacheMode = new BitmapCache();
            _splashSeedDot = seedDot;

            // Zero-overhead radial glow behind seed dot (replaces expensive DropShadowEffect)
            System.Windows.Shapes.Ellipse seedHalo = new System.Windows.Shapes.Ellipse();
            seedHalo.Width = 54;
            seedHalo.Height = 54;
            seedHalo.HorizontalAlignment = HorizontalAlignment.Center;
            seedHalo.VerticalAlignment = VerticalAlignment.Center;
            RadialGradientBrush seedHaloBrush = new RadialGradientBrush();
            seedHaloBrush.GradientStops.Add(new GradientStop(Color.FromArgb(145, 56, 189, 248), 0.0));
            seedHaloBrush.GradientStops.Add(new GradientStop(Color.FromArgb(55, 99, 102, 241), 0.52));
            seedHaloBrush.GradientStops.Add(new GradientStop(Color.FromArgb(0, 99, 102, 241), 1.0));
            seedHaloBrush.Freeze();
            seedHalo.Fill = seedHaloBrush;
            seedHalo.IsHitTestVisible = false;
            logoStage.Children.Add(seedHalo);
            logoStage.Children.Add(seedDot);

            // Hardware texture cache on logoHost so scale + opacity morph runs smoothly on GPU composition thread
            logoHost.CacheMode = new BitmapCache();

            Grid logoInner = new Grid();
            logoInner.Width = 96;
            logoInner.Height = 96;
            logoInner.Clip = new RectangleGeometry(new Rect(0, 0, 96, 96), 24, 24);

            string logoFile = System.IO.Path.Combine(appDir, "Moment-logo.png");
            if (File.Exists(logoFile))
            {
                Image logoImg = new Image();
                BitmapImage bmp = new BitmapImage();
                bmp.BeginInit();
                bmp.UriSource = new Uri(logoFile, UriKind.Absolute);
                bmp.CacheOption = BitmapCacheOption.OnLoad;
                bmp.DecodePixelWidth = 192;
                bmp.EndInit();
                bmp.Freeze();
                logoImg.Source = bmp;
                logoImg.Width = 96;
                logoImg.Height = 96;
                RenderOptions.SetBitmapScalingMode(logoImg, BitmapScalingMode.HighQuality);
                logoInner.Children.Add(logoImg);
            }
            else
            {
                Border fallback = new Border();
                fallback.CornerRadius = new CornerRadius(24);
                fallback.Background = new LinearGradientBrush(
                    Color.FromRgb(14, 165, 233),
                    Color.FromRgb(129, 140, 248),
                    45.0
                );
                logoInner.Children.Add(fallback);
            }

            // Luminous liquid-glass sheen sweep
            Border sheenBand = new Border();
            sheenBand.Width = 38;
            sheenBand.Height = 140;
            sheenBand.HorizontalAlignment = HorizontalAlignment.Left;
            sheenBand.VerticalAlignment = VerticalAlignment.Center;
            sheenBand.IsHitTestVisible = false;
            LinearGradientBrush sheenBrush = new LinearGradientBrush();
            sheenBrush.StartPoint = new Point(0, 0.5);
            sheenBrush.EndPoint = new Point(1, 0.5);
            sheenBrush.GradientStops.Add(new GradientStop(Color.FromArgb(0, 255, 255, 255), 0.0));
            sheenBrush.GradientStops.Add(new GradientStop(Color.FromArgb(135, 255, 255, 255), 0.5));
            sheenBrush.GradientStops.Add(new GradientStop(Color.FromArgb(0, 255, 255, 255), 1.0));
            sheenBand.Background = sheenBrush;

            TransformGroup sheenTransform = new TransformGroup();
            sheenTransform.Children.Add(new RotateTransform(24));
            TranslateTransform sheenMove = new TranslateTransform(-76, 0);
            sheenTransform.Children.Add(sheenMove);
            sheenBand.RenderTransform = sheenTransform;
            logoInner.Children.Add(sheenBand);

            DoubleAnimation sheenAnim = new DoubleAnimation(-76.0, 140.0, new Duration(TimeSpan.FromSeconds(2.6)));
            sheenAnim.RepeatBehavior = RepeatBehavior.Forever;
            SineEase sheenEase = new SineEase();
            sheenEase.EasingMode = EasingMode.EaseInOut;
            sheenAnim.EasingFunction = sheenEase;
            sheenMove.BeginAnimation(TranslateTransform.XProperty, sheenAnim);

            logoHost.Child = logoInner;
            logoStage.Children.Add(logoHost);

            DoubleAnimation breathe = new DoubleAnimation(1.0, 1.045, new Duration(TimeSpan.FromSeconds(2.0)));
            breathe.AutoReverse = true;
            breathe.RepeatBehavior = RepeatBehavior.Forever;
            SineEase ease = new SineEase();
            ease.EasingMode = EasingMode.EaseInOut;
            breathe.EasingFunction = ease;
            logoScale.BeginAnimation(ScaleTransform.ScaleXProperty, breathe);
            logoScale.BeginAnimation(ScaleTransform.ScaleYProperty, breathe);

            DoubleAnimation floatAnim = new DoubleAnimation(2.5, -3.5, new Duration(TimeSpan.FromSeconds(2.4)));
            floatAnim.AutoReverse = true;
            floatAnim.RepeatBehavior = RepeatBehavior.Forever;
            floatAnim.EasingFunction = ease;
            logoFloat.BeginAnimation(TranslateTransform.YProperty, floatAnim);

            center.Children.Add(logoStage);

            TextBlock titleText = new TextBlock();
            titleText.Text = "映集";
            titleText.Foreground = new SolidColorBrush(Color.FromRgb(15, 23, 42));
            titleText.FontFamily = new FontFamily("Microsoft YaHei UI, Segoe UI");
            titleText.FontSize = 24;
            titleText.FontWeight = FontWeights.SemiBold;
            titleText.HorizontalAlignment = HorizontalAlignment.Center;
            titleText.Margin = new Thickness(0, 14, 0, 4);
            center.Children.Add(titleText);

            TextBlock subText = new TextBlock();
            subText.Text = "照片  ·  视频  ·  文档  ·  音乐";
            subText.Foreground = new SolidColorBrush(Color.FromRgb(100, 116, 139));
            subText.FontFamily = new FontFamily("Segoe UI, Microsoft YaHei UI");
            subText.FontSize = 12;
            subText.HorizontalAlignment = HorizontalAlignment.Center;
            subText.Margin = new Thickness(0, 0, 0, 26);
            center.Children.Add(subText);

            // Sleek pill progress track
            Border track = new Border();
            track.Width = 248;
            track.Height = 4;
            track.CornerRadius = new CornerRadius(2);
            track.Background = new SolidColorBrush(Color.FromRgb(226, 232, 240));
            track.HorizontalAlignment = HorizontalAlignment.Center;
            track.ClipToBounds = true;

            _progressFill = new Border();
            _progressFill.Width = 24;
            _progressFill.Height = 4;
            _progressFill.CornerRadius = new CornerRadius(2);
            _progressFill.HorizontalAlignment = HorizontalAlignment.Left;
            LinearGradientBrush barGrad = new LinearGradientBrush();
            barGrad.StartPoint = new Point(0, 0.5);
            barGrad.EndPoint = new Point(1, 0.5);
            barGrad.GradientStops.Add(new GradientStop(Color.FromRgb(56, 189, 248), 0.0));
            barGrad.GradientStops.Add(new GradientStop(Color.FromRgb(99, 102, 241), 0.6));
            barGrad.GradientStops.Add(new GradientStop(Color.FromRgb(168, 85, 247), 1.0));
            _progressFill.Background = barGrad;
            track.Child = _progressFill;
            center.Children.Add(track);

            _statusText = new TextBlock();
            _statusText.Text = "正在打开映集";
            _statusText.Foreground = new SolidColorBrush(Color.FromRgb(100, 116, 139));
            _statusText.FontFamily = new FontFamily("Microsoft YaHei UI, Segoe UI");
            _statusText.FontSize = 12;
            _statusText.HorizontalAlignment = HorizontalAlignment.Center;
            _statusText.Margin = new Thickness(0, 10, 0, 0);
            center.Children.Add(_statusText);

            splash.Children.Add(center);
            return splash;
        }

        private void SetSplashProgress(double percent, string status)
        {
            if (percent < 0) percent = 0;
            if (percent > 100) percent = 100;
            if (_statusText != null && !string.IsNullOrEmpty(status))
            {
                _statusText.Text = status;
            }
            if (_progressFill != null)
            {
                double targetWidth = 248.0 * (percent / 100.0);
                DoubleAnimation anim = new DoubleAnimation(targetWidth, new Duration(TimeSpan.FromMilliseconds(320)));
                CubicEase ease = new CubicEase();
                ease.EasingMode = EasingMode.EaseOut;
                anim.EasingFunction = ease;
                _progressFill.BeginAnimation(FrameworkElement.WidthProperty, anim);
            }
            // Golden-ratio morph: pure white seed dot -> full animated logo
            double p = percent / 100.0;
            Duration morphDur = new Duration(TimeSpan.FromMilliseconds(380));
            CubicEase morphEase = new CubicEase();
            morphEase.EasingMode = EasingMode.EaseOut;
            if (_splashLogoScale != null)
            {
                double targetScale = 0.16 + 0.84 * Math.Min(1.0, Math.Pow(p, 0.82));
                DoubleAnimation sa = new DoubleAnimation(targetScale, morphDur);
                sa.EasingFunction = morphEase;
                _splashLogoScale.BeginAnimation(ScaleTransform.ScaleXProperty, sa);
                _splashLogoScale.BeginAnimation(ScaleTransform.ScaleYProperty, sa);
            }
            if (_splashLogoHost != null)
            {
                double targetLogoOpacity = Math.Max(0.0, Math.Min(1.0, (p - 0.12) / 0.56));
                DoubleAnimation oa = new DoubleAnimation(targetLogoOpacity, morphDur);
                oa.EasingFunction = morphEase;
                _splashLogoHost.BeginAnimation(UIElement.OpacityProperty, oa);
            }
            if (_splashSeedDot != null)
            {
                double targetSeedOpacity = Math.Max(0.0, Math.Min(1.0, 1.0 - (p - 0.52) / 0.38));
                DoubleAnimation da = new DoubleAnimation(targetSeedOpacity, morphDur);
                da.EasingFunction = morphEase;
                _splashSeedDot.BeginAnimation(UIElement.OpacityProperty, da);
            }
        }

        private readonly System.Windows.Threading.DispatcherTimer _startupTimeout =
            new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromSeconds(30) };
        private bool _opened;
        private void StartupError(string reason)
        {
            _startupTimeout.Stop();
            if (_opened) return;
            if (_statusText != null)
            {
                _statusText.Text = reason;
                _statusText.MaxWidth = 248;
                _statusText.TextWrapping = TextWrapping.Wrap;
            }
        }

        private void HideSplashSmoothly()
        {
            if (_splashLayer == null || _splashLayer.Visibility != Visibility.Visible) return;
            DoubleAnimation fade = new DoubleAnimation(1.0, 0.0, new Duration(TimeSpan.FromMilliseconds(260)));
            fade.Completed += delegate
            {
                _splashLayer.Visibility = Visibility.Collapsed;
            };
            _splashLayer.BeginAnimation(UIElement.OpacityProperty, fade);
        }

        private static string ResolveLibraryRoot(string appDir)
        {
            try
            {
                string cfgPath = Path.Combine(appDir, "library-path.txt");
                if (File.Exists(cfgPath))
                {
                    string content = File.ReadAllText(cfgPath, Encoding.UTF8).Trim();
                    if (!string.IsNullOrEmpty(content) && Directory.Exists(content))
                    {
                        return content;
                    }
                }
            }
            catch
            {
            }

            string fallback = Path.Combine(appDir, "Library");
            try
            {
                if (!Directory.Exists(fallback))
                {
                    Directory.CreateDirectory(fallback);
                }
            }
            catch
            {
            }
            return fallback;
        }

        private async void OnWindowLoaded(object sender, RoutedEventArgs e)
        {
            try
            {
                SetSplashProgress(28, "正在连接本地服务");
                bool started = await Task.Run(new Func<bool>(StartBackend));
                if (!started)
                {
                    StartupError("本地服务未启动，请检查 Python 环境");
                    return;
                }

                SetSplashProgress(62, "正在打开映集");
                string userDataDir = System.IO.Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "MomentNext",
                    "WebView2"
                );
                Directory.CreateDirectory(userDataDir);

                CoreWebView2Environment env = await CoreWebView2Environment.CreateAsync(null, userDataDir);
                await _webView.EnsureCoreWebView2Async(env);

                SetSplashProgress(86, "正在读取媒体库");
                _webView.CoreWebView2.Settings.IsStatusBarEnabled = false;
                _webView.CoreWebView2.Settings.AreDefaultContextMenusEnabled = true;
                _webView.CoreWebView2.WebMessageReceived += OnWebMessageReceived;
                _webView.NavigationCompleted += (senderView, args) =>
                {
                    if (!args.IsSuccess) StartupError("页面加载失败，请重新打开映集");
                };
                _startupTimeout.Tick += delegate { StartupError("读取超时，请检查媒体库位置"); };
                _startupTimeout.Start();

                string url = string.Format(
                    "http://127.0.0.1:{0}/?token={1}&root={2}",
                    _port,
                    Uri.EscapeDataString(_token),
                    Uri.EscapeDataString(_libraryRoot)
                );
                _webView.CoreWebView2.Navigate(url);
            }
            catch (Exception ex)
            {
                StartupError("启动异常: " + ex.Message);
            }
        }

        private bool StartBackend()
        {
            try
            {
                string workerExe = Path.Combine(_appDir, "PhotoWorker", "PhotoWorker.exe");
                string pyScript = Path.Combine(_appDir, "backend", "photo.py");

                ProcessStartInfo psi = new ProcessStartInfo();
                if (File.Exists(pyScript))
                {
                    psi.FileName = "python.exe";
                    psi.Arguments = string.Format("-I \"{0}\" server", pyScript);
                }
                else if (File.Exists(workerExe))
                {
                    psi.FileName = workerExe;
                    psi.Arguments = "server";
                }
                else
                {
                    return false;
                }

                psi.WorkingDirectory = _appDir;
                psi.UseShellExecute = false;
                psi.CreateNoWindow = true;
                psi.RedirectStandardOutput = true;
                psi.RedirectStandardError = true;
                psi.StandardOutputEncoding = Encoding.UTF8;
                psi.StandardErrorEncoding = Encoding.UTF8;
                psi.EnvironmentVariables["MOMENT_WEB_DIR"] = Path.Combine(_appDir, "web");
                psi.EnvironmentVariables["PYTHONIOENCODING"] = "utf-8";

                _backendProc = Process.Start(psi);
                if (_backendProc == null) return false;

                // Drain stderr in background
                Task.Run(delegate
                {
                    try
                    {
                        while (!_backendProc.StandardError.EndOfStream)
                        {
                            _backendProc.StandardError.ReadLine();
                        }
                    }
                    catch
                    {
                    }
                });

                // Read handshake JSON from stdout
                string line;
                int attempts = 0;
                while ((line = _backendProc.StandardOutput.ReadLine()) != null && attempts < 100)
                {
                    attempts++;
                    string trimmed = line.Trim();
                    if (trimmed.StartsWith("{") && trimmed.Contains("\"port\"") && trimmed.Contains("\"token\""))
                    {
                        Dictionary<string, object> data = _json.Deserialize<Dictionary<string, object>>(trimmed);
                        if (data != null && data.ContainsKey("port") && data.ContainsKey("token"))
                        {
                            _port = Convert.ToInt32(data["port"]);
                            _token = Convert.ToString(data["token"]);

                            // Continue draining stdout in background
                            Task.Run(delegate
                            {
                                try
                                {
                                    while (!_backendProc.StandardOutput.EndOfStream)
                                    {
                                        _backendProc.StandardOutput.ReadLine();
                                    }
                                }
                                catch
                                {
                                }
                            });
                            return _port > 0 && !string.IsNullOrEmpty(_token);
                        }
                    }
                }
                return false;
            }
            catch
            {
                return false;
            }
        }

        private async void OnWebMessageReceived(object sender, CoreWebView2WebMessageReceivedEventArgs e)
        {
            try
            {
                string raw = e.WebMessageAsJson;
                if (string.IsNullOrEmpty(raw)) return;

                Dictionary<string, object> msg = _json.Deserialize<Dictionary<string, object>>(raw);
                if (msg == null || !msg.ContainsKey("type")) return;

                string type = Convert.ToString(msg["type"]);
                if (type == "library:summary" && !_opened)
                {
                    SetSplashProgress(93, "正在整理标签与时间线");
                }
                else if (type == "library:ready" || type == "library:failed")
                {
                    if (_opened) return;
                    _startupTimeout.Stop();
                    if (type == "library:ready") SetSplashProgress(100, "映集已就绪");
                    else StartupError("无法读取媒体库");
                    _opened = true;
                    await System.Threading.Tasks.Task.Delay(280);
                    _webView.Visibility = Visibility.Visible;
                    HideSplashSmoothly();
                }
                else if (type == "nav:pulse")
                {
                    string view = msg.ContainsKey("view") ? Convert.ToString(msg["view"]) : "";
                    PulseWindowBorderAccent(view);
                }
                else if (type == "win:min")
                {
                    WindowState = WindowState.Minimized;
                }
                else if (type == "win:max")
                {
                    WindowState = (WindowState == WindowState.Maximized) ? WindowState.Normal : WindowState.Maximized;
                }
                else if (type == "win:close")
                {
                    Close();
                }
                else if (type == "win:drag")
                {
                    try { DragMove(); } catch { }
                }
                else if (type == "dialog:pick")
                {
                    string reqId = msg.ContainsKey("id") ? Convert.ToString(msg["id"]) : "";
                    string filter = msg.ContainsKey("filter") ? Convert.ToString(msg["filter"]) : "All Files (*.*)|*.*";
                    bool multi = msg.ContainsKey("multi") && Convert.ToBoolean(msg["multi"]);

                    OpenFileDialog dlg = new OpenFileDialog();
                    dlg.Filter = string.IsNullOrEmpty(filter) ? "All Files (*.*)|*.*" : filter;
                    dlg.Multiselect = multi;
                    bool? ok = dlg.ShowDialog(this);
                    string[] result = (ok == true) ? dlg.FileNames : new string[0];
                    SendNativeReply(reqId, result);
                }
                else if (type == "dialog:pick-folder")
                {
                    string reqId = msg.ContainsKey("id") ? Convert.ToString(msg["id"]) : "";
                    string title = (msg.ContainsKey("title") && msg["title"] != null) ? Convert.ToString(msg["title"]) : null;
                    string selectedPath = "";
                    using (System.Windows.Forms.FolderBrowserDialog dlg = new System.Windows.Forms.FolderBrowserDialog())
                    {
                        dlg.Description = string.IsNullOrEmpty(title) ? "选择媒体库目录" : title;
                        dlg.ShowNewFolderButton = true;
                        if (!string.IsNullOrEmpty(_libraryRoot) && Directory.Exists(_libraryRoot))
                        {
                            dlg.SelectedPath = _libraryRoot;
                        }
                        if (dlg.ShowDialog() == System.Windows.Forms.DialogResult.OK)
                        {
                            selectedPath = dlg.SelectedPath;
                        }
                    }
                    Dictionary<string, object> result = new Dictionary<string, object>();
                    result["path"] = selectedPath;
                    SendNativeReply(reqId, result);
                }
                else if (type == "dialog:save")
                {
                    string reqId = msg.ContainsKey("id") ? Convert.ToString(msg["id"]) : "";
                    string filter = msg.ContainsKey("filter") ? Convert.ToString(msg["filter"]) : "All Files (*.*)|*.*";
                    string defaultName = msg.ContainsKey("defaultName") ? Convert.ToString(msg["defaultName"]) : "";

                    SaveFileDialog dlg = new SaveFileDialog();
                    dlg.Filter = string.IsNullOrEmpty(filter) ? "All Files (*.*)|*.*" : filter;
                    if (!string.IsNullOrEmpty(defaultName))
                    {
                        dlg.FileName = defaultName;
                    }
                    bool? ok = dlg.ShowDialog(this);
                    string result = (ok == true) ? dlg.FileName : "";
                    SendNativeReply(reqId, result);
                }
                else if (type == "shell:open")
                {
                    string path = msg.ContainsKey("path") ? Convert.ToString(msg["path"]) : "";
                    if (!string.IsNullOrEmpty(path))
                    {
                        ProcessStartInfo psi = new ProcessStartInfo(path);
                        psi.UseShellExecute = true;
                        Process.Start(psi);
                    }
                }
            }
            catch
            {
            }
        }

        private void PulseWindowBorderAccent(string view)
        {
            try
            {
                IntPtr hwnd = new System.Windows.Interop.WindowInteropHelper(this).Handle;
                if (hwnd == IntPtr.Zero) return;

                // COLORREF is 0x00BBGGRR
                int accentColor = 0x00F8BD38; // #38bdf8 ocean sky
                if (view == "favorite") accentColor = 0x00B672F4; // #f472b6 rose
                else if (view == "music") accentColor = 0x00F755A8; // #a855f7 iris
                else if (view == "ai") accentColor = 0x00F16663; // #6366f1 indigo
                else if (view == "trash") accentColor = 0x003C92FB; // #fb923c amber

                DwmSetWindowAttribute(hwnd, 34, ref accentColor, sizeof(int));

                if (_borderPulseTimer == null)
                {
                    _borderPulseTimer = new System.Windows.Forms.Timer();
                    _borderPulseTimer.Interval = 220;
                    _borderPulseTimer.Tick += delegate
                    {
                        try
                        {
                            _borderPulseTimer.Stop();
                            IntPtr h = new System.Windows.Interop.WindowInteropHelper(this).Handle;
                            if (h != IntPtr.Zero)
                            {
                                int defaultBorder = unchecked((int)0xFFFFFFFF);
                                DwmSetWindowAttribute(h, 34, ref defaultBorder, sizeof(int));
                            }
                        }
                        catch
                        {
                        }
                    };
                }
                _borderPulseTimer.Stop();
                _borderPulseTimer.Start();
            }
            catch
            {
                // Gracefully ignored on Windows versions prior to Windows 11
            }
        }

        private void SendNativeReply(string reqId, object payload)
        {
            if (_webView == null || _webView.CoreWebView2 == null) return;
            string idJson = _json.Serialize(reqId);
            string payloadJson = _json.Serialize(payload);
            string script = string.Format("window.__momentNativeReply && window.__momentNativeReply({0}, {1});", idJson, payloadJson);
            _webView.CoreWebView2.ExecuteScriptAsync(script);
        }

        private void OnWindowClosed(object sender, EventArgs e)
        {
            try
            {
                if (_borderPulseTimer != null)
                {
                    _borderPulseTimer.Stop();
                    _borderPulseTimer.Dispose();
                    _borderPulseTimer = null;
                }
            }
            catch
            {
            }

            try
            {
                if (_port > 0 && !string.IsNullOrEmpty(_token))
                {
                    HttpWebRequest req = (HttpWebRequest)WebRequest.Create(string.Format("http://127.0.0.1:{0}/shutdown", _port));
                    req.Method = "POST";
                    req.Timeout = 1200;
                    req.Headers["X-Moment-Token"] = _token;
                    req.ContentLength = 0;
                    using (WebResponse resp = req.GetResponse()) { }
                }
            }
            catch
            {
            }

            try
            {
                if (_backendProc != null && !_backendProc.HasExited)
                {
                    if (!_backendProc.WaitForExit(1200))
                    {
                        _backendProc.Kill();
                    }
                }
            }
            catch
            {
            }
        }
    }
}
