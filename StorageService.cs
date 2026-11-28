using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;

namespace SatisTakip;

public class StorageService
{
    private static readonly Encoding Utf8Bom = new UTF8Encoding(encoderShouldEmitUTF8Identifier: true);

    private static readonly JsonSerializerOptions JsonOpts = new()
    {
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };

    public string BaseLogDir { get; }
    public string ReportsDir { get; }
    public string SystemDataDir { get; }
    public string LiveLogPath { get; }
    public string CsvSummaryPath { get; }

    private readonly string _productsJsonPath;
    private readonly string _activeShiftJsonPath;
    private readonly string _historyJsonPath;

    public StorageService()
    {
        string appDir = Path.GetDirectoryName(Environment.ProcessPath) ?? AppContext.BaseDirectory;
        BaseLogDir = Path.Combine(appDir, "Loglar");
        ReportsDir = Path.Combine(BaseLogDir, "GunSonu_Raporlari");
        SystemDataDir = Path.Combine(BaseLogDir, "SistemVerisi");

        Directory.CreateDirectory(BaseLogDir);
        Directory.CreateDirectory(ReportsDir);
        Directory.CreateDirectory(SystemDataDir);

        LiveLogPath = Path.Combine(BaseLogDir, "Canli_Hareket_Logu.txt");
        CsvSummaryPath = Path.Combine(BaseLogDir, "GunSonu_Ozeti_Excel.csv");

        _productsJsonPath = Path.Combine(SystemDataDir, "urunler.json");
        _activeShiftJsonPath = Path.Combine(SystemDataDir, "aktif_vardiya.json");
        _historyJsonPath = Path.Combine(SystemDataDir, "gecmis_raporlar.json");
    }

    public List<DrinkProduct> LoadOrSeedProducts()
    {
        if (File.Exists(_productsJsonPath))
        {
            try
            {
                string json = File.ReadAllText(_productsJsonPath, Encoding.UTF8);
                var loaded = JsonSerializer.Deserialize<List<DrinkProduct>>(json, JsonOpts);
                if (loaded is { Count: > 0 })
                    return loaded;
            }
            catch
            {
                // Fall back to default list if corrupted
            }
        }

        var defaults = new List<DrinkProduct>
        {
            new() { Id = "cay",            Name = "Çay",                   Price = 50,  Category = "Sıcak İçecek",  AccentHex = "#EF4444" },
            new() { Id = "kola",           Name = "Kola",                  Price = 70,  Category = "Soğuk İçecek",  AccentHex = "#DC2626" },
            new() { Id = "espresso",       Name = "Espresso",              Price = 120, Category = "Kahve",         AccentHex = "#D97706" },
            new() { Id = "cappuccino",     Name = "Cappuccino",            Price = 160, Category = "Kahve",         AccentHex = "#F59E0B" },
            new() { Id = "latte",          Name = "Latte",                 Price = 150, Category = "Kahve",         AccentHex = "#FBBF24" },
            new() { Id = "americano",      Name = "Americano",             Price = 140, Category = "Kahve",         AccentHex = "#B45309" },
            new() { Id = "limonata",       Name = "Limonata",              Price = 130, Category = "Soğuk İçecek",  AccentHex = "#84CC16" },
            new() { Id = "galaxy_mor",     Name = "Galaxy Purple Mor",     Price = 160, Category = "Özel İçecek",   AccentHex = "#A855F7" },
            new() { Id = "galaxy_turuncu", Name = "Galaxy Purple Turuncu", Price = 160, Category = "Özel İçecek",   AccentHex = "#F97316" },
            new() { Id = "burn",           Name = "Burn",                  Price = 120, Category = "Enerji İçeceği",AccentHex = "#F43F5E" },
            new() { Id = "monster",        Name = "Monster",               Price = 150, Category = "Enerji İçeceği",AccentHex = "#22C55E" }
        };

        SaveProducts(defaults);
        return defaults;
    }

    public void SaveProducts(List<DrinkProduct> products)
    {
        WriteJsonAtomically(_productsJsonPath, products);
    }

    public ActiveShiftState LoadOrCreateActiveShift(int nextShiftNumberFallback)
    {
        if (File.Exists(_activeShiftJsonPath))
        {
            try
            {
                string json = File.ReadAllText(_activeShiftJsonPath, Encoding.UTF8);
                var state = JsonSerializer.Deserialize<ActiveShiftState>(json, JsonOpts);
                if (state != null)
                    return state;
            }
            catch
            {
                // Backup unreadable file just in case
                string backup = _activeShiftJsonPath + $".bak_{DateTime.Now:yyyyMMddHHmmss}";
                try { File.Copy(_activeShiftJsonPath, backup, true); } catch { }
            }
        }

        var fresh = new ActiveShiftState
        {
            ShiftNumber = nextShiftNumberFallback,
            StartedAt = DateTime.Now,
            Transactions = new List<SaleTransaction>()
        };
        SaveActiveShift(fresh);
        AppendLiveLog($"=== GÜN / VARDİYA #{fresh.ShiftNumber} BAŞLADI ({fresh.StartedAt:dd.MM.yyyy HH:mm:ss}) ===");
        return fresh;
    }

