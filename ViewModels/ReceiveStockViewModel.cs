using Microsoft.Extensions.DependencyInjection;
using HermesPOS.Data;
using Microsoft.EntityFrameworkCore;
using System.Data;
using System;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;
using System.Windows.Threading;
using HermesPOS.Data.Repositories;
using HermesPOS.Models;
using HermesPOS.Views;

namespace HermesPOS.ViewModels
{
    public class ReceiveStockViewModel : INotifyPropertyChanged
    {
        private readonly IServiceScopeFactory _scopeFactory;
        private string _scannedBarcode;
        private readonly DispatcherTimer _barcodeTimer;

        public ObservableCollection<ReceivedItem> ReceivedItems { get; set; }

        public string ScannedBarcode
        {
            get => _scannedBarcode;
            set
            {
                _scannedBarcode = value;
                OnPropertyChanged(nameof(ScannedBarcode));

                // Κάθε φορά που αλλάζει το barcode, κάνε restart τον timer
                _barcodeTimer.Stop();

                if (!string.IsNullOrWhiteSpace(_scannedBarcode) && _scannedBarcode.Length >= 3)
                {
                    _barcodeTimer.Start();
                }
            }
        }

        public ICommand CompleteReceptionCommand { get; }
        public Func<Task>? StockChanged { get; set; }
        private bool _busy;

        public ReceiveStockViewModel(IServiceScopeFactory scopeFactory)
        {
            _scopeFactory = scopeFactory;
            ReceivedItems = new ObservableCollection<ReceivedItem>();

            CompleteReceptionCommand = new AsyncRelayCommand(CompleteReception);

            // Αρχικοποίηση του timer για barcode scanning
            _barcodeTimer = new DispatcherTimer
            {
                Interval = TimeSpan.FromMilliseconds(300)
            };
            _barcodeTimer.Tick += BarcodeTimer_Tick;
        }

        private async void BarcodeTimer_Tick(object sender, EventArgs e)
        {
            _barcodeTimer.Stop();
            try { await AddReceivedProduct(); }
            catch (Exception ex) { MessageBox.Show(ex.Message, "Σφάλμα σάρωσης"); }
        }

        private async Task AddReceivedProduct()
        {
            if (_busy) return;
            using var scope = _scopeFactory.CreateScope();
            var uow = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
            var barcode = ScannedBarcode?.Trim();
            var product = await uow.Products.GetByBarcodeAsync(barcode);

            if (product == null)
            {
                var result = MessageBox.Show("Το barcode δεν βρέθηκε! Θέλετε να προσθέσετε νέο προϊόν;", "Νέο Προϊόν", MessageBoxButton.YesNo, MessageBoxImage.Question);

                if (result == MessageBoxResult.Yes)
                {
                    var viewModel = new AddProductViewModel(uow, barcode);
                    var addProductView = new AddProductView(viewModel);
                    addProductView.ShowDialog();
                }

                ScannedBarcode = string.Empty;
                return;
            }

            var existingItem = ReceivedItems.FirstOrDefault(p => p.Product.Id == product.Id);

            if (existingItem != null)
            {
                existingItem.Quantity++;
            }
            else
            {
                ReceivedItems.Add(new ReceivedItem(product, 1));
            }

            ScannedBarcode = string.Empty;
            OnPropertyChanged(nameof(ReceivedItems));
        }

        private async Task CompleteReception()
        {
            if (_busy || ReceivedItems.Count == 0) return;
            _busy = true;
            try
            {
                var items = ReceivedItems.Select(i => (Id: i.Product.Id, Quantity: i.Quantity)).ToList();
                if (items.Any(i => i.Quantity <= 0)) { MessageBox.Show("Μη έγκυρη ποσότητα."); return; }
                using var scope = _scopeFactory.CreateScope();
                var uow = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
                var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
                using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
                foreach (var item in items.GroupBy(i => i.Id))
                {
                    var product = await uow.Products.GetByIdAsync(item.Key);
                    if (product == null) { MessageBox.Show("Το προϊόν δεν βρέθηκε."); return; }
                    product.Stock = checked(product.Stock + item.Sum(i => i.Quantity));
                }
                await uow.CompleteAsync();
                await transaction.CommitAsync();
                ReceivedItems.Clear();
                OnPropertyChanged(nameof(ReceivedItems));
                if (StockChanged != null) await StockChanged();
            }
            catch (Exception ex) { MessageBox.Show(ex.Message, "Σφάλμα παραλαβής ή ανανέωσης"); }
            finally { _busy = false; }

        }

        public event PropertyChangedEventHandler PropertyChanged;
        protected void OnPropertyChanged(string propertyName)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }
    }

    public class ReceivedItem : INotifyPropertyChanged
    {
        public Product Product { get; set; }
        private int _quantity;

        public int Quantity
        {
            get => _quantity;
            set
            {
                if (_quantity != value)
                {
                    _quantity = value;
                    OnPropertyChanged(nameof(Quantity));
                }
            }
        }

        public ReceivedItem(Product product, int quantity)
        {
            Product = product;
            _quantity = quantity;
        }



        public event PropertyChangedEventHandler PropertyChanged;
        protected void OnPropertyChanged(string propertyName)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }
    }
}
