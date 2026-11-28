using HermesPOS.Data.Repositories;
using HermesPOS.Models;
using HermesPOS.Views;
using Microsoft.Extensions.DependencyInjection;
using System;
using System.Data;
using HermesPOS.Data;
using Microsoft.EntityFrameworkCore;
using System.Windows;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Data;
using System.Windows.Input;

namespace HermesPOS.ViewModels
{
    public class SalesReportViewModel : INotifyPropertyChanged
    {
        private readonly IServiceScopeFactory _scopeFactory;
        private bool _busy;
        public Func<Task>? StockChanged { get; set; }
        private readonly IServiceProvider _serviceProvider;

        public ObservableCollection<Sale> Sales { get; set; } = new();

        private string _searchComments = string.Empty;

        public string SearchComments
        {
            get => _searchComments;
            set
            {
                _searchComments = value;
                OnPropertyChanged(nameof(SearchComments));
            }
        }

        private Sale _selectedSale;
        public Sale SelectedSale
        {
            get => _selectedSale;
            set
            {
                _selectedSale = value;
                OnPropertyChanged(nameof(SelectedSale));
                ((RelayCommand)DeleteSaleCommand).RaiseCanExecuteChanged();
            }
        }
        private decimal _totalAmount;
        public decimal TotalAmount
        {
            get => _totalAmount;
            set
            {
                _totalAmount = value;
                OnPropertyChanged(nameof(TotalAmount));
            }
        }


        public DateTime? FromDate { get; set; } = new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1);
        public DateTime? ToDate { get; set; } = DateTime.Today;

        public ICommand LoadSalesCommand { get; }
        public ICommand DeleteSaleCommand { get; }
        public ICommand EditSaleCommand { get; }

        public SalesReportViewModel(IServiceProvider serviceProvider)
        {
            _serviceProvider = serviceProvider;
            _scopeFactory = _serviceProvider.GetRequiredService<IServiceScopeFactory>();
            LoadSalesCommand = new RelayCommand(async () => await LoadSalesAsync());
            DeleteSaleCommand = new RelayCommand(async () => await DeleteSelectedSale(), () => SelectedSale != null);
            EditSaleCommand = new RelayCommand<Sale>(EditSale);
        }

        private async Task LoadSalesAsync()
        {
            if (_busy) return;
            _busy = true;
            try { await LoadSalesCoreAsync(); }
            catch (Exception ex) { MessageBox.Show(ex.Message, "Σφάλμα αναφοράς"); }
            finally { _busy = false; }
        }

        private async Task LoadSalesCoreAsync()
        {
            using var scope = _scopeFactory.CreateScope();
            var uow = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
            var sales = await uow.Sales.GetSalesByDateRangeAsync(
                FromDate ?? DateTime.MinValue,
                ToDate?.Date.AddDays(1).AddTicks(-1) ?? DateTime.MaxValue
            );

            Sales.Clear();
            var search = SearchComments?.Trim();

            foreach (var sale in sales)
            {
                if (!string.IsNullOrWhiteSpace(search))
                {
                    if (string.IsNullOrWhiteSpace(sale.Comments) ||
                        sale.Comments.IndexOf(
                            search,
                            StringComparison.OrdinalIgnoreCase) < 0)
                    {
                        continue;
                    }
                }

                Sales.Add(sale);
            }

            OnPropertyChanged(nameof(Sales));

            TotalAmount = Sales.Sum(s => s.TotalAmount);
        }

        private async Task DeleteSelectedSale()
        {
            if (_busy || SelectedSale == null) return;
            var id = SelectedSale.Id;
            _busy = true;
            try
            {
                if (MessageBox.Show("Θέλεις σίγουρα να διαγράψεις αυτή την πώληση;", "Επιβεβαίωση", MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes) return;
                using (var scope = _scopeFactory.CreateScope())
                {
                    var uow = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
                    var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
                    using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
                    await uow.Sales.DeleteAsync(id);
                    await uow.CompleteAsync();
                    await transaction.CommitAsync();
                }
                await LoadSalesCoreAsync();
                if (StockChanged != null) await StockChanged();
            }
            catch (Exception ex) { MessageBox.Show(ex.Message, "Σφάλμα διαγραφής ή ανανέωσης"); }
            finally { _busy = false; }
        }

        private async void EditSale(Sale sale)
        {
            if (_busy || sale == null) return;
            _busy = true;
            try
            {
                var window = _serviceProvider.GetRequiredService<EditSaleWindow>();
                window.LoadSale(sale);
                window.ShowDialog();
                await LoadSalesCoreAsync();
                if (StockChanged != null) await StockChanged();
            }
            catch (Exception ex) { MessageBox.Show(ex.Message, "Σφάλμα επεξεργασίας ή ανανέωσης"); }
            finally { _busy = false; }
        }

        public async Task OnTabSelected()
        {
            if (Sales.Count == 0)
                await LoadSalesAsync();
        }

        public event PropertyChangedEventHandler PropertyChanged;
        private void OnPropertyChanged(string propertyName) =>
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }
}
