using System;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;
using HermesPOS.Data.Repositories;
using HermesPOS.Models;
using Microsoft.Extensions.DependencyInjection;
using HermesPOS.Views;

namespace HermesPOS.ViewModels
{
    public class AdminPanelViewModel : INotifyPropertyChanged
    {
        private readonly IServiceScopeFactory _scopeFactory;
        private readonly System.Threading.SemaphoreSlim _loadGate = new(1, 1);
        private readonly IServiceProvider _serviceProvider;

        // 🔹 Λίστες Δεδομένων
        public ObservableCollection<Product> Products { get; set; } = new();
        public ObservableCollection<Category> Categories { get; set; } = new();
        public ObservableCollection<Supplier> Suppliers { get; set; } = new();
        public BestsellerViewModel BestsellerViewModel { get; }
        public SalesReportViewModel SalesReportViewModel { get; }
        public ReceiveStockViewModel ReceiveStockViewModel { get; }
        public LowStockProductsViewModel LowStockViewModel { get; }
        public QrReceptionViewModel QrReceptionViewModel { get; }
        public MassPriceUpdateViewModel MassPriceUpdateViewModel { get; }



        // 🔹 Επιλεγμένα Στοιχεία
        private Product _selectedProduct;
        public Product SelectedProduct
        {
            get => _selectedProduct;
            set
            {
                _selectedProduct = value;
                OnPropertyChanged(nameof(SelectedProduct));
                UpdateCommandStates();
            }
        }

        //αναζήτηση στα προιοντα
        private string _searchText;
        public string SearchText
        {
            get => _searchText;
            set
            {
                _searchText = value;
                OnPropertyChanged(nameof(SearchText));
                ApplyProductFilter(); // Ανανεώνει τα φιλτραρισμένα προϊόντα
            }
        }

        public ObservableCollection<Product> FilteredProducts { get; set; } = new();


        private Category _selectedCategory;
        public Category SelectedCategory
        {
            get => _selectedCategory;
            set
            {
                _selectedCategory = value;
                OnPropertyChanged(nameof(SelectedCategory));
                UpdateCommandStates();
            }
        }

        private Supplier _selectedSupplier;
        public Supplier SelectedSupplier
        {
            get => _selectedSupplier;
            set
            {
                _selectedSupplier = value;
                OnPropertyChanged(nameof(SelectedSupplier));
                UpdateCommandStates();
            }
        }

        // 🔹 Εντολές (Commands)
        public ICommand AddProductCommand { get; }
        public ICommand EditProductCommand { get; }
        public ICommand DeleteProductCommand { get; }

        public ICommand AddCategoryCommand { get; }
        public ICommand EditCategoryCommand { get; }
        public ICommand DeleteCategoryCommand { get; }

        public ICommand AddSupplierCommand { get; }
        public ICommand EditSupplierCommand { get; }
        public ICommand DeleteSupplierCommand { get; }
        public ICommand ToggleActiveCommand { get; }
        public ICommand ExportSupplierProductsCommand { get; }


        public AdminPanelViewModel(IServiceScopeFactory scopeFactory, IServiceProvider serviceProvider)
        {
            _scopeFactory = scopeFactory;
            _serviceProvider = serviceProvider;



            // 🔹 Δημιουργία των Commands
            AddProductCommand = new RelayCommand(AddProduct);
            EditProductCommand = new RelayCommand(EditProduct, () => SelectedProduct != null);
            DeleteProductCommand = new RelayCommand(DeleteProduct, () => SelectedProduct != null);
            ToggleActiveCommand = new RelayCommand(ToggleActive, () => SelectedProduct != null);

            AddCategoryCommand = new RelayCommand(AddCategory);
            EditCategoryCommand = new RelayCommand(EditCategory, () => SelectedCategory != null);
            DeleteCategoryCommand = new RelayCommand(DeleteCategory, () => SelectedCategory != null);

            AddSupplierCommand = new RelayCommand(AddSupplier);
            EditSupplierCommand = new RelayCommand(EditSupplier, () => SelectedSupplier != null);
            DeleteSupplierCommand = new RelayCommand(DeleteSupplier, () => SelectedSupplier != null);
            BestsellerViewModel = _serviceProvider.GetRequiredService<BestsellerViewModel>();
            SalesReportViewModel = _serviceProvider.GetRequiredService<SalesReportViewModel>();

            LowStockViewModel = serviceProvider.GetRequiredService<LowStockProductsViewModel>();
            ReceiveStockViewModel = serviceProvider.GetRequiredService<ReceiveStockViewModel>();
            QrReceptionViewModel = _serviceProvider.GetRequiredService<QrReceptionViewModel>();
            ExportSupplierProductsCommand = new RelayCommand(ExportSupplierProducts, () => SelectedSupplier != null);
            MassPriceUpdateViewModel = _serviceProvider.GetRequiredService<MassPriceUpdateViewModel>();
            SalesReportViewModel.StockChanged = RefreshStockAsync;
            ReceiveStockViewModel.StockChanged = RefreshStockAsync;
            _ = LoadData();
        }

