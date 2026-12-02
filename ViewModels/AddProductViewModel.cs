using HermesPOS.Data.Repositories;
using HermesPOS.Helpers;
using HermesPOS.Models;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Globalization;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;

namespace HermesPOS.ViewModels
{
    public class AddProductViewModel : INotifyPropertyChanged
    {
        private readonly IUnitOfWork _unitOfWork;

        private string _barcode;
        public string Barcode
        {
            get => _barcode;
            set
            {
                _barcode = value;
                OnPropertyChanged(nameof(Barcode));
            }
        }

        private string _priceText;
        public string PriceText
        {
            get => _priceText;
            set
            {
                _priceText = value;
                OnPropertyChanged(nameof(PriceText));
            }
        }

        private string _wholesalePriceText;
        public string WholesalePriceText
        {
            get => _wholesalePriceText;
            set
            {
                _wholesalePriceText = value;
                OnPropertyChanged(nameof(WholesalePriceText));
            }
        }

        private string _name;
        public string Name
        {
            get => _name;
            set
            {
                _name = value;
                OnPropertyChanged(nameof(Name));
            }
        }
        public decimal Price { get; private set; } // Η αριθμητική τιμή της τιμής του προϊόντος. Κρατάει την τελική τιμή που θα αποθηκευτεί στη βάση.
        private int _stock;
        public decimal? InvoiceQuantity { get; private set; }
        public bool IsInvoiceProduct => InvoiceQuantity.HasValue;
        public int Stock
        {
            get => _stock;
            set
            {
                _stock = value;
                OnPropertyChanged(nameof(Stock));
            }
        }
        public ObservableCollection<Category> Categories { get; set; }
        public ObservableCollection<Supplier> Suppliers { get; set; }
        private Category _selectedCategory;
        public Category SelectedCategory
        {
            get => _selectedCategory;
            set
            {
                _selectedCategory = value;
                OnPropertyChanged(nameof(SelectedCategory));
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
            }
        }
        public Action CloseAction { get; set; } // Ανάθεση αυτής της μεθόδου από το View

        public ICommand SaveProductCommand { get; } // Εντολή για αποθήκευση

        public AddProductViewModel(IUnitOfWork unitOfWork, string scannedBarcode = null, string productName = null, int? supplierId = null, int initialStock = 0, decimal? invoiceQuantity = null)
        {
            _unitOfWork = unitOfWork;

            Barcode = scannedBarcode ?? "";
            Name = productName ?? "";
            InvoiceQuantity = invoiceQuantity;
            Stock = IsInvoiceProduct ? 0 : initialStock;

            Categories = new ObservableCollection<Category>();
            Suppliers = new ObservableCollection<Supplier>();

            LoadCategoriesAndSuppliers(supplierId);

            SaveProductCommand = new AsyncRelayCommand(SaveProduct);
        }

        private async void LoadCategoriesAndSuppliers(int? supplierId = null)
        {
            var categories = await _unitOfWork.Categories.GetAllAsync();
            var suppliers = await _unitOfWork.Suppliers.GetAllAsync();

            Categories.Clear();
            Suppliers.Clear();

            foreach (var category in categories)
                Categories.Add(category);

            foreach (var supplier in suppliers)
                Suppliers.Add(supplier);

            // Αν ανοίξαμε τη φόρμα από παραλαβή,
            // επίλεξε αυτόματα τον σωστό προμηθευτή.
            if (supplierId.HasValue)
            {
                SelectedSupplier = Suppliers
                    .FirstOrDefault(s => s.Id == supplierId.Value);
            }
        }

        private async Task SaveProduct()
        {
            if (!DecimalHelper.TryParseFlexibleDecimal(PriceText, out var parsedPrice))
            {
                MessageBox.Show("Λάθος τιμή");
                return;
            }

            Price = parsedPrice;

            decimal? wholesalePrice = null;

            if (!string.IsNullOrWhiteSpace(WholesalePriceText))
            {
                if (DecimalHelper.TryParseFlexibleDecimal(WholesalePriceText, out var parsed))
                {
                    wholesalePrice = parsed;
                }
            }

            if (string.IsNullOrWhiteSpace(Barcode) ||
                string.IsNullOrWhiteSpace(Name) ||
                Price <= 0 ||
                Stock < 0 ||
                SelectedCategory == null ||
                SelectedSupplier == null)
            {
                MessageBox.Show("Παρακαλώ συμπληρώστε όλα τα πεδία σωστά!",
                    "Σφάλμα",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);

                return;
            }

            var normalizedBarcode = Barcode.Trim();

            var existingProduct = await _unitOfWork.Products.GetByBarcodeAsync(normalizedBarcode);

            if (existingProduct != null)
            {
                MessageBox.Show("Υπάρχει ήδη προϊόν με αυτό το barcode!",
                    "Διπλό barcode",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);

                return;
            }

            var newProduct = new Product
            {
                Barcode = Barcode,
                Name = Name,
                Price = Price,
                Stock = IsInvoiceProduct ? 0 : Stock,
                CategoryId = SelectedCategory.Id,
                SupplierId = SelectedSupplier.Id,
                WholesalePrice = wholesalePrice
            };

            await _unitOfWork.Products.AddAsync(newProduct);
            await _unitOfWork.CompleteAsync();

            AutoClosingMessageBox.Show("Το προϊόν προστέθηκε επιτυχώς!",
                "Επιτυχία",
                1000);

            CloseAction?.Invoke();
        }
        public static class AutoClosingMessageBox
        {
            [DllImport("user32.dll", CharSet = CharSet.Auto)]
            private static extern IntPtr FindWindow(string lpClassName, string lpWindowName);

            [DllImport("user32.dll", CharSet = CharSet.Auto)]
            private static extern int SendMessage(IntPtr hWnd, uint Msg, IntPtr wParam, IntPtr lParam);

            private const uint WM_CLOSE = 0x0010;

            public static void Show(string message, string title, int timeout = 1000) // ⏳ Κλείσιμο σε 2 δευτερόλεπτα
            {
                Task.Run(() =>
                {
                    IntPtr msgBox = IntPtr.Zero;
                    do
                    {
                        msgBox = FindWindow(null, title); // 🔍 Αναζήτηση του MessageBox
                        Task.Delay(500).Wait(); //  Επανάληψη μέχρι να βρεθεί
                    }
                    while (msgBox == IntPtr.Zero);

                    Task.Delay(timeout).Wait(); //  Αναμονή για το χρονικό όριο
                    SendMessage(msgBox, WM_CLOSE, IntPtr.Zero, IntPtr.Zero); // Κλείσιμο του MessageBox
                });

                MessageBox.Show(message, title, MessageBoxButton.OK, MessageBoxImage.Information);
            }
        }

        public event PropertyChangedEventHandler PropertyChanged;
        protected void OnPropertyChanged(string propertyName)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }
    }
}
