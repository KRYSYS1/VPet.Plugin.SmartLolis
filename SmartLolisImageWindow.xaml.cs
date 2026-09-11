using System;
using System.IO;
using System.Windows;
using System.Windows.Media.Imaging;
using Microsoft.Win32;

namespace VPet.Plugin.SmartLolis
{
    public partial class SmartLolisImageWindow : Window
    {
        private string _base64Image;
        private string _fullPrompt;

        public SmartLolisImageWindow(string title, string prompt)
        {
            InitializeComponent();
            txtTitle.Text = title ?? "Generated Image";
            txtPrompt.Text = prompt ?? "";
            _fullPrompt = prompt ?? "";
            ApplyLocalization();
        }

        private void ApplyLocalization()
        {
            string uiLang = SmartLolisPlugin.Instance?.PluginSettings?.UiLanguage ?? "en";
            btnSave.Content = uiLang switch
            {
                "ru" => "Сохранить",
                "zh" => "保存",
                _ => "Save"
            };
            btnClose.Content = uiLang switch
            {
                "ru" => "Закрыть",
                "zh" => "关闭",
                _ => "Close"
            };
            txtStatus.Text = uiLang switch
            {
                "ru" => "Рисую...",
                "zh" => "正在绘画...",
                _ => "Generating..."
            };
        }

        public void ShowImage(string base64Data)
        {
            _base64Image = base64Data;
            txtStatus.Visibility = Visibility.Collapsed;

            try
            {
                byte[] bytes = Convert.FromBase64String(base64Data);
                var image = new BitmapImage();
                image.BeginInit();
                image.CacheOption = BitmapCacheOption.OnLoad;
                image.StreamSource = new MemoryStream(bytes);
                image.EndInit();
                image.Freeze();
                imgDisplay.Source = image;
            }
            catch (Exception ex)
            {
                txtStatus.Text = "Failed to display image: " + ex.Message;
                txtStatus.Visibility = Visibility.Visible;
            }
        }

        public void ShowError(string error)
        {
            txtStatus.Text = error;
            txtStatus.Visibility = Visibility.Visible;
        }

        private void BtnSave_Click(object sender, RoutedEventArgs e)
        {
            if (string.IsNullOrWhiteSpace(_base64Image))
                return;

            var dlg = new SaveFileDialog
            {
                Filter = "PNG Image|*.png",
                FileName = "smartlolis_" + DateTime.Now.ToString("yyyyMMdd_HHmmss") + ".png",
                DefaultExt = ".png"
            };

            if (dlg.ShowDialog() == true)
            {
                try
                {
                    byte[] bytes = Convert.FromBase64String(_base64Image);
                    File.WriteAllBytes(dlg.FileName, bytes);
                }
                catch (Exception ex)
                {
                    MessageBox.Show("Failed to save image: " + ex.Message, "Error", MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }
        }

        private void BtnClose_Click(object sender, RoutedEventArgs e)
        {
            Close();
        }
    }
}