        private async Task RefreshStockAsync()
        {
            await LoadData();
            await LowStockViewModel.OnTabSelected();
        }

        private async Task LoadData()
        {
            await _loadGate.WaitAsync();
            try
            {
                using var scope = _scopeFactory.CreateScope();
                var uow = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
                var products = await uow.Products.GetAllAsync(null, "Category,Supplier");
                var categories = await uow.Categories.GetAllAsync();
                var suppliers = await uow.Suppliers.GetAllAsync();

                App.Current.Dispatcher.Invoke(() =>
                {
                    Products.Clear();
                    Categories.Clear();
                    Suppliers.Clear();

                    foreach (var product in products) Products.Add(product);
                    foreach (var category in categories) Categories.Add(category);
                    foreach (var supplier in suppliers) Suppliers.Add(supplier);

                    ApplyProductFilter(); // 👉 γέμισε και τη FilteredProducts με όλα τα προϊόντα
                });
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"❌ Σφάλμα: {ex.Message}");
            }
            finally { _loadGate.Release(); }
        }


        private void UpdateCommandStates()
        {
            ((RelayCommand)EditProductCommand).RaiseCanExecuteChanged();
            ((RelayCommand)DeleteProductCommand).RaiseCanExecuteChanged();
            ((RelayCommand)EditCategoryCommand).RaiseCanExecuteChanged();
            ((RelayCommand)DeleteCategoryCommand).RaiseCanExecuteChanged();
            ((RelayCommand)EditSupplierCommand).RaiseCanExecuteChanged();
            ((RelayCommand)DeleteSupplierCommand).RaiseCanExecuteChanged();
            ((RelayCommand)ExportSupplierProductsCommand).RaiseCanExecuteChanged();
            ((RelayCommand)ToggleActiveCommand).RaiseCanExecuteChanged();
        }

        private void AddProduct()
        {
            using var dialogScope = _scopeFactory.CreateScope();
            var addProductViewModel = dialogScope.ServiceProvider.GetRequiredService<AddProductViewModel>();
            var addProductWindow = new AddProductView(addProductViewModel);
            addProductWindow.ShowDialog();
            LoadData();
        }

        private void EditProduct()
        {
            if (SelectedProduct == null) return;

            using var dialogScope = _scopeFactory.CreateScope();
            var editProductViewModel = dialogScope.ServiceProvider.GetRequiredService<EditProductViewModel>();
            editProductViewModel.Initialize(SelectedProduct);

            var editProductWindow = new EditProductWindow(editProductViewModel);
            editProductWindow.ShowDialog();
            LoadData();
        }

        private async void DeleteProduct()
        {
            if (SelectedProduct == null) return;

            var confirm = MessageBox.Show(
                $"Θέλεις να απενεργοποιήσεις το προϊόν '{SelectedProduct.Name}' ;\n\n" +
                $"• Το ιστορικό πωλήσεων διατηρείται.\n" +
                $"• Μπορείς να ενεργοποιήσεις ξανά το προϊόν.",
                "Επιβεβαίωση διαγραφής",
                MessageBoxButton.YesNo,
                MessageBoxImage.Warning);

            if (confirm != MessageBoxResult.Yes) return;

            using var scope = _scopeFactory.CreateScope();
            var uow = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
            await uow.Products.DeleteAsync(SelectedProduct.Id);
            await uow.CompleteAsync();

            await LoadData();
            UpdateCommandStates();
        }

        private void AddCategory()
        {
            using var dialogScope = _scopeFactory.CreateScope();
            var viewModel = dialogScope.ServiceProvider.GetRequiredService<EditCategoryOrSupplierViewModel>();
            viewModel.Initialize(new Category(), null, async () => await LoadData());

            var window = new EditCategoryOrSupplierView(viewModel);
            window.ShowDialog();
        }

        private void EditCategory()
        {
            if (SelectedCategory == null) return;

            using var dialogScope = _scopeFactory.CreateScope();
            var viewModel = dialogScope.ServiceProvider.GetRequiredService<EditCategoryOrSupplierViewModel>();
            viewModel.Initialize(SelectedCategory, null, async () => await LoadData());

            var window = new EditCategoryOrSupplierView(viewModel);
            window.ShowDialog();
        }

