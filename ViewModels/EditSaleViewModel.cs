using HermesPOS.Models;
using HermesPOS.Data.Repositories;
using Microsoft.Extensions.DependencyInjection;
using System;
using System.Data;
using HermesPOS.Data;
using Microsoft.EntityFrameworkCore;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;

namespace HermesPOS.ViewModels
{
    public class EditSaleViewModel : INotifyPropertyChanged
    {
        private readonly IServiceScopeFactory _scopeFactory;
        private bool _saving;
        public bool CanEditSale => !_saving;
        private Sale _originalSale;
        private string _comments = string.Empty;

        // Event για το κλείσιμο του παραθύρου
        public event Action? RequestClose;

        public string Comments
        {
            get => _comments;
            set
            {
                _comments = value;
                OnPropertyChanged(nameof(Comments));
            }
        }

        public ObservableCollection<SaleItem> SaleItems { get; set; } = new();

        public ICommand SaveCommand { get; }

        public EditSaleViewModel(IServiceScopeFactory scopeFactory)
        {
            _scopeFactory = scopeFactory;

            SaveCommand = new RelayCommand(async () => await SaveChangesAsync());
        }

        public void Initialize(Sale sale)
        {
            _originalSale = sale;
            Comments = sale.Comments ?? string.Empty;
            SaleItems.Clear();

            foreach (var item in sale.Items)
            {
                SaleItems.Add(new SaleItem
                {
                    Id = item.Id,
                    ProductId = item.ProductId,
                    Product = item.Product,
                    Quantity = item.Quantity,
                    Price = item.Price,
                    SaleId = sale.Id
                });
            }
        }

        private async Task SaveChangesAsync()
        {
            if (_saving) return;
            _saving = true;
            OnPropertyChanged(nameof(CanEditSale));
            try
            {
                var lines = SaleItems.Select(i => new { i.Id, i.ProductId, i.Quantity, i.Price }).ToList();
                var comments = Comments?.Trim();
                if (lines.Count == 0 || lines.Any(i => i.Quantity <= 0 || i.Price < 0))
                    throw new InvalidOperationException("Μη έγκυρη ποσότητα, τιμή ή κενή πώληση.");
                using (var scope = _scopeFactory.CreateScope())
                {
                    var uow = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
                    var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
                    using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
                    var sale = await uow.Sales.GetByIdAsync(_originalSale.Id);
                    if (sale == null) throw new InvalidOperationException("Η πώληση δεν βρέθηκε.");
                    var old = sale.Items.ToList();
                    // Μην αντικαθιστάς αλλαγές που έγιναν μετά το άνοιγμα του παραθύρου.
                    if (sale.Comments != _originalSale.Comments || old.Count != _originalSale.Items.Count ||
                        old.Any(i => !_originalSale.Items.Any(o => o.Id == i.Id && o.ProductId == i.ProductId && o.Quantity == i.Quantity && o.Price == i.Price)))
                        throw new InvalidOperationException("Η πώληση έχει αλλάξει. Άνοιξέ την ξανά.");
                    if (lines.Where(i => i.Id != 0).GroupBy(i => i.Id).Any(g => g.Count() > 1) ||
                        lines.Any(i => i.Id != 0 && !old.Any(o => o.Id == i.Id && o.ProductId == i.ProductId)))
                        throw new InvalidOperationException("Μη έγκυρες γραμμές πώλησης.");
                    foreach (var id in old.Select(i => i.ProductId).Union(lines.Select(i => i.ProductId)).OrderBy(i => i))
                    {
                        var difference = lines.Where(i => i.ProductId == id).Sum(i => i.Quantity) - old.Where(i => i.ProductId == id).Sum(i => i.Quantity);
                        if (difference == 0) continue;
                        var product = await uow.Products.GetByIdAsync(id);
                        if (product == null || (difference > 0 && (!product.IsActive || product.Stock < difference)))
                            throw new InvalidOperationException($"Ανεπαρκές απόθεμα ή μη διαθέσιμο προϊόν (ID {id}).");
                        product.Stock -= difference;
                    }
                    foreach (var item in old)
                    {
                        var line = lines.FirstOrDefault(i => i.Id == item.Id);
                        if (line == null) db.SaleItems.Remove(item);
                        else { item.Quantity = line.Quantity; item.Price = line.Price; }
                    }
                    foreach (var line in lines.Where(i => i.Id == 0))
                        sale.Items.Add(new SaleItem { ProductId = line.ProductId, Quantity = line.Quantity, Price = line.Price });
                    sale.TotalAmount = lines.Sum(i => i.Quantity * i.Price);
                    sale.Comments = comments;
                    await uow.CompleteAsync();
                    await transaction.CommitAsync();
                }
                MessageBox.Show("Η πώληση αποθηκεύτηκε.", "Επιτυχία", MessageBoxButton.OK, MessageBoxImage.Information);
                RequestClose?.Invoke();
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "Σφάλμα αποθήκευσης", MessageBoxButton.OK, MessageBoxImage.Error);
            }
            finally { _saving = false; OnPropertyChanged(nameof(CanEditSale)); }
        }

        public event PropertyChangedEventHandler PropertyChanged;

        private void OnPropertyChanged(string name) =>
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
    }
}