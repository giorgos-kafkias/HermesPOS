using System;
using System.Collections.Generic;
using System.Data;
using HermesPOS.Data;
using Microsoft.EntityFrameworkCore;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;
using System.Windows.Threading;
using HermesPOS.Data.Repositories;
using HermesPOS.Models;
using HermesPOS.Views;
using Microsoft.Extensions.DependencyInjection;
using static HermesPOS.ViewModels.MainViewModel;

namespace HermesPOS.ViewModels
{
    public class MainViewModel : INotifyPropertyChanged
    {
        private readonly IServiceScopeFactory _scopeFactory;
        private bool _busy;
        public bool CanEditCart => !_saving;
        private bool _saving;
        private readonly IServiceProvider _serviceProvider;
        private string _scannedBarcode;
        private decimal _totalPrice;
        private readonly DispatcherTimer _barcodeTimer;

        public ObservableCollection<CartItem> CartItems { get; set; }

        public string ScannedBarcode
        {
            get => _scannedBarcode;
            set
            {
                _scannedBarcode = value;
                OnPropertyChanged(nameof(ScannedBarcode));

                // 🔔 ενημέρωσε το κουμπί ότι άλλαξαν οι προϋποθέσεις
                ((AsyncRelayCommand)AddProductCommand).RaiseCanExecuteChanged();
            }
        }

        public class CartItem : INotifyPropertyChanged
        {
            public Product Product { get; set; }
            private int _quantity;
            private decimal _price;
            private readonly Action _onQuantityOrPriceChanged;
            public ICommand IncreaseQuantityCommand { get; }
            public ICommand DecreaseQuantityCommand { get; }
            public bool HasWholesaleOption => Product.WholesalePrice.HasValue;

            private bool _useWholesalePrice;
            public bool UseWholesalePrice
            {
                get => _useWholesalePrice;
                set
                {
                    _useWholesalePrice = value;

                    // ➕ Αν έχει χονδρική τιμή, την εφαρμόζουμε
                    if (_useWholesalePrice && Product.WholesalePrice.HasValue)
                        Price = Product.WholesalePrice.Value;
                    else
                        Price = Product.Price;

                    // ✅ Ενημερώνουμε και το TextBox
                    PriceString = Price.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture);

                    OnPropertyChanged(nameof(UseWholesalePrice));
                }
            }


            // Εμφάνιση δίπλα στο checkbox
            public string WholesalePriceDisplay =>
                Product.WholesalePrice.HasValue ? $"({Product.WholesalePrice.Value:0.00} €)" : string.Empty;

            public int Quantity
            {
                get => _quantity;
                set
                {
                    if (_quantity != value)
                    {
                        if (value > Product.Stock)
                        {
                            System.Windows.MessageBox.Show(
                                $"Το απόθεμα για το προϊόν \"{Product.Name}\" είναι {Product.Stock}.",
                                "Μη διαθέσιμη ποσότητα",
                                System.Windows.MessageBoxButton.OK,
                                System.Windows.MessageBoxImage.Warning
                            );
                            return;
                        }

                        _quantity = value;
                        OnPropertyChanged(nameof(Quantity));
                        OnPropertyChanged(nameof(TotalPrice));
                        _onQuantityOrPriceChanged?.Invoke();
                    }
                }
            }
            private string _priceString;
            public string PriceString
            {
                get => _priceString;
                set
                {
                    if (_priceString != value)
                    {
                        _priceString = value;

                        // Επιτρέπουμε και τελεία και κόμμα
                        var clean = value?.Replace(',', '.') ?? "";

                        if (decimal.TryParse(clean, System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out var parsed))
                        {
                            Price = parsed;
                        }

                        OnPropertyChanged(nameof(PriceString));
                    }
                }
            }

            // ✅ Editable τιμή από το textbox
            public decimal Price
            {
                get => _price;
                set
                {
                    if (_price != value)
                    {
                        _price = value;
                        OnPropertyChanged(nameof(Price));
                        OnPropertyChanged(nameof(TotalPrice));
                        _onQuantityOrPriceChanged?.Invoke();
                    }
                }
            }