    public void SaveActiveShift(ActiveShiftState shift)
    {
        WriteJsonAtomically(_activeShiftJsonPath, shift);
    }

    public List<EndOfDayReport> LoadHistory()
    {
        if (File.Exists(_historyJsonPath))
        {
            try
            {
                string json = File.ReadAllText(_historyJsonPath, Encoding.UTF8);
                var list = JsonSerializer.Deserialize<List<EndOfDayReport>>(json, JsonOpts);
                if (list != null)
                    return list.OrderByDescending(r => r.ReportNumber).ToList();
            }
            catch
            {
                // Ignore
            }
        }
        return new List<EndOfDayReport>();
    }

    public void SaveHistory(List<EndOfDayReport> reports)
    {
        WriteJsonAtomically(_historyJsonPath, reports);
    }

    public void AppendLiveLog(string message)
    {
        try
        {
            string line = $"[{DateTime.Now:dd.MM.yyyy HH:mm:ss}] {message}{Environment.NewLine}";
            File.AppendAllText(LiveLogPath, line, Utf8Bom);
        }
        catch
        {
            // Prevent I/O glitch from crashing UI
        }
    }

    public EndOfDayReport FinalizeEndOfDay(
        ActiveShiftState activeShift,
        List<DrinkProduct> allProducts,
        List<EndOfDayReport> existingHistory,
        string note)
    {
        DateTime closedAt = DateTime.Now;
        int reportNo = existingHistory.Count > 0
            ? Math.Max(activeShift.ShiftNumber, existingHistory.Max(r => r.ReportNumber) + 1)
            : activeShift.ShiftNumber;

        var summaries = new List<ProductSummaryLine>();

        // Include all configured products in clean menu order
        foreach (var prod in allProducts)
        {
            var prodTxs = activeShift.Transactions.Where(t => t.ProductId == prod.Id).ToList();
            int count = prodTxs.Sum(t => t.QuantityDelta);
            decimal rev = prodTxs.Sum(t => t.TotalAmount);
            summaries.Add(new ProductSummaryLine
            {
                ProductId = prod.Id,
                ProductName = prod.Name,
                UnitPriceSnapshot = prod.Price,
                SoldCount = count,
                TotalRevenue = rev
            });
        }

        // Also include any deleted/legacy products that had transactions during this shift
        var knownIds = allProducts.Select(p => p.Id).ToHashSet();
        var extraGroups = activeShift.Transactions
            .Where(t => !knownIds.Contains(t.ProductId))
            .GroupBy(t => t.ProductId);

        foreach (var grp in extraGroups)
        {
            var last = grp.Last();
            summaries.Add(new ProductSummaryLine
            {
                ProductId = grp.Key,
                ProductName = last.ProductName,
                UnitPriceSnapshot = last.UnitPrice,
                SoldCount = grp.Sum(t => t.QuantityDelta),
                TotalRevenue = grp.Sum(t => t.TotalAmount)
            });
        }

        int totalItems = summaries.Sum(s => s.SoldCount);
        decimal grandTotal = summaries.Sum(s => s.TotalRevenue);

        string fileName = $"GunSonu_{reportNo:D3}_{closedAt:yyyy-MM-dd_HH-mm-ss}.txt";
        string reportPath = Path.Combine(ReportsDir, fileName);

        var report = new EndOfDayReport
        {
            ReportNumber = reportNo,
            StartedAt = activeShift.StartedAt,
            ClosedAt = closedAt,
            Note = note?.Trim() ?? string.Empty,
            TotalItemsSold = totalItems,
            GrandTotalRevenue = grandTotal,
            ReportFilePath = reportPath,
            ProductSummaries = summaries,
            Transactions = activeShift.Transactions.ToList()
        };

        // 1. Write formatted human-readable TXT report
        string txtContent = FormatReportText(report);
        File.WriteAllText(reportPath, txtContent, Utf8Bom);

        // 2. Append Excel-friendly CSV summary row
        AppendCsvSummary(report);

        // 3. Save in history JSON
        existingHistory.Insert(0, report);
        SaveHistory(existingHistory);

        // 4. Write live log closure marker
        AppendLiveLog($"=== GÜN SONU #{reportNo} ALINDI | Toplam Adet: {totalItems} | Toplam Ciro: {grandTotal:N0} ₺ | Dosya: {fileName} ===");

        return report;
    }

