using System.Windows;
using HermesPOS.ViewModels;

namespace HermesPOS.Views
{
    public partial class EditProductWindow : Window
    {
        public EditProductWindow(EditProductViewModel viewModel)
        {
            InitializeComponent();
            DataContext = viewModel;

            // Σύνδεση του event με το παράθυρο
            viewModel.RequestClose += Close;

            // Αποσύνδεση κατά το κλείσιμο
            Closed += (s, e) =>
            {
                viewModel.RequestClose -= Close;
            };
        }
    }
}