            public decimal TotalPrice => Quantity * Price;

            public CartItem(Product product, Action onQuantityOrPriceChanged)
            {
                Product = product;
                _quantity = 1;
                _price = product.Price;
                _priceString = _price.ToString("0.00");
                _onQuantityOrPriceChanged = onQuantityOrPriceChanged;

                IncreaseQuantityCommand = new RelayCommand(IncreaseQuantity);
                DecreaseQuantityCommand = new RelayCommand(DecreaseQuantity);
            }
            private void IncreaseQuantity()
            {
                if (Quantity < Product.Stock)
                {
                    Quantity++;
                }
                else
                {
                    MessageBox.Show(
                        $"Το μέγιστο διαθέσιμο απόθεμα είναι {Product.Stock}.",
                        "Περιορισμός αποθέματος",
                        MessageBoxButton.OK,
                        MessageBoxImage.Information);
                }
            }

            private void DecreaseQuantity()
            {
                if (Quantity > 1)
                {
                    Quantity--;
                }
            }
            public event PropertyChangedEventHandler PropertyChanged;
            protected void OnPropertyChanged(string propertyName) =>
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }

        private string _comments = string.Empty;

        public string Comments
        {
            get => _comments;
            set
            {
                _comments = value;
                OnPropertyChanged(nameof(Comments));
            }
        }
        public decimal TotalPrice
        {
            get => _totalPrice;
            set
            {
                _totalPrice = value;
                OnPropertyChanged(nameof(TotalPrice));
            }
        }

        public ICommand AddProductCommand { get; }
        public ICommand CompleteTransactionCommand { get; }
        public ICommand OpenLowStockViewCommand { get; }
        public ICommand RemoveProductCommand { get; }
        public ICommand EmptyCartCommand { get; }
        public ICommand OpenReceiveStockViewCommand { get; }

        public MainViewModel(IServiceScopeFactory scopeFactory, IServiceProvider serviceProvider)
        {
            _scopeFactory = scopeFactory;
            _serviceProvider = serviceProvider;
            CartItems = new ObservableCollection<CartItem>();

            UpdateTotalPrice();

            EmptyCartCommand = new RelayCommand(EmptyCart, CanEmptyCart);
            RemoveProductCommand = new RelayCommand<CartItem>(RemoveProduct);
            AddProductCommand = new AsyncRelayCommand(AddProductByBarcode, CanManuallyAdd);
            CompleteTransactionCommand = new AsyncRelayCommand(CompleteTransaction);
        }

        public async Task AddProductByBarcode()
        {
            if (_busy || string.IsNullOrWhiteSpace(ScannedBarcode))
                return;

            _busy = true;
            try
            {
                using var scope = _scopeFactory.CreateScope();
                var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
                var product = await unitOfWork.Products.GetByBarcodeAsync(ScannedBarcode.Trim());
                if (product != null)
                {
                    // 🛑 Έλεγχος αν το απόθεμα είναι μηδέν
                    if (product.Stock <= 0)
                    {
                        MessageBox.Show($"Το προϊόν \"{product.Name}\" δεν έχει διαθέσιμο απόθεμα.", "Μη διαθέσιμο", MessageBoxButton.OK, MessageBoxImage.Warning);
                        ScannedBarcode = string.Empty;
                        return;
                    }

                    // 🚫 Μπλοκάρισμα αν είναι ανενεργό
                    if (!product.IsActive)
                    {
                        MessageBox.Show(
                            $"Το προϊόν \"{product.Name}\" είναι ανενεργό και δεν μπορεί να πουληθεί.",
                            "Ανενεργό προϊόν", MessageBoxButton.OK, MessageBoxImage.Warning);
                        ScannedBarcode = string.Empty;
                        return;
                    }

                    var existingCartItem = CartItems.FirstOrDefault(c => c.Product.Id == product.Id);

                    if (existingCartItem != null)
                    {
                        // ✅ Έλεγχος να μη ξεπερνάμε το διαθέσιμο απόθεμα
                        existingCartItem.Product.Stock = product.Stock;
                        if (existingCartItem.Quantity < product.Stock)
                        {
                            existingCartItem.Quantity++;
                        }
                        else
                        {
                            MessageBox.Show($"Δεν μπορείς να προσθέσεις περισσότερα. Απόθεμα: {product.Stock}.", "Περιορισμός", MessageBoxButton.OK, MessageBoxImage.Information);
                        }
                    }
                    else
                    {
                        CartItems.Add(new CartItem(product, UpdateTotalPrice));
                    }

                    UpdateTotalPrice();
                    ScannedBarcode = string.Empty;
                    OnPropertyChanged(nameof(CartItems));
                }
                else
                {
                    // 📢 Αν δεν βρεθεί προϊόν με αυτό το barcode
                    MessageBox.Show($"Το προϊόν με barcode \"{ScannedBarcode}\" δεν βρέθηκε.", "Μη διαθέσιμο προϊόν", MessageBoxButton.OK, MessageBoxImage.Error);
                    ScannedBarcode = string.Empty;
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "Σφάλμα αναζήτησης");
            }
            finally { _busy = false; }
        }


