using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;

namespace SatisTakip;

public partial class MainWindow : Window
{
    private readonly StorageService _storage;
    private List<DrinkProduct> _products = new();
    private ActiveShiftState _activeShift = new();
    private List<EndOfDayReport> _history = new();

    private readonly ObservableCollection<DrinkProduct> _observableProducts = new();
    private readonly ObservableCollection<SaleTransaction> _liveTransactionsView = new();
    private readonly ObservableCollection<EndOfDayReport> _historyView = new();

    // Mini customer calculator (in-memory convenience counter)
    private readonly List<(string ProductId, string Name, int Qty, decimal Amount)> _customerOrder = new();

    private int _selectedMultiplier = 1;
    private readonly DispatcherTimer _clockTimer;

    public MainWindow()
    {
        InitializeComponent();

        _storage = new StorageService();
        LoadAllData();

        ItemsDrinks.ItemsSource = _observableProducts;
        ListLiveProductSummary.ItemsSource = _observableProducts;
        ListLiveTransactions.ItemsSource = _liveTransactionsView;
        ListPastReports.ItemsSource = _historyView;

        UpdateMultiplierButtonsUI();
        RefreshUI();

        _clockTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        _clockTimer.Tick += (_, _) => TxtClock.Text = DateTime.Now.ToString("HH:mm:ss");
        TxtClock.Text = DateTime.Now.ToString("HH:mm:ss");
        _clockTimer.Start();
    }

    private void LoadAllData()
    {
        _products = _storage.LoadOrSeedProducts();
        _history = _storage.LoadHistory();

        int nextShiftNo = _history.Count > 0 ? _history.Max(h => h.ReportNumber) + 1 : 1;
        _activeShift = _storage.LoadOrCreateActiveShift(nextShiftNo);

        _observableProducts.Clear();
        foreach (var p in _products)
            _observableProducts.Add(p);

        _historyView.Clear();
        foreach (var h in _history)
            _historyView.Add(h);
    }

    private void RefreshUI()
    {
        // Recompute per-product active shift counts and revenues
        var grouped = _activeShift.Transactions
            .GroupBy(t => t.ProductId)
            .ToDictionary(
                g => g.Key,
                g => (Count: g.Sum(x => x.QuantityDelta), Rev: g.Sum(x => x.TotalAmount)));

        foreach (var prod in _observableProducts)
        {
            if (grouped.TryGetValue(prod.Id, out var stat))
            {
                prod.CurrentSoldCount = stat.Count;
                prod.CurrentRevenue = stat.Rev;
            }
            else
            {
                prod.CurrentSoldCount = 0;
                prod.CurrentRevenue = 0;
            }
        }

        int totalItems = _activeShift.Transactions.Sum(t => t.QuantityDelta);
        decimal totalRev = _activeShift.Transactions.Sum(t => t.TotalAmount);

        TxtActiveTotalItems.Text = $"{totalItems} adet";
        TxtActiveTotalRevenue.Text = $"{totalRev:N0} ₺";
        TxtShiftStatus.Text = $"Aktif Vardiya #{_activeShift.ShiftNumber}  •  Açılış: {_activeShift.StartedAt:dd.MM.yyyy HH:mm}";

        // Rebuild live transaction feed (newest at top)
        _liveTransactionsView.Clear();
        for (int i = _activeShift.Transactions.Count - 1; i >= 0; i--)
        {
            _liveTransactionsView.Add(_activeShift.Transactions[i]);
        }

        TxtEmptyTransactions.Visibility = _liveTransactionsView.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        BtnUndoLast.IsEnabled = _activeShift.Transactions.Count > 0;

        BtnTabHistory.Content = $"📊 Geçmiş Gün Sonu Logları ({_historyView.Count})";
        TxtNoHistory.Visibility = _historyView.Count == 0 ? Visibility.Visible : Visibility.Collapsed;

        RefreshCustomerBillUI();
    }

    private void RefreshCustomerBillUI()
    {
        var netCustomer = _customerOrder
            .GroupBy(c => c.ProductId)
            .Select(g => new
            {
                Name = g.Last().Name,
                Qty = g.Sum(x => x.Qty),
                Amt = g.Sum(x => x.Amount)
            })
            .Where(x => x.Qty > 0)
            .ToList();

        if (netCustomer.Count == 0)
        {
            TxtCustomerTotal.Text = "0 ₺";
            TxtCustomerItems.Text = "Yeni sipariş için ürünlere tıklayın";
            BdCustomerBill.BorderBrush = new SolidColorBrush(Color.FromRgb(51, 65, 85));
        }
        else
        {
            decimal sum = netCustomer.Sum(x => x.Amt);
            TxtCustomerTotal.Text = $"{sum:N0} ₺";
            TxtCustomerItems.Text = string.Join(", ", netCustomer.Select(x => $"{x.Qty}x {x.Name}"));
            BdCustomerBill.BorderBrush = new SolidColorBrush(Color.FromRgb(245, 158, 11));
        }
    }