    public static string FormatReportText(EndOfDayReport report)
    {
        var tr = new CultureInfo("tr-TR");
        var sb = new StringBuilder();
        string eqLine = new('=', 68);
        string dashLine = new('-', 68);

        sb.AppendLine(eqLine);
        sb.AppendLine($"            İÇECEK SATIŞ - GÜN SONU RAPORU (#{report.ReportNumber})");
        sb.AppendLine(eqLine);
        sb.AppendLine($"Açılış Zamanı  : {report.StartedAt:dd.MM.yyyy HH:mm:ss}");
        sb.AppendLine($"Kapanış Zamanı : {report.ClosedAt:dd.MM.yyyy HH:mm:ss}");
        if (!string.IsNullOrWhiteSpace(report.Note))
            sb.AppendLine($"Not / Açıklama : {report.Note}");
        sb.AppendLine(dashLine);
        sb.AppendLine(string.Format(tr, "{0,-26} {1,12} {2,12} {3,14}", "ÜRÜN ADI", "BİRİM FİYAT", "SATILAN", "TOPLAM TUTAR"));
        sb.AppendLine(dashLine);

        foreach (var line in report.ProductSummaries)
        {
            string name = line.ProductName.Length > 26 ? line.ProductName[..26] : line.ProductName;
            string unitStr = $"{line.UnitPriceSnapshot.ToString("N0", tr)} TL";
            string soldStr = $"{line.SoldCount} adet";
            string revStr = $"{line.TotalRevenue.ToString("N0", tr)} TL";
            sb.AppendLine(string.Format(tr, "{0,-26} {1,12} {2,12} {3,14}", name, unitStr, soldStr, revStr));
        }

        sb.AppendLine(dashLine);
        sb.AppendLine($"TOPLAM SATILAN ÜRÜN : {report.TotalItemsSold} adet");
        sb.AppendLine($"GENEL TOPLAM CİRO   : {report.GrandTotalRevenue.ToString("N0", tr)} TL");
        sb.AppendLine(eqLine);
        sb.AppendLine();
        sb.AppendLine($"DETAYLI HAREKET LOGU ({report.Transactions.Count} işlem):");
        sb.AppendLine(dashLine);

        if (report.Transactions.Count == 0)
        {
            sb.AppendLine("Bu vardiyada satış hareketi kaydedilmedi.");
        }
        else
        {
            foreach (var tx in report.Transactions)
            {
                string sign = tx.QuantityDelta > 0 ? "+" : "";
                string tag = tx.QuantityDelta < 0 ? " [İPTAL/DÜŞÜM]" : "";
                sb.AppendLine($"[{tx.Timestamp:dd.MM.yyyy HH:mm:ss}] {sign}{tx.QuantityDelta}x {tx.ProductName,-22} ({tx.TotalAmount.ToString("N0", tr)} TL){tag}");
            }
        }

        sb.AppendLine(eqLine);
        return sb.ToString();
    }

    private void AppendCsvSummary(EndOfDayReport report)
    {
        try
        {
            bool exists = File.Exists(CsvSummaryPath);
            var sb = new StringBuilder();
            if (!exists)
            {
                sb.AppendLine("GunSonuNo;AcilisZamani;KapanisZamani;ToplamSatilanAdet;GenelToplamTL;Not;UrunDetaylari");
            }

            string details = string.Join(" | ",
                report.ProductSummaries
                    .Where(p => p.SoldCount != 0)
                    .Select(p => $"{p.ProductName}: {p.SoldCount} adet ({p.TotalRevenue:0} TL)"));

            if (string.IsNullOrEmpty(details))
                details = "Satış yok";

            string safeNote = (report.Note ?? string.Empty).Replace(";", ",").Replace("\r", " ").Replace("\n", " ");
            string safeDetails = details.Replace(";", ",");

            sb.AppendLine($"{report.ReportNumber};{report.StartedAt:dd.MM.yyyy HH:mm:ss};{report.ClosedAt:dd.MM.yyyy HH:mm:ss};{report.TotalItemsSold};{report.GrandTotalRevenue:0};{safeNote};{safeDetails}");
            File.AppendAllText(CsvSummaryPath, sb.ToString(), Utf8Bom);
        }
        catch
        {
            // Ignore if file is currently locked open in Excel; TXT and JSON are already saved!
        }
    }

    private static void WriteJsonAtomically<T>(string targetPath, T data)
    {
        string tempPath = targetPath + ".tmp";
        string json = JsonSerializer.Serialize(data, JsonOpts);
        File.WriteAllText(tempPath, json, Utf8Bom);
        File.Move(tempPath, targetPath, overwrite: true);
    }
}