        private async void DeleteCategory()
        {
            if (SelectedCategory == null) return;

            if (MessageBox.Show($"Θέλετε να διαγράψετε την κατηγορία '{SelectedCategory.Name}'?",
                "Επιβεβαίωση", MessageBoxButton.YesNo, MessageBoxImage.Warning) == MessageBoxResult.Yes)
            {
                using var scope = _scopeFactory.CreateScope();
                var uow = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
                await uow.Categories.DeleteAsync(SelectedCategory.Id);
                await uow.CompleteAsync();
                await LoadData();
            }
        }

        private void AddSupplier()
        {
            using var dialogScope = _scopeFactory.CreateScope();
            var viewModel = dialogScope.ServiceProvider.GetRequiredService<EditCategoryOrSupplierViewModel>();
            viewModel.Initialize(null, new Supplier(), async () => await LoadData());

            var window = new EditCategoryOrSupplierView(viewModel);
            window.ShowDialog();
        }

        private void EditSupplier()
        {
            if (SelectedSupplier == null) return;

            using var dialogScope = _scopeFactory.CreateScope();
            var viewModel = dialogScope.ServiceProvider.GetRequiredService<EditCategoryOrSupplierViewModel>();
            viewModel.Initialize(null, SelectedSupplier, async () => await LoadData());
            var window = new EditCategoryOrSupplierView(viewModel);
            window.ShowDialog();
        }

        private async void DeleteSupplier()
        {
            if (SelectedSupplier == null) return;

            if (MessageBox.Show($"Θέλετε να διαγράψετε τον προμηθευτή '{SelectedSupplier.Name}'?",
                "Επιβεβαίωση", MessageBoxButton.YesNo, MessageBoxImage.Warning) == MessageBoxResult.Yes)
            {
                using var scope = _scopeFactory.CreateScope();
                var uow = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
                await uow.Suppliers.DeleteAsync(SelectedSupplier.Id);
                await uow.CompleteAsync();
                await LoadData();
            }
        }
        private void ExportSupplierProducts()
        {
            if (SelectedSupplier == null) return;

            var supplierProducts = Products
                .Where(p => p.SupplierId == SelectedSupplier.Id)
                .OrderBy(p => p.Name)
                .ToList();

            if (!supplierProducts.Any())
            {
                MessageBox.Show(
                    "Δεν βρέθηκαν προϊόντα για τον συγκεκριμένο προμηθευτή.",
                    "Πληροφορία",
                    MessageBoxButton.OK,
                    MessageBoxImage.Information);
                return;
            }

            string fileName = $"Products_{SelectedSupplier.Name}.xlsx";

            ExcelExportHelper.ExportToExcel(supplierProducts, fileName);

            MessageBox.Show(
                $"Η εξαγωγή ολοκληρώθηκε:\n{fileName}",
                "Επιτυχία",
                MessageBoxButton.OK,
                MessageBoxImage.Information);
        }
        private void ApplyProductFilter()
        {
            FilteredProducts.Clear();

            var terms = (SearchText ?? "")
                .Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

            var filtered = terms.Length == 0
                ? Products
                : Products.Where(p =>
                {
                    var searchableText = string.Join(" ",
                        p.Name ?? "",
                        p.Barcode?.ToString() ?? "",
                        p.Category?.Name ?? "",
                        p.Supplier?.Name ?? ""
                    );

                    return terms.All(term =>
                        searchableText.Contains(
                            term,
                            StringComparison.OrdinalIgnoreCase));
                });

            foreach (var product in filtered)
                FilteredProducts.Add(product);
        }

        private async void ToggleActive()
        {
            if (SelectedProduct == null) return;

            using var scope = _scopeFactory.CreateScope();
            var uow = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
            var product = await uow.Products.GetByIdAsync(SelectedProduct.Id);
            if (product == null) return;
            product.IsActive = !product.IsActive;
            await uow.CompleteAsync();

            MessageBox.Show(
                product.IsActive
                    ? $"Το προϊόν \"{product.Name}\" ενεργοποιήθηκε."
                    : $"Το προϊόν \"{product.Name}\" απενεργοποιήθηκε.",
                "Ενημέρωση", MessageBoxButton.OK, MessageBoxImage.Information);

            await LoadData();
            UpdateCommandStates();
        }


        public event PropertyChangedEventHandler PropertyChanged;
        protected void OnPropertyChanged(string propertyName)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }
    }
}
