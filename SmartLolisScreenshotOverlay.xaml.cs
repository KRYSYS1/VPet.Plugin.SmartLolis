using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Threading;
using WinForms = System.Windows.Forms;

namespace VPet.Plugin.SmartLolis
{
    public partial class SmartLolisScreenshotOverlay : Window
    {
        private System.Windows.Point _startPoint;
        private bool _isSelecting;
        private readonly Action<string> _onCaptured;
        private readonly Action _onCancelled;
        private Bitmap _fullscreenBitmap;

        public SmartLolisScreenshotOverlay(Action<string> onCaptured, Action onCancelled, string uiLanguage = "en")
        {
            InitializeComponent();

            _onCaptured = onCaptured;
            _onCancelled = onCancelled;

            string instruction = uiLanguage switch
            {
                "ru" => "Выделите область для скриншота. ESC — отмена.",
                "zh" => "拖选截图区域。按 ESC 取消。",
                _ => "Drag to select screenshot area. Press ESC to cancel."
            };
            instructionText.Text = instruction;

            Loaded += OnLoaded;
        }

        private void OnLoaded(object sender, RoutedEventArgs e)
        {
            var screenWidth = (int)SystemParameters.PrimaryScreenWidth;
            var screenHeight = (int)SystemParameters.PrimaryScreenHeight;

            Canvas.SetLeft(dimOverlay, 0);
            Canvas.SetTop(dimOverlay, 0);
            dimOverlay.Width = screenWidth;
            dimOverlay.Height = screenHeight;

            Canvas.SetLeft(instructionText, screenWidth / 2 - 180);
            Canvas.SetTop(instructionText, 20);

            CaptureFullscreen();

            _startPoint = new System.Windows.Point();
            _isSelecting = false;
        }

        private void CaptureFullscreen()
        {
            try
            {
                int screenWidth = WinForms.SystemInformation.VirtualScreen.Width;
                int screenHeight = WinForms.SystemInformation.VirtualScreen.Height;
                int screenLeft = WinForms.SystemInformation.VirtualScreen.Left;
                int screenTop = WinForms.SystemInformation.VirtualScreen.Top;

                _fullscreenBitmap = new Bitmap(screenWidth, screenHeight, PixelFormat.Format32bppArgb);
                using (var g = Graphics.FromImage(_fullscreenBitmap))
                {
                    g.CopyFromScreen(screenLeft, screenTop, 0, 0, new System.Drawing.Size(screenWidth, screenHeight), CopyPixelOperation.SourceCopy);
                }
            }
            catch (Exception ex)
            {
                SmartLolisLog.Error("Screenshot fullscreen capture failed.", ex);
            }
        }

        private void OnMouseDown(object sender, MouseButtonEventArgs e)
        {
            if (e.LeftButton == MouseButtonState.Pressed)
            {
                _isSelecting = true;
                _startPoint = e.GetPosition(this);
                selectionRect.Visibility = Visibility.Visible;
                instructionText.Visibility = Visibility.Collapsed;
                e.Handled = true;
            }
        }

        private void OnMouseMove(object sender, MouseEventArgs e)
        {
            if (!_isSelecting) return;

            System.Windows.Point current = e.GetPosition(this);
            double x = Math.Min(_startPoint.X, current.X);
            double y = Math.Min(_startPoint.Y, current.Y);
            double w = Math.Abs(current.X - _startPoint.X);
            double h = Math.Abs(current.Y - _startPoint.Y);

            Canvas.SetLeft(selectionRect, x);
            Canvas.SetTop(selectionRect, y);
            selectionRect.Width = w;
            selectionRect.Height = h;

            e.Handled = true;
        }

        private void OnMouseUp(object sender, MouseButtonEventArgs e)
        {
            if (!_isSelecting) return;
            _isSelecting = false;

            System.Windows.Point current = e.GetPosition(this);
            int x = (int)Math.Min(_startPoint.X, current.X);
            int y = (int)Math.Min(_startPoint.Y, current.Y);
            int w = (int)Math.Abs(current.X - _startPoint.X);
            int h = (int)Math.Abs(current.Y - _startPoint.Y);

            if (w < 10 || h < 10)
            {
                selectionRect.Visibility = Visibility.Collapsed;
                instructionText.Visibility = Visibility.Visible;
                return;
            }

            double dpiScaleX = 1.0;
            double dpiScaleY = 1.0;
            Dispatcher.Invoke(() =>
            {
                var source = PresentationSource.FromVisual(this);
                if (source?.CompositionTarget != null)
                {
                    dpiScaleX = source.CompositionTarget.TransformFromDevice.M11;
                    dpiScaleY = source.CompositionTarget.TransformFromDevice.M22;
                }
            });

            int bitmapX = (int)(x / dpiScaleX);
            int bitmapY = (int)(y / dpiScaleY);
            int bitmapW = (int)(w / dpiScaleX);
            int bitmapH = (int)(h / dpiScaleY);

            string base64 = CaptureRegionToBase64(bitmapX, bitmapY, bitmapW, bitmapH);

            Close();

            if (!string.IsNullOrEmpty(base64))
                _onCaptured?.Invoke(base64);
            else
                _onCancelled?.Invoke();
        }

        private string CaptureRegionToBase64(int x, int y, int w, int h)
        {
            try
            {
                if (_fullscreenBitmap == null)
                    return null;

                x = Math.Max(0, x);
                y = Math.Max(0, y);
                w = Math.Min(w, _fullscreenBitmap.Width - x);
                h = Math.Min(h, _fullscreenBitmap.Height - y);

                if (w <= 0 || h <= 0)
                    return null;

                using (var cropped = new Bitmap(w, h, PixelFormat.Format32bppArgb))
                {
                    using (var g = Graphics.FromImage(cropped))
                    {
                        g.DrawImage(_fullscreenBitmap, new Rectangle(0, 0, w, h), new Rectangle(x, y, w, h), GraphicsUnit.Pixel);
                    }

                    int maxDimension = 1280;
                    if (cropped.Width > maxDimension || cropped.Height > maxDimension)
                    {
                        double scale = Math.Min((double)maxDimension / cropped.Width, (double)maxDimension / cropped.Height);
                        int newW = (int)(cropped.Width * scale);
                        int newH = (int)(cropped.Height * scale);
                        using (var resized = new Bitmap(cropped, newW, newH))
                        using (var ms = new MemoryStream())
                        {
                            resized.Save(ms, ImageFormat.Png);
                            return Convert.ToBase64String(ms.ToArray());
                        }
                    }

                    using (var ms = new MemoryStream())
                    {
                        cropped.Save(ms, ImageFormat.Png);
                        return Convert.ToBase64String(ms.ToArray());
                    }
                }
            }
            catch (Exception ex)
            {
                SmartLolisLog.Error("Screenshot region capture failed.", ex);
                return null;
            }
        }

        private void OnKeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Escape)
            {
                if (_isSelecting)
                {
                    _isSelecting = false;
                    selectionRect.Visibility = Visibility.Collapsed;
                    instructionText.Visibility = Visibility.Visible;
                    e.Handled = true;
                }
                else
                {
                    Close();
                    _onCancelled?.Invoke();
                    e.Handled = true;
                }
            }
        }

        protected override void OnClosed(EventArgs e)
        {
            _fullscreenBitmap?.Dispose();
            _fullscreenBitmap = null;
            base.OnClosed(e);
        }
    }
}
