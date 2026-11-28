using HermesPOS.Data;
using HermesPOS.Data.Repositories;
using HermesPOS.Services;
using HermesPOS.ViewModels;
using HermesPOS.Views;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using System;
using System.Windows;

namespace HermesPOS
{
    public static class Program
    {
        [STAThread]
        public static void Main()
        {
            try
            {
                using var host = CreateHostBuilder().Build();

                // Ξεχωριστό scope για την αρχικοποίηση της βάσης.
                using (var migrationScope = host.Services.CreateScope())
                {
                    var db = migrationScope.ServiceProvider
                        .GetRequiredService<ApplicationDbContext>();
                    db.Database.Migrate();
                }

                // Scope εφαρμογής: συμβατό με τα υπάρχοντα ViewModels.
                using var applicationScope = host.Services.CreateScope();
                var app = new Application();
                var loginWindow = applicationScope.ServiceProvider
                    .GetRequiredService<LoginWindow>();

                app.Run(loginWindow);
            }
            catch (Exception ex)
            {
                System.Diagnostics.Trace.TraceError(ex.ToString());
                MessageBox.Show(
                    "Η εφαρμογή δεν μπορεί να συνεχίσει.\n\n" + ex.Message,
                    "HermesPOS - Σφάλμα",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);
                Environment.ExitCode = 1;
            }
        }

        private static IHostBuilder CreateHostBuilder()
        {
            return Host.CreateDefaultBuilder()
                .UseDefaultServiceProvider((context, options) =>
                {
                    options.ValidateScopes = true;
                    options.ValidateOnBuild = true;
                })
                .ConfigureServices((context, services) =>
                {
                    var conn = context.Configuration.GetConnectionString("DefaultConnection")
                               ?? throw new InvalidOperationException("Missing DefaultConnection");

                    services.AddDbContext<ApplicationDbContext>(options =>
                        options.UseSqlServer(conn),
                        ServiceLifetime.Scoped);
                    // 🔹 Προσθήκη των Repositories
                    services.AddScoped<IProductRepository, ProductRepository>();
                    services.AddScoped<ICategoryRepository, CategoryRepository>();
                    services.AddScoped<ISupplierRepository, SupplierRepository>();
                    services.AddScoped<ISaleRepository, SaleRepository>();
                    services.AddScoped<IStockReceptionRepository, StockReceptionRepository>();
                    services.AddScoped<IUnitOfWork, UnitOfWork>();

                    // 🔹 Προσθήκη των ViewModels
                    services.AddTransient<MainViewModel>();
                    services.AddTransient<LowStockProductsViewModel>();
                    services.AddTransient<ReceiveStockViewModel>();
                    services.AddTransient<AddProductViewModel>();
                    services.AddTransient<AdminPanelViewModel>();
                    services.AddTransient<EditProductViewModel>();
                    services.AddTransient<EditCategoryOrSupplierViewModel>();
                    services.AddTransient<BestsellerViewModel>();
                    services.AddTransient<SalesReportViewModel>();
                    services.AddTransient<EditSaleViewModel>();
                    services.AddTransient<QrReceptionViewModel>();
                    services.AddTransient<MassPriceUpdateViewModel>();

                    // 🔹 Προσθήκη των Views
                    services.AddTransient<MainWindow>();
                    services.AddTransient<LowStockProductsTab>();
                    services.AddTransient<ReceiveStockTab>();
                    services.AddTransient<AddProductView>();
                    services.AddTransient<AdminLoginWindow>();
                    services.AddTransient<AdminPanelWindow>();
                    services.AddTransient<LoginWindow>();
                    services.AddTransient<EditProductWindow>();
                    services.AddTransient<EditCategoryOrSupplierView>();
                    services.AddTransient<EditSaleWindow>();
                    services.AddTransient<MassPriceUpdateView>();
                    services.AddHttpClient<IStockReceptionService, StockReceptionService>();
                });
        }
    }
}