using HermesPOS.Models;
using HermesPOS.ViewModels;
using System.Windows;

namespace HermesPOS.Views
{
    public partial class EditSaleWindow : Window
    {
        private readonly EditSaleViewModel _viewModel;

        public EditSaleWindow(EditSaleViewModel viewModel)
        {
            InitializeComponent();

            _viewModel = viewModel;
            DataContext = _viewModel;

            // Σύνδεση του event με το κλείσιμο
            _viewModel.RequestClose += Close;

            // Αποσύνδεση του event όταν κλείσει το παράθυρο
            Closed += (s, e) =>
            {
                _viewModel.RequestClose -= Close;
            };
        }

        public void LoadSale(Sale sale)
        {
            _viewModel.Initialize(sale);
        }

        private void Cancel_Click(object sender, RoutedEventArgs e)
        {
            Close();
        }
    }
}