    // ==================== MULTIPLIER ====================
    private void BtnMultiplier_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button btn && int.TryParse(btn.Tag?.ToString(), out int mult))
        {
            _selectedMultiplier = mult;
            UpdateMultiplierButtonsUI();
        }
    }

    private void UpdateMultiplierButtonsUI()
    {
        Button[] buttons = { BtnMult1, BtnMult2, BtnMult3, BtnMult4, BtnMult5 };
        foreach (var b in buttons)
        {
            bool active = b.Tag?.ToString() == _selectedMultiplier.ToString();
            b.Background = active
                ? new SolidColorBrush(Color.FromRgb(2, 132, 199))
                : new SolidColorBrush(Color.FromRgb(30, 41, 59));
            b.BorderBrush = active
                ? new SolidColorBrush(Color.FromRgb(56, 189, 248))
                : new SolidColorBrush(Color.FromRgb(51, 65, 85));
            b.Foreground = Brushes.White;
        }
    }

    private void BtnResetCustomerBill_Click(object sender, RoutedEventArgs e)
    {
        _customerOrder.Clear();
        RefreshCustomerBillUI();
    }

    // ==================== SELL & DECREMENT ====================
    private void BtnSellDrink_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: DrinkProduct prod })
            return;

        int qty = _selectedMultiplier;
        decimal total = qty * prod.Price;

        var tx = new SaleTransaction
        {
            Timestamp = DateTime.Now,
            ProductId = prod.Id,
            ProductName = prod.Name,
            QuantityDelta = qty,
            UnitPrice = prod.Price,
            TotalAmount = total
        };

        _activeShift.Transactions.Add(tx);
        _storage.SaveActiveShift(_activeShift);
        _storage.AppendLiveLog($"SATIŞ : +{qty}x {prod.Name} ({qty} x {prod.Price:N0} TL = {total:N0} TL)");

        _customerOrder.Add((prod.Id, prod.Name, qty, total));

        if (ChkAutoResetMult.IsChecked == true && _selectedMultiplier != 1)
        {
            _selectedMultiplier = 1;
            UpdateMultiplierButtonsUI();
        }

        RefreshUI();
    }

    private void BtnDecrementDrink_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: DrinkProduct prod })
            return;

        if (prod.CurrentSoldCount <= 0)
            return;

        // Use most recent positive unit price of this product in the current shift
        var lastPositive = _activeShift.Transactions
            .LastOrDefault(t => t.ProductId == prod.Id && t.QuantityDelta > 0);

        decimal unitPrice = lastPositive?.UnitPrice ?? prod.Price;

        var tx = new SaleTransaction
        {
            Timestamp = DateTime.Now,
            ProductId = prod.Id,
            ProductName = prod.Name,
            QuantityDelta = -1,
            UnitPrice = unitPrice,
            TotalAmount = -unitPrice
        };

        _activeShift.Transactions.Add(tx);
        _storage.SaveActiveShift(_activeShift);
        _storage.AppendLiveLog($"DÜŞÜM : -1x {prod.Name} (-{unitPrice:N0} TL)");

        _customerOrder.Add((prod.Id, prod.Name, -1, -unitPrice));
        RefreshUI();
    }

    private void BtnUndoLast_Click(object sender, RoutedEventArgs e)
    {
        if (_activeShift.Transactions.Count == 0)
            return;

        var last = _activeShift.Transactions[^1];
        _activeShift.Transactions.RemoveAt(_activeShift.Transactions.Count - 1);
        _storage.SaveActiveShift(_activeShift);
        _storage.AppendLiveLog($"GERİ ALINDI : ({last.ActionSummary} | {last.TotalAmount:N0} TL işlemi iptal edildi)");

        if (_customerOrder.Count > 0)
            _customerOrder.RemoveAt(_customerOrder.Count - 1);

        RefreshUI();
    }

    // ==================== SUB-PANELS (LIVE LOG vs SUMMARY) ====================
    private void BtnSubLiveLog_Click(object sender, RoutedEventArgs e)
    {
        SubPanelTransactions.Visibility = Visibility.Visible;
        SubPanelSummary.Visibility = Visibility.Collapsed;

        BtnSubLiveLog.Background = new SolidColorBrush(Color.FromRgb(30, 41, 59));
        BtnSubLiveLog.BorderBrush = new SolidColorBrush(Color.FromRgb(56, 189, 248));
        BtnSubLiveLog.Foreground = Brushes.White;

        BtnSubSummary.Background = Brushes.Transparent;
        BtnSubSummary.BorderBrush = new SolidColorBrush(Color.FromRgb(51, 65, 85));
        BtnSubSummary.Foreground = new SolidColorBrush(Color.FromRgb(148, 163, 184));
    }

    private void BtnSubSummary_Click(object sender, RoutedEventArgs e)
    {
        SubPanelTransactions.Visibility = Visibility.Collapsed;
        SubPanelSummary.Visibility = Visibility.Visible;

        BtnSubSummary.Background = new SolidColorBrush(Color.FromRgb(30, 41, 59));
        BtnSubSummary.BorderBrush = new SolidColorBrush(Color.FromRgb(56, 189, 248));
        BtnSubSummary.Foreground = Brushes.White;

        BtnSubLiveLog.Background = Brushes.Transparent;
        BtnSubLiveLog.BorderBrush = new SolidColorBrush(Color.FromRgb(51, 65, 85));
        BtnSubLiveLog.Foreground = new SolidColorBrush(Color.FromRgb(148, 163, 184));
    }

    // ==================== MANUAL END OF DAY (Z-REPORT) ====================
    private void BtnEndOfDay_Click(object sender, RoutedEventArgs e)
    {
        var previewLines = _products.Select(p =>
        {
            var txs = _activeShift.Transactions.Where(t => t.ProductId == p.Id).ToList();
            return new ProductSummaryLine
            {
                ProductId = p.Id,
                ProductName = p.Name,
                UnitPriceSnapshot = p.Price,
                SoldCount = txs.Sum(x => x.QuantityDelta),
                TotalRevenue = txs.Sum(x => x.TotalAmount)
            };
        }).ToList();

        var knownIds = _products.Select(p => p.Id).ToHashSet();
        foreach (var grp in _activeShift.Transactions.Where(t => !knownIds.Contains(t.ProductId)).GroupBy(t => t.ProductId))
        {
            var last = grp.Last();
            previewLines.Add(new ProductSummaryLine
            {
                ProductId = grp.Key,
                ProductName = last.ProductName,
                UnitPriceSnapshot = last.UnitPrice,
                SoldCount = grp.Sum(x => x.QuantityDelta),
                TotalRevenue = grp.Sum(x => x.TotalAmount)
            });
        }

        var dlg = new EndOfDayDialog(_activeShift.ShiftNumber, _activeShift.StartedAt, previewLines)
        {
            Owner = this
        };

        if (dlg.ShowDialog() == true)
        {
            var savedReport = _storage.FinalizeEndOfDay(_activeShift, _products, _history, dlg.NoteText);

            _historyView.Clear();
            foreach (var h in _history)
                _historyView.Add(h);

            // Start new clean day/shift
            _activeShift = new ActiveShiftState
            {
                ShiftNumber = savedReport.ReportNumber + 1,
                StartedAt = DateTime.Now,
                Transactions = new List<SaleTransaction>()
            };
            _storage.SaveActiveShift(_activeShift);
            _storage.AppendLiveLog($"=== YENİ GÜN / VARDİYA #{_activeShift.ShiftNumber} BAŞLADI ({_activeShift.StartedAt:dd.MM.yyyy HH:mm:ss}) ===");

            _customerOrder.Clear();
            RefreshUI();

            MessageBox.Show(
                $"Gün Sonu #{savedReport.ReportNumber} başarıyla kaydedildi!\n\n" +
                $"• Satılan Toplam Ürün: {savedReport.TotalItemsSold} adet\n" +
                $"• Genel Toplam Ciro: {savedReport.GrandTotalRevenue:N0} ₺\n" +
                $"• Rapor Dosyası:\n{savedReport.ReportFilePath}\n\n" +
                $"Yeni vardiya (#{_activeShift.ShiftNumber}) sıfırlanarak başlatıldı.",
                "Gün Sonu Kaydedildi",
                MessageBoxButton.OK,
                MessageBoxImage.Information);
        }
    }

    // ==================== MAIN NAVIGATION TABS ====================
    private void BtnTabSales_Click(object sender, RoutedEventArgs e)
    {
        PanelSalesView.Visibility = Visibility.Visible;
        PanelHistoryView.Visibility = Visibility.Collapsed;

        BtnTabSales.Background = new SolidColorBrush(Color.FromRgb(2, 132, 199));
        BtnTabSales.BorderBrush = new SolidColorBrush(Color.FromRgb(56, 189, 248));
        BtnTabSales.Foreground = Brushes.White;

        BtnTabHistory.Background = Brushes.Transparent;
        BtnTabHistory.BorderBrush = Brushes.Transparent;
        BtnTabHistory.Foreground = new SolidColorBrush(Color.FromRgb(148, 163, 184));
    }

    private void BtnTabHistory_Click(object sender, RoutedEventArgs e)
    {
        PanelSalesView.Visibility = Visibility.Collapsed;
        PanelHistoryView.Visibility = Visibility.Visible;

        BtnTabHistory.Background = new SolidColorBrush(Color.FromRgb(2, 132, 199));
        BtnTabHistory.BorderBrush = new SolidColorBrush(Color.FromRgb(56, 189, 248));
        BtnTabHistory.Foreground = Brushes.White;

        BtnTabSales.Background = Brushes.Transparent;
        BtnTabSales.BorderBrush = Brushes.Transparent;
        BtnTabSales.Foreground = new SolidColorBrush(Color.FromRgb(148, 163, 184));

        if (ListPastReports.SelectedItem == null && _historyView.Count > 0)
            ListPastReports.SelectedIndex = 0;
    }

    private void ListPastReports_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (ListPastReports.SelectedItem is not EndOfDayReport rep)
        {
            PanelReportDetailContent.Visibility = Visibility.Collapsed;
            return;
        }

        PanelReportDetailContent.Visibility = Visibility.Visible;
        TxtDetailTitle.Text = $"Gün Sonu Raporu #{rep.ReportNumber}";
        TxtDetailPeriod.Text = $"Açılış: {rep.StartedAt:dd.MM.yyyy HH:mm:ss}   ->   Kapanış: {rep.ClosedAt:dd.MM.yyyy HH:mm:ss}";
        TxtDetailNote.Text = string.IsNullOrWhiteSpace(rep.Note) ? string.Empty : $"Not: {rep.Note}";
        TxtDetailNote.Visibility = string.IsNullOrWhiteSpace(rep.Note) ? Visibility.Collapsed : Visibility.Visible;
        TxtDetailTotals.Text = $"{rep.TotalItemsSold} adet  •  {rep.GrandTotalRevenue:N0} ₺";

        ListDetailProducts.ItemsSource = rep.ProductSummaries;
        ListDetailTransactions.ItemsSource = rep.Transactions.AsEnumerable().Reverse().ToList();
    }

    // ==================== MANAGE PRODUCTS & LOG FILES ====================
    private void BtnManageProducts_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new ProductManageDialog(_products) { Owner = this };
        if (dlg.ShowDialog() == true)
        {
            _products = dlg.UpdatedProducts;
            _storage.SaveProducts(_products);

            _observableProducts.Clear();
            foreach (var p in _products)
                _observableProducts.Add(p);

            _storage.AppendLiveLog("AYAR : Ürün ve fiyat listesi güncellendi.");
            RefreshUI();
        }
    }

    private void BtnOpenLogFolder_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            Process.Start(new ProcessStartInfo
            {
                FileName = _storage.BaseLogDir,
                UseShellExecute = true
            });
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Log klasörü açılamadı: {ex.Message}", "Hata", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void BtnOpenSelectedReportTxt_Click(object sender, RoutedEventArgs e)
    {
        if (ListPastReports.SelectedItem is not EndOfDayReport rep)
            return;

        try
        {
            if (!File.Exists(rep.ReportFilePath))
            {
                // Re-generate TXT if user deleted or moved it
                Directory.CreateDirectory(_storage.ReportsDir);
                string fallbackPath = Path.Combine(_storage.ReportsDir, $"GunSonu_{rep.ReportNumber:D3}_{rep.ClosedAt:yyyy-MM-dd_HH-mm-ss}.txt");
                File.WriteAllText(fallbackPath, StorageService.FormatReportText(rep), new System.Text.UTF8Encoding(true));
                rep.ReportFilePath = fallbackPath;
            }

            Process.Start(new ProcessStartInfo
            {
                FileName = rep.ReportFilePath,
                UseShellExecute = true
            });
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Rapor dosyası açılamadı: {ex.Message}", "Hata", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void BtnOpenCsv_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            if (File.Exists(_storage.CsvSummaryPath))
            {
                Process.Start(new ProcessStartInfo
                {
                    FileName = _storage.CsvSummaryPath,
                    UseShellExecute = true
                });
            }
            else
            {
                MessageBox.Show("Henüz gün sonu alınmadığı için CSV özeti oluşturulmadı.", "Bilgi", MessageBoxButton.OK, MessageBoxImage.Information);
            }
        }
        catch (Exception ex)
        {
            MessageBox.Show($"CSV dosyası açılamadı: {ex.Message}", "Hata", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }
}
