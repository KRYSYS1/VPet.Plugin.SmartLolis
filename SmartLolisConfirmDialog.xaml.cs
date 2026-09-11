using System.Windows;

namespace VPet.Plugin.SmartLolis
{
    public partial class SmartLolisConfirmDialog : Window
    {
        public bool Confirmed { get; private set; }

        public SmartLolisConfirmDialog(Window owner, string title, string message, string confirmText, string cancelText)
        {
            InitializeComponent();
            Owner = owner;
            txtTitle.Text = title;
            txtMessage.Text = message;
            btnConfirm.Content = confirmText;
            btnCancel.Content = cancelText;
            Title = title;
            Confirmed = false;
        }

        private void BtnConfirm_Click(object sender, RoutedEventArgs e)
        {
            Confirmed = true;
            DialogResult = true;
        }

        private void BtnCancel_Click(object sender, RoutedEventArgs e)
        {
            Confirmed = false;
            DialogResult = false;
        }
    }
}
