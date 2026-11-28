using Microsoft.Extensions.DependencyInjection;
using HermesPOS.Data;
using Microsoft.EntityFrameworkCore;
using System.Data;
using System.Linq;
using System;
using HermesPOS.Data.Repositories;
using HermesPOS.Helpers;
using HermesPOS.Models;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;

namespace HermesPOS.ViewModels
{
    public class EditProductViewModel : INotifyPropertyChanged
    {
        private readonly IServiceScopeFactory _scopeFactory;
        private string _barcode;
        private string _name;
        private string _priceText;
        private int _stock;
        private int _initialStock;
        private Category _selectedCategory;
        private Supplier _selectedSupplier;
        private string _wholesalePriceText;

        public Product Product { get; private set; }

        public string Barcode
        {
            get => _barcode;
            set
            {
                _barcode = value;
                OnPropertyChanged(nameof(Barcode));
            }
        }

        public string Name
        {
            get => _name;
            set
            {
                _name = value;
                OnPropertyChanged(nameof(Name));
            }
        }

        public string PriceText
        {
            get => _priceText;
            set
            {
                _priceText = value;
                OnPropertyChanged(nameof(PriceText));
            }
        }

        public string WholesalePriceText
        {
            get => _wholesalePriceText;
            set
            {
                _wholesalePriceText = value;
                OnPropertyChanged(nameof(WholesalePriceText));
            }
        }

        public int Stock
        {
            get => _stock;
            set
            {
                _stock = value;
                OnPropertyChanged(nameof(Stock));
            }
        }

        public ObservableCollection<Category> Categories { get; set; } = new();
        public ObservableCollection<Supplier> Suppliers { get; set; } = new();

        public Category SelectedCategory
        {
            get => _selectedCategory;
            set
            {
                _selectedCategory = value;
                OnPropertyChanged(nameof(SelectedCategory));
            }
        }

        public Supplier SelectedSupplier
        {
            get => _selectedSupplier;
            set
            {
                _selectedSupplier = value;
                OnPropertyChanged(nameof(SelectedSupplier));
            }
        }

        public ICommand SaveCommand { get; }
        public ICommand CancelCommand { get; }
        public event Action? RequestClose;

        // ✅ Constructor ΔΕΝ δέχεται Product
        public EditProductViewModel(IServiceScopeFactory scopeFactory)
        {
            _scopeFactory = scopeFactory;

            SaveCommand = new AsyncRelayCommand(SaveProduct);
            CancelCommand = new RelayCommand(CloseWindow);
        }

        // ✅ Μέθοδος αρχικοποίησης
        public void Initialize(Product product)
        {
            Product = product;

            // ✅ Γεμίζουμε τις τιμές
            Barcode = product.Barcode;
            Name = product.Name;
            PriceText = product.Price.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture);
            WholesalePriceText = product.WholesalePrice?.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture);
            Stock = product.Stock;
            _initialStock = product.Stock;
            SelectedCategory = product.Category;
            SelectedSupplier = product.Supplier;

            // ✅ Φόρτωση Κατηγοριών & Προμηθευτών
            LoadCategoriesAndSuppliers();
        }

        private async void LoadCategoriesAndSuppliers()
        {
            using var scope = _scopeFactory.CreateScope();
            var uow = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
            var categories = await uow.Categories.GetAllAsync();
            var suppliers = await uow.Suppliers.GetAllAsync();

            Categories.Clear();
            Suppliers.Clear();

            foreach (var category in categories)
                Categories.Add(category);

            foreach (var supplier in suppliers)
                Suppliers.Add(supplier);
            SelectedCategory = Categories.FirstOrDefault(c => c.Id == Product.CategoryId);
            SelectedSupplier = Suppliers.FirstOrDefault(c => c.Id == Product.SupplierId);
        }

        private async Task SaveProduct()
        {
            if (string.IsNullOrWhiteSpace(Barcode) ||
                string.IsNullOrWhiteSpace(Name) ||
                Stock < 0 ||
                SelectedCategory == null ||
                SelectedSupplier == null)
            {
                MessageBox.Show("Παρακαλώ συμπληρώστε όλα τα πεδία σωστά!", "Σφάλμα", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            if (!DecimalHelper.TryParseFlexibleDecimal(PriceText, out var parsedPrice) || parsedPrice <= 0)
            {
                MessageBox.Show("Λάθος τιμή!", "Σφάλμα", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            decimal? wholesalePrice = null;

            if (!string.IsNullOrWhiteSpace(WholesalePriceText) &&
                DecimalHelper.TryParseFlexibleDecimal(WholesalePriceText, out var parsedWholesale))
            {
                wholesalePrice = parsedWholesale;
            }

            try
            {
                using var scope = _scopeFactory.CreateScope();
                var uow = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
                var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
                using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
                var product = await uow.Products.GetByIdAsync(Product.Id);
                if (product == null) { MessageBox.Show("Το προϊόν δεν βρέθηκε."); return; }
                if (Stock != _initialStock && product.Stock != _initialStock)
                { MessageBox.Show("Το απόθεμα άλλαξε. Άνοιξε ξανά το προϊόν πριν το διορθώσεις."); return; }
                product.Barcode = Barcode;
                product.Name = Name;
                product.Price = parsedPrice;
                product.WholesalePrice = wholesalePrice;
                if (Stock != _initialStock) product.Stock = Stock;
                product.CategoryId = SelectedCategory.Id;
                product.SupplierId = SelectedSupplier.Id;
                await uow.CompleteAsync();
                await transaction.CommitAsync();
            }
            catch (Exception ex) { MessageBox.Show(ex.Message, "Σφάλμα αποθήκευσης"); return; }

            MessageBox.Show("Το προϊόν ενημερώθηκε επιτυχώς!", "Επιτυχία", MessageBoxButton.OK, MessageBoxImage.Information);
            CloseWindow();
        }

        private void CloseWindow()
        {
            RequestClose?.Invoke();
        }

        public event PropertyChangedEventHandler PropertyChanged;
        protected void OnPropertyChanged(string propertyName)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }
    }
}