        private void UpdateTotalPrice()
        {
            TotalPrice = CartItems.Sum(c => c.TotalPrice);
            OnPropertyChanged(nameof(TotalPrice));
        }

        private bool CanManuallyAdd() =>
            !string.IsNullOrWhiteSpace(ScannedBarcode) && ScannedBarcode.Length <= 20;

        private void RemoveProduct(CartItem cartItem)
        {
            if (!_busy && cartItem != null)
            {
                CartItems.Remove(cartItem);
                UpdateTotalPrice();
            }
        }

        private bool CanEmptyCart() => CartItems.Count > 0;

        private void EmptyCart()
        {
            if (_busy) return;
            CartItems.Clear();
            Comments = string.Empty;
            UpdateTotalPrice();
            ((RelayCommand)EmptyCartCommand).RaiseCanExecuteChanged();
        }

        private async Task CompleteTransaction()
        {
            if (_busy || !CartItems.Any()) return;
            _busy = true;
            _saving = true;
            OnPropertyChanged(nameof(CanEditCart));
            try
            {
                var lines = CartItems.Select(c => new { ProductId = c.Product.Id, c.Quantity, c.Price }).ToList();
                var sale = new Sale
                {
                    SaleDate = DateTime.Now,
                    Comments = Comments?.Trim(),
                    TotalAmount = lines.Sum(i => i.Quantity * i.Price),
                    Items = new List<SaleItem>()
                };
                if (lines.Any(i => i.Quantity <= 0 || i.Price < 0))
                    throw new InvalidOperationException("Μη έγκυρη ποσότητα ή τιμή.");

                using (var scope = _scopeFactory.CreateScope())
                {
                    var uow = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
                    var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
                    using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
                    foreach (var group in lines.GroupBy(i => i.ProductId).OrderBy(g => g.Key))
                    {
                        var product = await uow.Products.GetByIdAsync(group.Key);
                        var quantity = group.Sum(i => i.Quantity);
                        if (product == null || !product.IsActive || product.Stock < quantity)
                            throw new InvalidOperationException($"Μη διαθέσιμο προϊόν ή ανεπαρκές απόθεμα (ID {group.Key}).");
                        product.Stock -= quantity;
                    }
                    foreach (var line in lines)
                        sale.Items.Add(new SaleItem { ProductId = line.ProductId, Quantity = line.Quantity, Price = line.Price });
                    await uow.Sales.AddSaleAsync(sale);
                    await uow.CompleteAsync();
                    await transaction.CommitAsync();
                }
                CartItems.Clear();
                TotalPrice = 0;
                Comments = string.Empty;
                ((RelayCommand)EmptyCartCommand).RaiseCanExecuteChanged();
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "Σφάλμα πώλησης", MessageBoxButton.OK, MessageBoxImage.Error);
            }
            finally { _busy = false; _saving = false; OnPropertyChanged(nameof(CanEditCart)); }
        }


        public event PropertyChangedEventHandler PropertyChanged;
        protected void OnPropertyChanged(string propertyName) =>
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }
}
